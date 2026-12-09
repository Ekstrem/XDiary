using System.Net;
using GarminGateway.Application.Garmin;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GarminGateway.IntegrationTests.Garmin;

/// <summary>
/// BE-178 шаг 2: клиент Garmin Personal API на HttpMessageHandler-фейке, без сети.
/// Каждый тест привязан к факту из рабочего прототипа (tools/garmin_sync.py, tools/garmin_proxy.py:295-310).
/// Требование Postgres не используют.
/// </summary>
public sealed class GarminPersonalApiClientTests
{
    private const string Key = "test-key";

    // Ответ занятий — массив (tools/garmin_proxy.py:301 `for a in obj or []`). Второй элемент без startTimeLocal
    // пропускается: клиент не выдумывает поле.
    private const string ActivitiesBody = """
        [
          {"activityId":123,"activityName":"Morning ❤","activityType":{"typeKey":"running"},
           "startTimeLocal":"2026-11-03 07:15:00","duration":1800,"isFavorite":true},
          {"activityId":"skip-me-no-start"}
        ]
        """;

    [Fact]
    public async Task GetTokenAsync_WhenResponseHasAccessTokenField_ShouldUseIt()
    {
        var handler = new FakeHandler(_ => Responses.Json("""{"access_token":"tok-1"}"""));
        var client = new GarminPersonalApiClient(new HttpClient(handler) { BaseAddress = new Uri(GarminPersonalApiClient.DefaultBaseUrl) }, NullLogger<GarminPersonalApiClient>.Instance);

        Assert.Equal("tok-1", await client.GetTokenAsync(Key));
    }

    [Theory]
    [InlineData("""{"accessToken":"tok"}""")]
    [InlineData("""{"token":"tok"}""")]
    [InlineData("""{"jwt":"tok"}""")]
    public async Task GetTokenAsync_WhenResponseUsesAlternateFieldNames_ShouldUseIt(string body)
    {
        // Прототип перебирает 4 имени ключа — реальный формат ответа Garmin не задокументирован.
        var handler = new FakeHandler(_ => Responses.Json(body));
        var client = Create(handler);

        Assert.Equal("tok", await client.GetTokenAsync(Key));
    }

