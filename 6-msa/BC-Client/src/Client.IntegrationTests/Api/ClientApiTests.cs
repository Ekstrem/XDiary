using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Client.IntegrationTests.Infrastructure;
using Xunit;

namespace Client.IntegrationTests.Api;

/// <summary>Service-owned QG706: реальный Client host, JWT owner, happy и transport/security negatives.</summary>
[Collection(ClientApiCollectionDefinition.Name)]
public sealed class ClientApiTests
{
    private readonly ClientApiFixture _fixture;

    public ClientApiTests(ClientApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task RegisterVerifyProfile_WhenOwnerTokenUsed_Should_UseTokenSubjectAndSupportQueries()
    {
        if (!_fixture.Available) return;
        using var anonymous = _fixture.CreateClient();
        var register = await anonymous.PostAsJsonAsync("/api/v1/clients", new { phone = NewPhone() });
        var registerBody = await register.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        using var registerDoc = JsonDocument.Parse(registerBody);
        var id = registerDoc.RootElement.GetProperty("id").GetGuid();

        var verify = await anonymous.PostAsJsonAsync($"/api/v1/clients/{id}/verify", new { code = "000000" });
        var verifyBody = await verify.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        using var verifyDoc = JsonDocument.Parse(verifyBody);
        var accessToken = verifyDoc.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(accessToken));

        using var owner = _fixture.CreateClientWithToken(accessToken!);
        var profile = await owner.PostAsJsonAsync("/api/v1/clients/me/profile", new
        {
            aggregateId = Guid.NewGuid(), // обязан быть заменён на sub из token
            displayName = "API Owner",
            gender = "female",
            photoUrl = (string?)null
        });
        var profileBody = await profile.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        using var profileDoc = JsonDocument.Parse(profileBody);
        Assert.Equal(id, profileDoc.RootElement.GetProperty("id").GetGuid());

        Assert.True(await _fixture.WaitForAsync(async () =>
            (await _fixture.ReadClientAsync(id))?.DisplayName == "API Owner"), "Client projection не сошлась");
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v1/clients/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/clients/{id}")).StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoints_WhenTokenMissing_Should_ReturnUnauthorized()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/clients/me")).StatusCode);
        using var content = JsonContent.Create(new { aggregateId = Guid.NewGuid(), displayName = "A", gender = "male", photoUrl = (string?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/v1/clients/me/profile", content)).StatusCode);
    }

    [Fact]
    public async Task ForeignClient_WhenIdDoesNotMatchTokenSubject_Should_ReturnForbidden()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());

        var response = await client.GetAsync($"/api/v1/clients/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClientResource_WhenMethodIsDelete_Should_ReturnMethodNotAllowed()
    {
        if (!_fixture.Available) return;
        var id = Guid.NewGuid();
        using var client = _fixture.CreateClient(id);

        var response = await client.DeleteAsync($"/api/v1/clients/{id}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Register_WhenJsonMalformed_Should_ReturnBadRequest()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient();
        using var content = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/v1/clients", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string NewPhone()
        => "+7999" + Random.Shared.Next(0, 10_000_000).ToString("D7");
}
