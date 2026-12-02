using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DigiTFactory.Libraries.Testing;
using Client.IntegrationTests.Infrastructure;
using Xunit;

namespace Client.IntegrationTests.Projections;

/// <summary>QG707 на реальном Client Postgres host: rebuild == incremental и повторная доставка.</summary>
[Collection(ClientApiCollectionDefinition.Name)]
public sealed class ProjectionCoverageTests
{
    private readonly ClientApiFixture _fixture;

    public ProjectionCoverageTests(ClientApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task VerifyRebuildEquivalence_WhenReadStoreCleared_Should_MatchIncrementalState()
    {
        if (!_fixture.Available) return;
        using var anonymous = _fixture.CreateClient();
        var id = await RegisterAsync(anonymous);
        var verify = await anonymous.PostAsJsonAsync($"/api/v1/clients/{id}/verify", new { code = "000000" });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        using var verifyDoc = JsonDocument.Parse(await verify.Content.ReadAsStringAsync());
        var token = verifyDoc.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        using var owner = _fixture.CreateClientWithToken(token!);
        var profile = await owner.PostAsJsonAsync("/api/v1/clients/me/profile", new
        {
            aggregateId = Guid.NewGuid(), displayName = "Coverage Owner", gender = "female", photoUrl = "photo"
        });
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.True(await _fixture.WaitForAsync(async () =>
        {
            var stored = await _fixture.ReadClientAsync(id);
            return stored?.DisplayName == "Coverage Owner" && stored.Verified;
        }), "Incremental Client projection не сошлась");

        var incremental = JsonSerializer.Serialize(await _fixture.ReadClientAsync(id));
        await _fixture.ClearReadStoreAsync();
        Assert.Null(await _fixture.ReadClientAsync(id));
        await _fixture.RebuildAsync();
        var rebuilt = JsonSerializer.Serialize(await _fixture.ReadClientAsync(id));

        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incremental),
            () => Task.FromResult(rebuilt),
            (a, b) => a == b);
    }

    [Fact]
    public async Task VerifyIdempotency_WhenSameStoredEventProjectedTwice_Should_NotChangeReadModel()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient();
        var id = await RegisterAsync(client);
        var entry = await _fixture.EventAsync(id, "Register");
        await _fixture.ClearReadStoreAsync();

        await _fixture.ProjectAsync(entry);
        var afterFirst = JsonSerializer.Serialize(await _fixture.ReadClientAsync(id));
        await _fixture.ProjectAsync(entry);
        var afterSecond = JsonSerializer.Serialize(await _fixture.ReadClientAsync(id));

        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
        Assert.Equal(afterFirst, afterSecond);
    }

    private static async Task<Guid> RegisterAsync(HttpClient client)
    {
        var phone = "+7999" + Random.Shared.Next(0, 10_000_000).ToString("D7");
        var response = await client.PostAsJsonAsync("/api/v1/clients", new { phone });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("id").GetGuid();
    }
}
