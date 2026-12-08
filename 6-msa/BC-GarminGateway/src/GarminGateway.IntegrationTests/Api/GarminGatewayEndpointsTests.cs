using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GarminGateway.IntegrationTests.Infrastructure;
using Xunit;

namespace GarminGateway.IntegrationTests.Api;

public sealed class GarminGatewayEndpointsTests : GarminGatewayApiTestBase
{
    private const string Route = "/api/v1/garmin";

    public GarminGatewayEndpointsTests(GarminGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task ConnectSyncFetchAndState_WhenValid_ShouldUseOwnerFromToken()
    {
        if (Unavailable) return;
        var ownerId = Guid.NewGuid();
        using var owner = Fixture.CreateClient(ownerId);
        using var connect = await owner.PostAsJsonAsync($"{Route}/connect", new
        {
            Credentials = new { ApiKey = "test-key", TokenExpiry = "2999-01-01T00:00:00+00:00" }
        });
        await AssertStatusAsync(connect, HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == ownerId && x.SourceId == "garmin")));

        using var sync = await owner.PostAsJsonAsync($"{Route}/sync", new
        {
            Config = new { Metrics = new[] { "hr", "steps" }, WindowDays = 7 }
        });
        await AssertStatusAsync(sync, HttpStatusCode.OK);
        using var syncJson = JsonDocument.Parse(await sync.Content.ReadAsStringAsync());
        var jobId = syncJson.RootElement.GetProperty("jobId").GetGuid();
        Assert.NotEqual(Guid.Empty, jobId);
        Assert.Equal("running", syncJson.RootElement.GetProperty("status").GetString());
        Assert.Equal("initial", syncJson.RootElement.GetProperty("mode").GetString());
        Assert.Equal(365, syncJson.RootElement.GetProperty("totalDays").GetInt32());
        Assert.True(DateOnly.TryParse(syncJson.RootElement.GetProperty("from").GetString(), out _));
        Assert.True(DateOnly.TryParse(syncJson.RootElement.GetProperty("to").GetString(), out _));
        using var fetch = await owner.PostAsync($"{Route}/fetch-activities", null);
        await AssertStatusAsync(fetch, HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => string.Equals((await Fixture.JobAsync(jobId))?.Status, "done"), 20000));

        using var state = await owner.GetAsync($"{Route}/state");
        await AssertStatusAsync(state, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await state.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("connected").GetBoolean());
        Assert.Equal(jobId, json.RootElement.GetProperty("job").GetProperty("jobId").GetGuid());
        Assert.Equal("done", json.RootElement.GetProperty("job").GetProperty("status").GetString());
        Assert.DoesNotContain("test-key", await state.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var foreign = Fixture.CreateClient(Guid.NewGuid());
        using var foreignState = await foreign.GetAsync($"{Route}/state");
        await AssertStatusAsync(foreignState, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Endpoints_WhenTokenMissingOrMalformed_ShouldReturnUnauthorized()
    {
        if (Unavailable) return;
        foreach (var path in new[] { $"{Route}/connect", $"{Route}/sync", $"{Route}/fetch-activities" })
        {
            using var response = await Fixture.Http.PostAsync(path, null);
            await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
        }
        using var anonymousState = await Fixture.Http.GetAsync($"{Route}/state");
        await AssertStatusAsync(anonymousState, HttpStatusCode.Unauthorized);
        using var anonymousActivities = await Fixture.Http.GetAsync($"{Route}/activities");
        await AssertStatusAsync(anonymousActivities, HttpStatusCode.Unauthorized);

        using var malformed = Fixture.Factory.CreateClient();
        malformed.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer broken");
        using var rejected = await malformed.PostAsJsonAsync($"{Route}/connect", new
        {
            Credentials = new { ApiKey = "test-key", TokenExpiry = "" }
        });
        await AssertStatusAsync(rejected, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Connect_WhenJsonMalformed_ShouldReturnBadRequest()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PostAsync($"{Route}/connect", new StringContent("{not-json", Encoding.UTF8, "application/json"));
        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Connect_WhenPutInsteadOfPost_ShouldReturnMethodNotAllowed()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PutAsync($"{Route}/connect", null);
        await AssertStatusAsync(response, HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task Connect_WhenTokenExpiryOmittedOrNull_ShouldReturnConnectedWithoutReauth()
    {
        if (Unavailable) return;
        var variants = new object[]
        {
            new { ApiKey = "test-key" },
            new { ApiKey = "test-key", TokenExpiry = (string?)null },
        };

        foreach (var credentials in variants)
        {
            var ownerId = Guid.NewGuid();
            using var owner = Fixture.CreateClient(ownerId);
            using var connect = await owner.PostAsJsonAsync($"{Route}/connect", new { Credentials = credentials });
            await AssertStatusAsync(connect, HttpStatusCode.OK);
            Assert.True(await Fixture.WaitForAsync(async () =>
                (await Fixture.AllAsync()).Any(x => x.ClientId == ownerId && x.SourceId == "garmin")));

            using var state = await owner.GetAsync($"{Route}/state");
            await AssertStatusAsync(state, HttpStatusCode.OK);
            using var json = JsonDocument.Parse(await state.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.GetProperty("connected").GetBoolean());
            Assert.False(json.RootElement.GetProperty("requiresReauth").GetBoolean());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("tokenExpiry").ValueKind);
        }
    }
}
