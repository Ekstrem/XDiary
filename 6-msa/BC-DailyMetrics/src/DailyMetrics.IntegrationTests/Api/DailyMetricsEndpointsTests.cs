using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DailyMetrics.IntegrationTests.Infrastructure;
using Xunit;

namespace DailyMetrics.IntegrationTests.Api;

public sealed class DailyMetricsEndpointsTests : DailyMetricsApiTestBase
{
    private const string Route = "/api/v1/daily-metrics";
    private const string InternalRoute = "/internal/daily-metrics/series";

    public DailyMetricsEndpointsTests(DailyMetricsApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task CommandsAndSeries_WhenValid_ShouldSucceed()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        const string date = "2030-01-01";
        using var stress = await client.PostAsJsonAsync($"{Route}/stress", new { Date = date, Stress = 7 });
        await AssertStatusAsync(stress, HttpStatusCode.OK);
        using var resting = await client.PostAsJsonAsync($"{Route}/resting-hr", new { Date = date, RestingHr = 55 });
        await AssertStatusAsync(resting, HttpStatusCode.OK);
        using var hrv = await client.PostAsJsonAsync($"{Route}/hrv", new { Date = date, Hrv = 45 });
        await AssertStatusAsync(hrv, HttpStatusCode.OK);
        using var sleep = await client.PostAsJsonAsync($"{Route}/sleep", new
        {
            Date = date,
            Sleep = new { Score = 80, DurationMin = 420, DeepMin = 90, LightMin = 200, RemMin = 100, AwakeMin = 30 }
        });
        await AssertStatusAsync(sleep, HttpStatusCode.OK);
        using var series = await client.GetAsync($"{Route}/series?fromDate=2030-01-01&toDate=2030-01-02");
        await AssertStatusAsync(series, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Series_WhenTwoOwners_ShouldReturnOnlyTokenOwnersMetrics()
    {
        if (Unavailable) return;
        var ownerId = Guid.NewGuid();
        using var owner = Fixture.CreateClient(ownerId);
        using var hrv = await owner.PostAsJsonAsync($"{Route}/hrv", new { Date = "2030-01-02", Hrv = 51 });
        await AssertStatusAsync(hrv, HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == ownerId && x.Date == "2030-01-02")));

        using var own = await owner.GetAsync($"{Route}/series?fromDate=2030-01-02&toDate=2030-01-02");
        await AssertStatusAsync(own, HttpStatusCode.OK);
        using var ownJson = JsonDocument.Parse(await own.Content.ReadAsStringAsync());
        Assert.Equal(1, ownJson.RootElement.GetArrayLength());

        using var foreign = Fixture.CreateClient(Guid.NewGuid());
        using var foreignSeries = await foreign.GetAsync($"{Route}/series?fromDate=2030-01-02&toDate=2030-01-02");
        await AssertStatusAsync(foreignSeries, HttpStatusCode.OK);
        using var foreignJson = JsonDocument.Parse(await foreignSeries.Content.ReadAsStringAsync());
        Assert.Equal(0, foreignJson.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task InternalSeries_WhenSubjectIsNotAnalytics_ShouldReturnForbidden()
    {
        if (Unavailable) return;
        const string query = "?clientId=00000000-0000-0000-0000-000000000001&fromDate=2030-01-01&toDate=2030-01-02";
        using var user = Fixture.CreateClient(Guid.NewGuid());
        using var forbidden = await user.GetAsync(InternalRoute + query);
        await AssertStatusAsync(forbidden, HttpStatusCode.Forbidden);

        using var analytics = Fixture.CreateClientForSubject("analytics");
        using var allowed = await analytics.GetAsync(InternalRoute + query);
        await AssertStatusAsync(allowed, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Endpoints_WhenTokenMissingOrMalformed_ShouldReturnUnauthorized()
    {
        if (Unavailable) return;
        foreach (var path in new[] { $"{Route}/stress", $"{Route}/resting-hr", $"{Route}/hrv", $"{Route}/sleep" })
        {
            using var response = await Fixture.Http.PostAsync(path, null);
            await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
        }
        foreach (var path in new[] { $"{Route}/series?fromDate=2030-01-01&toDate=2030-01-02", InternalRoute + "?clientId=00000000-0000-0000-0000-000000000001&fromDate=2030-01-01&toDate=2030-01-02" })
        {
            using var response = await Fixture.Http.GetAsync(path);
            await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
        }

        using var malformed = Fixture.Factory.CreateClient();
        malformed.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer broken");
        using var rejected = await malformed.PostAsJsonAsync($"{Route}/hrv", new { Date = "2030-01-01", Hrv = 45 });
        await AssertStatusAsync(rejected, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Stress_WhenJsonMalformed_ShouldReturnBadRequest()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PostAsync($"{Route}/stress", new StringContent("{not-json", Encoding.UTF8, "application/json"));
        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Stress_WhenPutInsteadOfPost_ShouldReturnMethodNotAllowed()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PutAsync($"{Route}/stress", null);
        await AssertStatusAsync(response, HttpStatusCode.MethodNotAllowed);
    }
}
