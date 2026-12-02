using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portability.Api.Events;
using Portability.Domain;
using Portability.Domain.Implementation;
using Portability.IntegrationTests.Infrastructure;
using Portability.InternalContracts;
using XDiary.Contracts;
using Xunit;

namespace Portability.IntegrationTests.Projections;

/// <summary>QG707: rebuild == incremental и повторная доставка на реальном Postgres.</summary>
[Collection(PortabilityApiCollectionDefinition.Name)]
[Trait("Requires", "Postgres")]
public sealed class ProjectionCoverageTests
{
    private readonly PortabilityApiFixture _fixture;

    public ProjectionCoverageTests(PortabilityApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task VerifyRebuildEquivalence_When_ReadStoreClearedAndRebuilt_Should_MatchIncrementalState()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        var id = Guid.NewGuid();
        using var client = _fixture.CreateClient(owner);
        using (var response = await client.PostAsJsonAsync("/api/v1/portability/import/records", new { Id = id, Rows = new[] { "id,name", "1,Rebuild" } }))
        {
            var payload = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Import failed: {(int)response.StatusCode} {payload}");
        }
        Assert.True(await _fixture.WaitForAsync(async () => (await _fixture.ReadAsync(id))?.Rows.Contains("1,Rebuild") == true));

        var incremental = Snapshot(await _fixture.ReadAsync(id));
        await _fixture.ClearReadStoreAsync();
        Assert.Null(await _fixture.ReadAsync(id));

        using var scope = _fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IPortability>>().RebuildAsync();

        var rebuilt = Snapshot(await _fixture.ReadAsync(id));
        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incremental),
            () => Task.FromResult(rebuilt),
            (a, b) => string.Equals(a, b, StringComparison.Ordinal));
    }

    [Fact]
    public async Task VerifyIdempotency_When_SameEventDeliveredTwice_Should_NotChangeReadModel()
    {
        if (!_fixture.Available) return;
        var id = Guid.NewGuid();
        var command = CommandToAggregate.Commit(Guid.NewGuid(), "ImportRecords", "Portability", 101);
        var result = Aggregate.CreateInstance(new AnemicModel { Id = id, Version = 100 })
            .ImportRecords(new[] { "id,name", "1,Once" }, Guid.NewGuid(), command);
        var domainEvent = result.Event;
        var handler = _fixture.Factory.Services.GetRequiredService<PortabilityEventHandler>();

        await handler.HandleAsync(domainEvent);
        var afterFirst = Snapshot(await _fixture.ReadAsync(id));
        await handler.HandleAsync(domainEvent);
        var afterSecond = Snapshot(await _fixture.ReadAsync(id));

        Assert.NotEqual("<none>", afterFirst);
        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
    }

    private static string Snapshot(CsvDocumentReadModel? model)
        => model is null ? "<none>" : JsonSerializer.Serialize(model);
}
