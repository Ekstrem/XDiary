using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Portability.IntegrationTests.Infrastructure;
using Portability.InternalContracts;
using Xunit;

namespace Portability.IntegrationTests.Api;

/// <summary>QG706: реальный self-hosted API, настоящие JWT, happy/negative и owner-isolation.</summary>
[Collection(PortabilityApiCollectionDefinition.Name)]
[Trait("Requires", "Postgres")]
public sealed class PortabilityApiTests
{
    private const string Root = "/api/v1/portability";
    private readonly PortabilityApiFixture _fixture;

    public PortabilityApiTests(PortabilityApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CommandsAndDocument_When_ValidOwnerToken_Should_Succeed()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        using var client = _fixture.CreateClient(owner);

        await Expect(client.PostAsJsonAsync($"{Root}/export", new { Rows = new[] { "id,name", "1,Аня" } }), HttpStatusCode.OK);
        await Expect(client.PostAsJsonAsync($"{Root}/import/records", new { Id = Guid.NewGuid(), Rows = new[] { "id,name", "2,Борис" } }), HttpStatusCode.OK);
        await Expect(client.PostAsJsonAsync($"{Root}/import/somatic", new { Id = Guid.NewGuid(), Rows = new[] { "id,name", "3,Сoma" } }), HttpStatusCode.OK);

        Assert.True(await _fixture.WaitForAsync(async () => (await _fixture.AllAsync()).Any(x => x.ClientId == owner)));
        var document = await Expect(client.GetAsync($"{Root}/document"), HttpStatusCode.OK);
        var model = JsonSerializer.Deserialize<CsvDocumentReadModel>(document, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(owner, model!.ClientId);
    }

    [Fact]
    public async Task Document_When_OtherOwnerToken_Should_ReturnNotFound()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        using var ownerClient = _fixture.CreateClient(owner);
        using var otherClient = _fixture.CreateClient(Guid.NewGuid());
        await Expect(ownerClient.PostAsJsonAsync($"{Root}/export", new { Rows = new[] { "id,name", "1,Owner" } }), HttpStatusCode.OK);
        Assert.True(await _fixture.WaitForAsync(async () => (await _fixture.AllAsync()).Any(x => x.ClientId == owner)));

        await Expect(otherClient.GetAsync($"{Root}/document"), HttpStatusCode.NotFound);
        await Expect(ownerClient.GetAsync($"{Root}/document"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Endpoints_When_TokenMissingOrMalformed_Should_ReturnUnauthorized()
    {
        if (!_fixture.Available) return;
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/export", new { Rows = Array.Empty<string>() }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/import/records", new { Id = Guid.NewGuid(), Rows = Array.Empty<string>() }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/import/somatic", new { Id = Guid.NewGuid(), Rows = Array.Empty<string>() }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.GetAsync($"{Root}/document"), HttpStatusCode.Unauthorized);

        using var malformed = _fixture.CreateClient(Guid.NewGuid());
        malformed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        await Expect(malformed.PostAsJsonAsync($"{Root}/export", new { Rows = Array.Empty<string>() }), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Export_When_JsonMalformed_Should_ReturnBadRequest()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PostAsync($"{Root}/export", new StringContent("{not-json", Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Export_When_MethodIsPut_Should_ReturnMethodNotAllowed()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PutAsync($"{Root}/export", new StringContent("{}", Encoding.UTF8, "application/json")), HttpStatusCode.MethodNotAllowed);
    }

    private static async Task<string> Expect(Task<HttpResponseMessage> call, HttpStatusCode expected)
    {
        using var response = await call;
        var payload = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {payload}");
        return payload;
    }
}
