using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DigiTFactory.Libraries.Testing;
using Catalog.IntegrationTests.Infrastructure;
using Xunit;

namespace Catalog.IntegrationTests.Projections;

/// <summary>QG707 на реальном Catalog Postgres host: rebuild == incremental и повторная доставка.</summary>
[Collection(CatalogApiCollectionDefinition.Name)]
public sealed class ProjectionCoverageTests
{
    private readonly CatalogApiFixture _fixture;

    public ProjectionCoverageTests(CatalogApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task VerifyRebuildEquivalence_WhenReadStoreCleared_Should_MatchIncrementalState()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        var id = await AddItemAsync(client);
        Assert.True(await _fixture.WaitForAsync(async () => await _fixture.ReadItemAsync(id) is not null), "Начальная проекция Catalog не сошлась");
        var details = await client.PostAsJsonAsync($"/api/v1/catalog/{id}/details", new
        {
            aggregateId = Guid.NewGuid(),
            photo = "coverage-photo",
            notes = "coverage-notes",
            brand = "coverage-brand",
            fantasyPartner = "coverage-partner"
        });
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.True(await _fixture.WaitForAsync(async () =>
        {
            var stored = await _fixture.ReadItemAsync(id);
            return stored?.Brand == "coverage-brand" && stored.Notes == "coverage-notes";
        }), "Incremental Catalog projection не сошлась");

        var incremental = JsonSerializer.Serialize(await _fixture.ReadItemAsync(id));
        await _fixture.ClearReadStoreAsync();
        Assert.Null(await _fixture.ReadItemAsync(id));
        await _fixture.RebuildAsync();
        var rebuilt = JsonSerializer.Serialize(await _fixture.ReadItemAsync(id));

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
        var id = await AddItemAsync(client);
        Assert.True(await _fixture.WaitForAsync(async () => await _fixture.ReadItemAsync(id) is not null), "Начальная проекция Catalog не сошлась");
        var entry = await _fixture.EventAsync(id, "AddItem");
        await _fixture.ClearReadStoreAsync();

        await _fixture.ProjectAsync(entry);
        var afterFirst = JsonSerializer.Serialize(await _fixture.ReadItemAsync(id));
        await _fixture.ProjectAsync(entry);
        var afterSecond = JsonSerializer.Serialize(await _fixture.ReadItemAsync(id));

        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
        Assert.Equal(afterFirst, afterSecond);
    }

    private static async Task<Guid> AddItemAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/catalog", new
        {
            id = (Guid?)null,
            kind = "toy",
            name = "Coverage Ball"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("id").GetGuid();
    }
}
