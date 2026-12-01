using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace XDiary.Tests.E2E;

/// <summary>Сессия E2E на клиентском контуре (client-JWT): выдаётся <see cref="E2EInfra.LoginAsync"/>.</summary>
public sealed record E2ESession(string AccessToken, string RefreshToken, Guid ClientId);

/// <summary>
/// Инфраструктура E2E: базовый URL шлюза из XDIARY_E2E_BASE_URL.
/// Если переменная не задана — тесты пропускаются (нужен запущенный стек + Tailscale/локальный compose).
/// </summary>
public static class E2EInfra
{
    public static string BaseUrl => (Environment.GetEnvironmentVariable("XDIARY_E2E_BASE_URL") ?? "").TrimEnd('/');

    /// <summary>Тестовый OTP. На dev канал тестовый: CLIENTS__TESTOTP=000000.</summary>
    public static string Otp => Environment.GetEnvironmentVariable("XDIARY_E2E_OTP") ?? "000000";

    public static bool Enabled => !string.IsNullOrWhiteSpace(BaseUrl);

    /// <summary>
    /// Бюджет готовности бэкенда за шлюзом после deploy (BE-162): EF + миграции при старте — 35–45 с на свежей базе
    /// (замеры @DO/@TE 30.11), 60 с по @AR 07:44 + запас на два upstream-таймаута шлюза. Переопределяется
    /// env <c>XDIARY_E2E_READY_BUDGET_SECONDS</c>.
    /// </summary>
    public static TimeSpan ReadyBudget => TimeSpan.FromSeconds(EnvInt("XDIARY_E2E_READY_BUDGET_SECONDS", 90));

    /// <summary>Бюджет догоняющей проекции read-модели после команды (BE-162: read-сторона асинхронная). env <c>XDIARY_E2E_PROJECTION_BUDGET_SECONDS</c>.</summary>
    public static TimeSpan ProjectionBudget => TimeSpan.FromSeconds(EnvInt("XDIARY_E2E_PROJECTION_BUDGET_SECONDS", 10));

    private static int EnvInt(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out var v) && v > 0 ? v : fallback;

    public static HttpClient Client()
    {
        var c = new HttpClient { BaseAddress = new Uri(BaseUrl + "/"), Timeout = TimeSpan.FromSeconds(30) };
        return c;
    }

    /// <summary>Шлюз отвечает так, пока upstream (сервис) поднимается; 401 без токена — тоже шлюз, но это не про готовность.</summary>
    private static bool IsGatewayUpstreamFailure(HttpStatusCode s)
        => s is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    /// <summary>
    /// Ждёт, пока бэкенд ЗА шлюзом начнёт отвечать на реальный запрос (BE-162). Клиент обязан быть
    /// аутентифицирован (<see cref="LoginAsync"/>): 401 без токена отдаёт сам шлюз и готовность сервиса не доказывает.
    /// 2xx/4xx (кроме 408/429) = готов; 502/503/504, ошибки сети и таймаут запроса = ещё поднимается.
    /// Фактическое время готовности печатается (<c>::notice::</c>), чтобы старт EF измерялся, а не «+5 с на глаз» (@AR 07:44).
    /// </summary>
    public static async Task WaitBackendReadyAsync(HttpClient c, string probePath)
    {
        var started = DateTimeOffset.UtcNow;
        int? last = null;
        string? lastError = null;
        while (DateTimeOffset.UtcNow - started < ReadyBudget)
        {
            try
            {
                using var resp = await c.GetAsync(probePath);
                last = (int)resp.StatusCode;
                var code = last.Value;
                if (code is >= 200 and < 500 and not (408 or 429))
                {
                    Console.WriteLine($"::notice::[e2e] {probePath}: бэкенд готов через {(DateTimeOffset.UtcNow - started).TotalSeconds:F1} с после логина (ответ {code})");
                    return;
                }
            }
            catch (HttpRequestException ex)
            {
                last = null;
                lastError = "сеть: " + ex.Message;
            }
            catch (TaskCanceledException)
            {
                last = null;
                lastError = "таймаут запроса";
            }

            await Task.Delay(1000);
        }

        throw new InvalidOperationException(
            $"[e2e] {probePath}: бэкенд не готов за {ReadyBudget.TotalSeconds:F0} с после логина " +
            $"(последний ответ {(last is null ? "нет — " + lastError : last.Value.ToString())}); " +
            "сервис за шлюзом не поднялся (EF-миграции при старте?) или шлюз не маршрутизирует на него");
    }

