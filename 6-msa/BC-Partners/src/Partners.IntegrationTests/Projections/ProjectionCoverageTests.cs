using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DigiTFactory.Libraries.Testing;
using Partners.IntegrationTests.Infrastructure;
using Xunit;

namespace Partners.IntegrationTests.Projections;

/// <summary>QG707 на реальном Partners Postgres host: rebuild == incremental и повторная доставка.</summary>
[Collection(PartnersApiCollectionDefinition.Name)]
public sealed class ProjectionCoverageTests
{
    private readonly PartnersApiFixture _fixture;

    public ProjectionCoverageTests(PartnersApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task VerifyRebuildEquivalence_WhenReadStoreCleared_Should_MatchIncrementalState()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        var id = await RegisterAsync(client);
        var profile = await client.PostAsJsonAsync($"/api/v1/partners/{id}/profile", new
        {
            aggregateId = id,
            photo = "coverage-photo",
            gender = "female",
            notes = "coverage-notes"
        });
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.True(await _fixture.WaitForAsync(async () =>
        {
            var stored = await _fixture.ReadPartnerAsync(id);
            return stored?.Photo == "coverage-photo" && stored.Notes == "coverage-notes";
        }), "Incremental Partners projection не сошлась");

        var incremental = JsonSerializer.Serialize(await _fixture.ReadPartnerAsync(id));
        await _fixture.ClearReadStoreAsync();
        Assert.Null(await _fixture.ReadPartnerAsync(id));
        await _fixture.RebuildAsync();
        var rebuilt = JsonSerializer.Serialize(await _fixture.ReadPartnerAsync(id));

        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incremental),
            () => Task.FromResult(rebuilt),
            (a, b) => a == b);
    }

    [Fact]
    public async Task VerifyIdempotency_WhenSameStoredEventProjectedTwice_Should_NotChangeReadModel()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        var id = await RegisterAsync(client);
        var entry = await _fixture.EventAsync(id, "Register");
        await _fixture.ClearReadStoreAsync();

        await _fixture.ProjectAsync(entry);
        var afterFirst = JsonSerializer.Serialize(await _fixture.ReadPartnerAsync(id));
        await _fixture.ProjectAsync(entry);
        var afterSecond = JsonSerializer.Serialize(await _fixture.ReadPartnerAsync(id));

        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
        Assert.Equal(afterFirst, afterSecond);
    }

    private static async Task<Guid> RegisterAsync(HttpClient client)
    {
        var id = Guid.NewGuid();
        var response = await client.PostAsJsonAsync("/api/v1/partners", new { id, name = "Coverage Partner" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return id;
    }
}