    [Fact]
    public async Task GetTokenAsync_WhenResponseIsRawString_ShouldUseIt()
    {
        // Запасной формат прототипа: токен сырой строкой, не JSON.
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("raw-token") });
        var client = Create(handler);

        Assert.Equal("raw-token", await client.GetTokenAsync(Key));
    }

    [Fact]
    public async Task GetTokenAsync_WhenCalledTwiceWithin23h_ShouldReuseCachedToken()
    {
        var handler = new FakeHandler(_ => Responses.Json("""{"access_token":"tok"}"""));
        var client = Create(handler);

        await client.GetTokenAsync(Key);
        await client.GetTokenAsync(Key);

        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task GetTokenAsync_WhenApiKeyRejected_ShouldThrowAuthException()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var client = Create(handler);

        await Assert.ThrowsAsync<GarminAuthException>(() => client.GetTokenAsync(Key));
    }

    [Fact]
    public async Task GetTokenAsync_WhenTokenEndpointRateLimited_ShouldSurfaceRetryAfter()
    {
        var handler = new FakeHandler(_ => Responses.RateLimited(retryAfterSeconds: 120));
        var client = Create(handler);

        var ex = await Assert.ThrowsAsync<GarminRateLimitedException>(() => client.GetTokenAsync(Key));

        Assert.Equal(TimeSpan.FromSeconds(120), ex.RetryAfter);
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenOk_ShouldMapEveryFieldFromPrototype()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.EndsWith("/token")
            ? Responses.Json("""{"access_token":"tok"}""")
            : Responses.Json(ActivitiesBody));
        var client = Create(handler);

        var activities = await client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7));

        var a = Assert.Single(activities);
        Assert.Equal("123", a.ActivityId);
        Assert.Equal("Morning ❤", a.Name);
        Assert.Equal("running", a.Type);
        Assert.Equal("2026-11-03 07:15:00", a.StartTimeLocal);
        Assert.Equal(1800, a.DurationSeconds);
        Assert.True(a.IsFavorite);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetActivitiesAsync_WhenActivityIdIsNumberOrString_ShouldBothBeRead(bool idIsNumber)
    {
        // Регрессия, пойманная тестом маппинга: activityId приходит ЧИСЛОМ, а парсер принимал только строки —
        // каждое занятие тихо отбрасывалось и клиент всегда возвращал пустой список без единой ошибки.
        var idJson = idIsNumber ? "987" : "\"987\"";
        var body = "[{\"activityId\":" + idJson + ",\"startTimeLocal\":\"2026-11-03 07:15:00\"}]";
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.EndsWith("/token")
            ? Responses.Json("{\"access_token\":\"tok\"}")
            : Responses.Json(body));
        var client = Create(handler);

        var activities = await client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7));

        Assert.Equal("987", Assert.Single(activities).ActivityId);
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenCalled_ShouldUsePrototypeEndpointAndBearer()
    {
        HttpRequestMessage? activitiesRequest = null;
        var handler = new FakeHandler(req =>
        {
            if (!req.RequestUri!.AbsolutePath.EndsWith("/token")) activitiesRequest = req;
            return req.RequestUri.AbsolutePath.EndsWith("/token")
                ? Responses.Json("""{"access_token":"tok"}""")
                : Responses.Json("[]");
        });
        var client = Create(handler);

        await client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7));

        Assert.NotNull(activitiesRequest);
        Assert.Equal("/activitylist-service/activities/search/activities", activitiesRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("startDate=2026-11-01", activitiesRequest.RequestUri.Query);
        Assert.Contains("endDate=2026-11-07", activitiesRequest.RequestUri.Query);
        Assert.Equal("Bearer", activitiesRequest.Headers.Authorization!.Scheme);
        Assert.Equal("tok", activitiesRequest.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenGarminReturns429WithRetryAfterSeconds_ShouldThrowWithThatDelay()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.EndsWith("/token")
            ? Responses.Json("""{"access_token":"tok"}""")
            : Responses.RateLimited(retryAfterSeconds: 45));
        var client = Create(handler);

        var ex = await Assert.ThrowsAsync<GarminRateLimitedException>(
            () => client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7)));

        Assert.Equal(TimeSpan.FromSeconds(45), ex.RetryAfter);
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenRetryAfterIsHttpDate_ShouldComputeRemaining()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.EndsWith("/token")
            ? Responses.Json("""{"access_token":"tok"}""")
            : Responses.RateLimited(retryAfterHttpDate: DateTimeOffset.UtcNow.AddSeconds(90)));
        var client = Create(handler);

        var ex = await Assert.ThrowsAsync<GarminRateLimitedException>(
            () => client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7)));

        Assert.InRange(ex.RetryAfter, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(90));
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenTokenExpiredMidSession_ShouldRefreshOnceAndRetry()
    {
        var tokenCalls = 0;
        var activitiesCalls = 0;
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/token")) { tokenCalls++; return Responses.Json("""{"access_token":"tok"}"""); }
            activitiesCalls++;
            return activitiesCalls == 1 ? new HttpResponseMessage(HttpStatusCode.Unauthorized) : Responses.Json("[]");
        });
        var client = Create(handler);

        var activities = await client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7));

        Assert.Empty(activities);
        Assert.Equal(2, tokenCalls);
        Assert.Equal(2, activitiesCalls);
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenTokenRejectedTwice_ShouldThrowAuthException()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.EndsWith("/token")
            ? Responses.Json("""{"access_token":"tok"}""")
            : new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var client = Create(handler);

        await Assert.ThrowsAsync<GarminAuthException>(
            () => client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 7)));
    }

    [Fact]
    public async Task GetActivitiesAsync_WhenFromAfterTo_ShouldThrow()
    {
        var handler = new FakeHandler(_ => Responses.Json("[]"));
        var client = Create(handler);

        await Assert.ThrowsAsync<ArgumentException>(
            () => client.GetActivitiesAsync(Key, new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 1)));
    }

    private static GarminPersonalApiClient Create(FakeHandler handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri(GarminPersonalApiClient.DefaultBaseUrl) }, NullLogger<GarminPersonalApiClient>.Instance);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    private static class Responses
    {
        public static HttpResponseMessage Json(string body)
            => new(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

        public static HttpResponseMessage RateLimited(int? retryAfterSeconds = null, DateTimeOffset? retryAfterHttpDate = null)
        {
            var response = new HttpResponseMessage((HttpStatusCode)429);
            var value = retryAfterHttpDate is { } date
                ? date.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                : retryAfterSeconds!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            response.Headers.TryAddWithoutValidation("Retry-After", value);
            return response;
        }
    }
}