    /// <summary>
    /// Ждёт условие в пределах бюджета (догоняющая проекция read-модели после команды). По исчерпании — false и
    /// <c>::notice::</c>; ассерт делает вызывающий, чтобы сообщение об ошибке оставалось предметным.
    /// </summary>
    public static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, string what, TimeSpan? budget = null)
    {
        var b = budget ?? ProjectionBudget;
        var started = DateTimeOffset.UtcNow;
        while (DateTimeOffset.UtcNow - started < b)
        {
            if (await condition()) return true;
            await Task.Delay(300);
        }

        Console.WriteLine($"::notice::[e2e] условие «{what}» не выполнено за {b.TotalSeconds:F0} с — ассерт ниже");
        return false;
    }

    /// <summary>Клиент + логин + авторизация + ожидание готовности бэкенда по <paramref name="probePath"/> — общая точка входа E2E-тестов (BE-162).</summary>
    public static async Task<HttpClient> AuthorizedSessionAsync(string probePath)
    {
        var c = Client();
        var s = await LoginAsync(c);
        Authorized(c, s);
        await WaitBackendReadyAsync(c, probePath);
        return c;
    }

    private static string NewPhone()
        => "+7999" + (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 10_000_000).ToString("D7");

    /// <summary>
    /// Логин на КЛИЕНТСКОМ контуре (AR-009 / ADR-021 п.3):
    /// <c>POST /api/v1/clients {phone}</c> → <c>POST /api/v1/clients/{id}/verify {code}</c> →
    /// <c>accessToken</c> + <c>refreshToken</c>.
    ///
    /// Device-token <c>/privacy/token</c> — legacy (серверный PIN вне MVP) и здесь НЕ используется;
    /// именно из-за него 8 из 9 тестов `smoke-api` были помечены `Skip` (TE-041).
    /// </summary>
    public static async Task<E2ESession> LoginAsync(HttpClient c)
    {
        // TE-044/TE-041: коллизия телефона не должна выглядеть как «сервер упал».
        // Пока BE-046 не отдаёт 409/400, дубликат приходит как 409/400/500 с EF-стеком —
        // в этих случаях берём НОВЫЙ телефон и пробуем снова (3 попытки), а если не вышло —
        // бросаем с кодом и телом, а не с «http 500».
        string? lastError = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var phone = NewPhone();

            // BE-162: сразу после deploy шлюз отдаёт 502/503/504 (или рвёт соединение), пока Client поднимается
            // (EF + миграции при старте). Ждём в пределах ReadyBudget, НЕ тратя попытки коллизий телефона.
            // Каждый повтор — с НОВЫМ телефоном: первый запрос мог дойти до сервиса и занять слот OTP-лимитера
            // (ключ — телефон, ≥60 с между попытками: OtpRateLimiter/BE-092), а шлюз в это время закрыл upstream-таймаут;
            // повтор тем же номером превращается в 429 — ровно то, что поймал прогон 46596334799 (10:14 MSK).
            var readyStarted = DateTimeOffset.UtcNow;
            HttpResponseMessage reg;
            while (true)
            {
                phone = NewPhone();
                try
                {
                    reg = await c.PostAsJsonAsync("api/v1/clients", new { phone });
                    if (!IsGatewayUpstreamFailure(reg.StatusCode)) break;
                    lastError = $"POST /clients -> {(int)reg.StatusCode} (шлюз ждёт поднимающийся сервис)";
                }
                catch (HttpRequestException ex)
                {
                    lastError = "POST /clients: сеть: " + ex.Message;
                }
                catch (TaskCanceledException)
                {
                    lastError = "POST /clients: таймаут запроса";
                }

                if (DateTimeOffset.UtcNow - readyStarted >= ReadyBudget)
                {
                    throw new InvalidOperationException(
                        $"[e2e] POST /clients: сервис не готов за {ReadyBudget.TotalSeconds:F0} с после старта теста — {lastError}");
                }

                await Task.Delay(1000);
            }

            var regText = await reg.Content.ReadAsStringAsync();
            if (!reg.IsSuccessStatusCode)
            {
                var code = (int)reg.StatusCode;
                lastError = $"POST /clients -> {code}: {Truncate(regText)}";
                if (attempt < 3 && IsPhoneCollision(code, regText)) continue;
                throw new InvalidOperationException(lastError);
            }

            var regDoc = JsonSerializer.Deserialize<JsonElement>(regText);
            if (!regDoc.TryGetProperty("id", out var idEl) || !Guid.TryParse(idEl.ToString(), out var clientId))
                throw new InvalidOperationException("POST /clients: в ответе нет id: " + Truncate(regText));

            var ver = await c.PostAsJsonAsync($"api/v1/clients/{clientId}/verify", new { code = Otp });
            var verText = await ver.Content.ReadAsStringAsync();
            if (!ver.IsSuccessStatusCode)
                throw new InvalidOperationException($"POST /clients/{clientId}/verify -> {(int)ver.StatusCode}: {Truncate(verText)}");

            var verDoc = JsonSerializer.Deserialize<JsonElement>(verText);
            var access = verDoc.TryGetProperty("accessToken", out var a) ? a.GetString() : null;
            var refresh = verDoc.TryGetProperty("refreshToken", out var r) ? r.GetString() : null;
            if (string.IsNullOrWhiteSpace(access))
                throw new InvalidOperationException("verify: accessToken пуст: " + Truncate(verText));

            return new E2ESession(access!, refresh ?? string.Empty, clientId);
        }

        throw new InvalidOperationException("POST /clients: не удалось создать клиента после 3 попыток — " + lastError);
    }

    /// <summary>Признак «телефон уже занят»: 409/400/500 и маркер дубликата в теле.</summary>
    /// <remarks>
    /// BE-046 (@TL 20:06) просит машинно-читаемый маркер — поддерживаем `phone_taken`
    /// и человеческий русский текст, а старые формы (`duplicate`/`23505`/`already`)
    /// оставляем, чтобы retry работал и до и после правки @BE.
    /// </remarks>
    private static bool IsPhoneCollision(int status, string body)
        => status is 409 or 400 or 500
           && (body.Contains("phone_taken", StringComparison.OrdinalIgnoreCase)
               || body.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
               || body.Contains("23505", StringComparison.Ordinal)
               || body.Contains("already", StringComparison.OrdinalIgnoreCase)
               || body.Contains("уже зарегистрирован", StringComparison.OrdinalIgnoreCase));

    private static string Truncate(string s) => s.Length <= 300 ? s : s.Substring(0, 300) + "…";


    /// <summary>Обновление пары токенов: <c>POST /api/v1/clients/refresh {refreshToken}</c>.</summary>
    public static async Task<(string AccessToken, string RefreshToken)> RefreshAsync(HttpClient c, string refreshToken)
    {
        var resp = await c.PostAsJsonAsync("api/v1/clients/refresh", new { refreshToken });
        var text = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"POST /clients/refresh -> {(int)resp.StatusCode}: {text}");

        var doc = JsonSerializer.Deserialize<JsonElement>(text);
        var access = doc.TryGetProperty("accessToken", out var a) ? a.GetString() : null;
        var refresh = doc.TryGetProperty("refreshToken", out var r) ? r.GetString() : null;
        if (string.IsNullOrWhiteSpace(access))
            throw new InvalidOperationException("refresh: accessToken пуст: " + text);
        return (access!, refresh ?? string.Empty);
    }

    public static HttpClient Authorized(HttpClient c, string token)
    {
        c.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    public static HttpClient Authorized(HttpClient c, E2ESession session) => Authorized(c, session.AccessToken);

    public static async Task<JsonElement> PostAsync(HttpClient c, string path, object? body = null)
    {
        var resp = await c.PostAsJsonAsync(path, body ?? new { });
        var text = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"POST {path} -> {(int)resp.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    public static async Task<JsonElement> GetAsync(HttpClient c, string path)
    {
        var resp = await c.GetAsync(path);
        var text = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"GET {path} -> {(int)resp.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }
}

/// <summary>
/// Fact, который пропускается, если не задан XDIARY_E2E_BASE_URL.
///
/// TE-038 (@TL 2026-11-09 20:40): пропуск должен быть **громким** — `::warning::` в логе,
/// иначе зелёный прогон в `ci-backend` (где стенда нет) читается как «контракт проверен».
/// </summary>
public sealed class ApiFactAttribute : FactAttribute
{
    public ApiFactAttribute()
    {
        if (!E2EInfra.Enabled)
        {
            Skip = "XDIARY_E2E_BASE_URL не задан (нужен запущенный стек: локальный compose или Tailscale).";
            Console.WriteLine(
                "::warning::[infra] E2E-тесты пропущены: стенд не задан (XDIARY_E2E_BASE_URL) — контракт/поведение не проверялись");
        }
    }
}
