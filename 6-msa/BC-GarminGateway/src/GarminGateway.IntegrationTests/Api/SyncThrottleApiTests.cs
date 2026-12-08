using System.Net;
using System.Net.Http.Json;
using GarminGateway.IntegrationTests.Infrastructure;
using Xunit;

namespace GarminGateway.IntegrationTests.Api;

/// <summary>
/// BE-178 шаг 1 (AR-168 §5): троттлинг Sync на границе HTTP. Два запуска быстрее 300 с —
/// второй получает 429 с Retry-After, без обращения к Garmin. Реальный хост и JWT.
/// </summary>
public sealed class SyncThrottleApiTests : GarminGatewayApiTestBase
{
    private const string Route = "/api/v1/garmin";

    public SyncThrottleApiTests(GarminGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Sync_WhenCalledTwiceWithinInterval_ShouldReturn429WithRetryAfter()
    {
        if (Unavailable) return;
        var ownerId = Guid.NewGuid();
        using var owner = Fixture.CreateClient(ownerId);
        await ConnectAsync(owner);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == ownerId && x.SourceId == "garmin")),
            "подключение не спроецировалось — Sync не найдёт агрегат");

        using var first = await SyncAsync(owner);
        await AssertStatusAsync(first, HttpStatusCode.OK);

        using var throttled = await SyncAsync(owner);
        await AssertStatusAsync(throttled, HttpStatusCode.TooManyRequests);

        // Retry-After обязателен и находится в пределах интервала троттлинга.
        Assert.True(throttled.Headers.TryGetValues("Retry-After", out var values), "заголовок Retry-After отсутствует");
        var retryAfter = int.Parse(values.Single());
        Assert.InRange(retryAfter, 1, 300);
    }

    [Fact]
    public async Task Sync_WhenNotConnected_ShouldStillReturn400NotThrottled()
    {
        // Контроль порядка с другой стороны: без подключения и без запусков причина — 400, не 429.
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());

        using var response = await SyncAsync(client);

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("not_connected", body, StringComparison.Ordinal);
        Assert.False(response.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task Sync_WhenDifferentClients_ShouldThrottleIndependently()
    {
        // Лимит — на clientId: запуск одного клиента не троттлит другого.
        if (Unavailable) return;
        var first = Fixture.CreateClient(Guid.NewGuid());
        var second = Fixture.CreateClient(Guid.NewGuid());
        await ConnectAsync(first);
        await ConnectAsync(second);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Count(x => x.SourceId == "garmin") >= 2));

        using var a = await SyncAsync(first);
        await AssertStatusAsync(a, HttpStatusCode.OK);
        using var b = await SyncAsync(second);
        await AssertStatusAsync(b, HttpStatusCode.OK);
    }

    private static async Task ConnectAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync($"{Route}/connect", new
        {
            Credentials = new { ApiKey = "test-key", TokenExpiry = "2999-01-01T00:00:00+00:00" }
        });
        await AssertStatusAsync(response, HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> SyncAsync(HttpClient client)
        => client.PostAsJsonAsync($"{Route}/sync", new
        {
            Config = new { Metrics = new[] { "hr" }, WindowDays = 7 }
        });
}
