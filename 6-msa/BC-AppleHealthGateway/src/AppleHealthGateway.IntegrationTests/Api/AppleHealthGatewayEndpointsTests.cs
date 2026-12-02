using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AppleHealthGateway.IntegrationTests.Infrastructure;
using Xunit;

namespace AppleHealthGateway.IntegrationTests.Api;

public sealed class AppleHealthGatewayEndpointsTests : AppleHealthGatewayApiTestBase
{
    private const string Route = "/api/v1/apple-health";

    public AppleHealthGatewayEndpointsTests(AppleHealthGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task ConfigureImportAndState_WhenValid_ShouldUseOwnerFromToken()
    {
        if (Unavailable) return;
        var ownerId = Guid.NewGuid();
        using var owner = Fixture.CreateClient(ownerId);
        using var configure = await owner.PostAsJsonAsync($"{Route}/configure", new { Metrics = new[] { "hr", "sleep" } });
        await AssertStatusAsync(configure, HttpStatusCode.OK);

        using var import = await owner.PostAsJsonAsync($"{Route}/import", new { FileName = "export.xml" });
        await AssertStatusAsync(import, HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == ownerId)));

        using var state = await owner.GetAsync($"{Route}/state");
        await AssertStatusAsync(state, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await state.Content.ReadAsStringAsync());
        Assert.Equal(ownerId, json.RootElement.GetProperty("clientId").GetGuid());

        using var foreign = Fixture.CreateClient(Guid.NewGuid());
        using var foreignState = await foreign.GetAsync($"{Route}/state");
        await AssertStatusAsync(foreignState, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Endpoints_WhenTokenMissingOrMalformed_ShouldReturnUnauthorized()
    {
        if (Unavailable) return;
        foreach (var path in new[] { $"{Route}/configure", $"{Route}/import" })
        {
            using var response = await Fixture.Http.PostAsync(path, null);
            await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
        }
        using var anonymousState = await Fixture.Http.GetAsync($"{Route}/state");
        await AssertStatusAsync(anonymousState, HttpStatusCode.Unauthorized);

        using var malformed = Fixture.Factory.CreateClient();
        malformed.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer broken");
        using var rejected = await malformed.PostAsJsonAsync($"{Route}/configure", new { Metrics = new[] { "hr" } });
        await AssertStatusAsync(rejected, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Configure_WhenJsonMalformed_ShouldReturnBadRequest()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PostAsync($"{Route}/configure", new StringContent("{not-json", Encoding.UTF8, "application/json"));
        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Configure_WhenPutInsteadOfPost_ShouldReturnMethodNotAllowed()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PutAsync($"{Route}/configure", null);
        await AssertStatusAsync(response, HttpStatusCode.MethodNotAllowed);
    }
}
