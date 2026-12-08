namespace GarminGateway.Application.Garmin;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

/// <summary>
/// BE-178 шаг 2: реальный клиент Garmin Personal API. Факты — из рабочего прототипа
/// <c>tools/garmin_sync.py</c> (обмен ключа, парсинг токена, кэш 23 ч) и <c>tools/garmin_proxy.py:295-310</c>
/// (endpoint занятий и поля ответа). Никакой догадки про формат здесь нет: всё сверено с кодом,
/// который работал против живого Garmin.
/// </summary>
public sealed class GarminPersonalApiClient : IGarminPersonalApiClient
{
    /// <summary>Base URL Personal API (см. <c>BASE</c> в tools/garmin_sync.py).</summary>
    public const string DefaultBaseUrl = "https://personal.connectapi.garmin.com";

    private const string TokenPath = "/personalapitoken-service/personal-api/personal-api-key/token";
    private const string ActivitiesPath = "/activitylist-service/activities/search/activities";

    /// <summary>Токен живёт 24 ч; кэшируем 23 ч, как прототип — запас на погрешность часов.</summary>
    private static readonly TimeSpan TokenCacheLifetime = TimeSpan.FromHours(23);

    /// <summary>Retry-After отсутствует или не разобран — ждём столько, прежде чем отдать ошибку вызывающему.</summary>
    private static readonly TimeSpan DefaultRateLimitDelay = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly ILogger<GarminPersonalApiClient> _logger;
    private readonly object _gate = new();
    private readonly Dictionary<string, (string Token, DateTimeOffset ExpiresAt)> _tokens = new(StringComparer.Ordinal);

    public GarminPersonalApiClient(HttpClient http, ILogger<GarminPersonalApiClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<string> GetTokenAsync(string apiKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        lock (_gate)
        {
            if (_tokens.TryGetValue(apiKey, out var hit) && hit.ExpiresAt > DateTimeOffset.UtcNow) return hit.Token;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenPath);
        request.Headers.TryAddWithoutValidation("Authorization", "ApiKey " + apiKey);
        using var response = await _http.SendAsync(request, ct);

        if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
            throw new GarminAuthException("Garmin не принял персональный ключ.");
        if (response.StatusCode == (HttpStatusCode)429)
            throw new GarminRateLimitedException(ReadRetryAfter(response));
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Garmin token endpoint: HTTP {(int)response.StatusCode}");

        var token = ParseToken(await response.Content.ReadAsStringAsync(ct));
        lock (_gate)
        {
            _tokens[apiKey] = (token, DateTimeOffset.UtcNow + TokenCacheLifetime);
        }
        return token;
    }

    public async Task<IReadOnlyList<GarminActivityDto>> GetActivitiesAsync(string apiKey, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (from > to) throw new ArgumentException("from must be <= to", nameof(from));
        var token = await GetTokenAsync(apiKey, ct);
        var activities = await GetActivitiesPageAsync(token, from, to, ct);

        // Токен мог отозвать между запросами: один повтор с обновлением, затем — ошибка авторизации.
        if (activities is null)
        {
            lock (_gate) { _tokens.Remove(apiKey); }
            token = await GetTokenAsync(apiKey, ct);
            activities = await GetActivitiesPageAsync(token, from, to, ct)
                ?? throw new GarminAuthException("Garmin отклонил токен после обновления.");
        }
        return activities;
    }

    /// <returns>null — когда Garmin вернул 401 и токен нужно обновить.</returns>
    private async Task<IReadOnlyList<GarminActivityDto>?> GetActivitiesPageAsync(string token, DateOnly from, DateOnly to, CancellationToken ct)
    {
        // limit=100 — как в прототипе; окно ≤30 дней (шаг 3) укладывается в страницу с запасом.
        var query = string.Create(CultureInfo.InvariantCulture, $"{ActivitiesPath}?limit=100&startDate={from:yyyy-MM-dd}&endDate={to:yyyy-MM-dd}");
        using var request = new HttpRequestMessage(HttpMethod.Get, query);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await _http.SendAsync(request, ct);

        if (response.StatusCode == HttpStatusCode.Unauthorized) return null;
        if (response.StatusCode == (HttpStatusCode)429) throw new GarminRateLimitedException(ReadRetryAfter(response));
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Garmin activities endpoint: HTTP {(int)response.StatusCode}");

        // Прототип: `for a in obj or []` — ответ это массив; пустой/не-JSON читается как «нет занятий».
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<GarminActivityDto>();

        var result = new List<GarminActivityDto>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            if (!TryReadActivity(element, out var activity)) continue;
            result.Add(activity);
        }
        return result;
    }

    /// <summary>Поля — ровно по tools/garmin_proxy.py:303-308. Пропускает элемент без id/старта: не выдумываем.</summary>
    private static bool TryReadActivity(JsonElement e, out GarminActivityDto activity)
    {
        activity = null!;
        if (e.ValueKind != JsonValueKind.Object) return false;
        // activityId в ответе Garmin — ЧИСЛО (поймано тестом маппинга): читаем и число, и строку,
        // иначе каждое занятие тихо отбрасывается и клиент всегда возвращает пустой список.
        var id = ReadScalar(e, "activityId");
        var start = ReadString(e, "startTimeLocal");
        if (id is null || start is null) return false;

        activity = new GarminActivityDto
        {
            ActivityId = id,
            Name = ReadString(e, "activityName") ?? string.Empty,
            Type = e.TryGetProperty("activityType", out var type) && type.ValueKind == JsonValueKind.Object
                ? ReadString(type, "typeKey") ?? string.Empty
                : string.Empty,
            StartTimeLocal = start,
            DurationSeconds = e.TryGetProperty("duration", out var duration) && duration.TryGetInt32(out var seconds) ? seconds : 0,
            IsFavorite = e.TryGetProperty("isFavorite", out var favorite) && favorite.ValueKind == JsonValueKind.True,
        };
        return true;
    }

    /// <summary>Строковое значение; для остальных примитивов — инвариантное текстовое представление.</summary>
    private static string? ReadScalar(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    /// <summary>
    /// Прототип перебирает 4 имени ключа и запасной «сырая строка»: реальный формат ответа Garmin
    /// до конца не задокументирован. Повторяем ровно это — не сужаем.
    /// </summary>
    private static string ParseToken(string body)
    {
        var text = body?.Trim() ?? string.Empty;
        if (text.Length > 0 && text[0] == '{')
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var key in new[] { "access_token", "accessToken", "token", "jwt" })
                {
                    if (document.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(value.GetString()))
                        return value.GetString()!;
                }
            }
        }
        if (!string.IsNullOrWhiteSpace(text)) return text;
        throw new GarminAuthException("Garmin: пустой ответ на обмен ключа.");
    }

    /// <summary>
    /// Retry-After от Garmin — высший приоритет (решение @DO 20:02): он перекрывает любой локальный интервал.
    /// Значение — секунды (дельта) или HTTP-дата; оба формата RFC 9110 §10.2.3.
    /// </summary>
    private static TimeSpan ReadRetryAfter(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Retry-After", out var values)) return DefaultRateLimitDelay;
        var raw = values.FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return DefaultRateLimitDelay;

        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            return TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var until))
            return until > DateTimeOffset.UtcNow ? until - DateTimeOffset.UtcNow : TimeSpan.Zero;
        return DefaultRateLimitDelay;
    }

    private static string? ReadString(JsonElement e, string name)
        => e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
