using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Privacy.IntegrationTests.Infrastructure;
using Xunit;

namespace Privacy.IntegrationTests.Api;

/// <summary>QG706: реальный self-hosted API, настоящие JWT, happy/negative и owner-isolation.</summary>
[Collection(PrivacyApiCollectionDefinition.Name)]
[Trait("Requires", "Postgres")]
public sealed class PrivacyApiTests
{
    private const string Root = "/api/v1/privacy";
    private readonly PrivacyApiFixture _fixture;

    public PrivacyApiTests(PrivacyApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task PinAndTokenWorkflow_When_ValidOwnerToken_Should_Succeed()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        using var client = _fixture.CreateClient(owner);

        await Expect(client.PostAsJsonAsync($"{Root}/pin/set", new { Pin = "1234", CurrentPin = (string?)null }), HttpStatusCode.OK);
        Assert.True(await _fixture.WaitForAsync(async () => await HasAsync(client)));
        Assert.True(await VerifyPinAsync(client, owner, "1234"));

        var tokenPayload = await Expect(client.PostAsJsonAsync($"{Root}/token", new { Pin = "1234" }), HttpStatusCode.OK);
        using var tokenJson = JsonDocument.Parse(tokenPayload);
        var accessToken = tokenJson.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(accessToken));
        var verified = await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/verify-token", new { Token = accessToken }), HttpStatusCode.OK);
        Assert.True(JsonSerializer.Deserialize<bool>(verified));

        await Expect(client.PostAsJsonAsync($"{Root}/pin/change", new { Pin = "5678", CurrentPin = "1234" }), HttpStatusCode.OK);
        Assert.True(await _fixture.WaitForAsync(async () => await VerifyPinAsync(client, owner, "5678")));
        await Expect(client.PostAsJsonAsync($"{Root}/pin/lock", new { }), HttpStatusCode.OK);
        await Expect(client.PostAsJsonAsync($"{Root}/pin/unlock", new { }), HttpStatusCode.OK);
        await Expect(client.PostAsJsonAsync($"{Root}/pin/remove", new { CurrentPin = "5678" }), HttpStatusCode.OK);
        Assert.True(await _fixture.WaitForAsync(async () => !await HasAsync(client)));
    }

    [Fact]
    public async Task PinQueriesAndChange_When_OtherOwnerOrWrongSecrets_Should_Reject()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        using var client = _fixture.CreateClient(owner);
        using var other = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PostAsJsonAsync($"{Root}/pin/set", new { Pin = "1234", CurrentPin = (string?)null }), HttpStatusCode.OK);
        Assert.True(await _fixture.WaitForAsync(async () => await HasAsync(client)));

        Assert.False(await HasAsync(other));
        Assert.False(await VerifyPinAsync(other, owner, "1234")); // ClientId из чужого DTO не должен обходить sub другого владельца.
        Assert.False(await VerifyPinAsync(client, owner, "0000"));
        await Expect(client.PostAsJsonAsync($"{Root}/pin/change", new { Pin = "5678", CurrentPin = "wrong" }), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Endpoints_When_TokenMissingOrMalformed_Should_ReturnUnauthorized()
    {
        if (!_fixture.Available) return;
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/pin/set", new { Pin = "1234" }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/pin/change", new { Pin = "5678" }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/pin/remove", new { }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/pin/lock", new { }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/pin/unlock", new { }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.GetAsync($"{Root}/pin/has"), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/pin/verify", new { ClientId = Guid.NewGuid(), Pin = "1234" }), HttpStatusCode.Unauthorized);
        await Expect(_fixture.Http.PostAsJsonAsync($"{Root}/token", new { Pin = "1234" }), HttpStatusCode.Unauthorized);

        using var malformed = _fixture.CreateClient(Guid.NewGuid());
        malformed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        await Expect(malformed.PostAsJsonAsync($"{Root}/pin/set", new { Pin = "1234" }), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SetPin_When_JsonMalformed_Should_ReturnBadRequest()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PostAsync($"{Root}/pin/set", new StringContent("{not-json", Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SetPin_When_MethodIsPut_Should_ReturnMethodNotAllowed()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        await Expect(client.PutAsync($"{Root}/pin/set", new StringContent("{}", Encoding.UTF8, "application/json")), HttpStatusCode.MethodNotAllowed);
    }

    private static async Task<bool> HasAsync(HttpClient client)
    {
        var payload = await Expect(client.GetAsync($"{Root}/pin/has"), HttpStatusCode.OK);
        return JsonSerializer.Deserialize<bool>(payload);
    }

    private static async Task<bool> VerifyPinAsync(HttpClient client, Guid clientId, string pin)
    {
        var payload = await Expect(client.PostAsJsonAsync($"{Root}/pin/verify", new { ClientId = clientId, Pin = pin }), HttpStatusCode.OK);
        return JsonSerializer.Deserialize<bool>(payload);
    }

    private static async Task<string> Expect(Task<HttpResponseMessage> call, HttpStatusCode expected)
    {
        using var response = await call;
        var payload = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {payload}");
        return payload;
    }
}
