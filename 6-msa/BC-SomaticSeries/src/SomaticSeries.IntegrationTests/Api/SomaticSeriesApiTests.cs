using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SomaticSeries.IntegrationTests.Infrastructure;
using SomaticSeries.InternalContracts;
using Xunit;

namespace SomaticSeries.IntegrationTests.Api;

/// <summary>QG706: реальный self-hosted API, настоящие JWT, happy/negative и owner-isolation.</summary>
[Collection(SomaticSeriesApiCollectionDefinition.Name)]
[Trait("Requires", "Postgres")]
public sealed class SomaticSeriesApiTests
{
    private const string Root = "/api/v1/somatic-series";
    private readonly SomaticSeriesApiFixture _fixture;

    public SomaticSeriesApiTests(SomaticSeriesApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task PointAndSlice_When_ValidOwnerToken_Should_SucceedAndIsolateOwner()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        using var client = _fixture.CreateClient(owner);
        using var other = _fixture.CreateClient(Guid.NewGuid());
        const string timestamp = "2026-11-19T10:00";

        await Expect(client.PostAsJsonAsync($"{Root}/points", new { T = timestamp, Hr = 62, BodyBattery = 45 }), HttpStatusCode.OK);
        Assert.True(await _fixture.WaitForAsync(async () => (await _fixture.AllAsync()).Any(x => x.ClientId == owner && x.T == timestamp)));

        var ownPayload = await Expect(client.GetAsync(SliceRoute("2026-11-19T00:00", "2026-11-19T23:59")), HttpStatusCode.OK);
        var own = JsonSerializer.Deserialize<List<SomaticSeriesReadModel>>(ownPayload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var point = Assert.Single(own!);
        Assert.Equal(owner, point.ClientId);
        Assert.Equal(62, point.Hr);

        var otherPayload = await Expect(other.GetAsync(SliceRoute("2026-11-19T00:00", "2026-11-19T23:59")), HttpStatusCode.OK);
        Assert.Empty(JsonSerializer.Deserialize<List<SomaticSeriesReadModel>>(otherPayload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
    }

    [Fact]
    public async Task Point_When_ValueNegative_Should_ReturnBadRequest()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PostAsJsonAsync($"{Root}/points", new { T = "2026-11-19T10:00", Hr = -1, BodyBattery = 45 }), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Endpoints_When_TokenMissingOrMalformed_Should_ReturnUnauthorized()
    {
        if (!_fixture.Available) return;
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/points", new { T = "2026-11-19T10:00", Hr = 62, BodyBattery = 45 }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.GetAsync(SliceRoute("2026-11-19T00:00", "2026-11-19T23:59")), HttpStatusCode.Unauthorized);

        using var malformed = _fixture.CreateClient(Guid.NewGuid());
        malformed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        await Expect(malformed.PostAsJsonAsync($"{Root}/points", new { T = "2026-11-19T10:00", Hr = 62, BodyBattery = 45 }), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Point_When_JsonMalformed_Should_ReturnBadRequest()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PostAsync($"{Root}/points", new StringContent("{not-json", Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Point_When_MethodIsPut_Should_ReturnMethodNotAllowed()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PutAsync($"{Root}/points", new StringContent("{}", Encoding.UTF8, "application/json")), HttpStatusCode.MethodNotAllowed);
    }

    private static string SliceRoute(string from, string to)
        => $"{Root}/slice?fromT={Uri.EscapeDataString(from)}&toT={Uri.EscapeDataString(to)}";

    private static async Task<string> Expect(Task<HttpResponseMessage> call, HttpStatusCode expected)
    {
        using var response = await call;
        var payload = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {payload}");
        return payload;
    }
}
