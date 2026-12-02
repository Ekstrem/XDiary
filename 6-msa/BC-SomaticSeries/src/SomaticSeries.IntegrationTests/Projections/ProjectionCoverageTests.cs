using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.Testing;
using Microsoft.Extensions.DependencyInjection;
using SomaticSeries.Api.Events;
using SomaticSeries.Domain;
using SomaticSeries.Domain.Implementation;
using SomaticSeries.IntegrationTests.Infrastructure;
using SomaticSeries.InternalContracts;
using XDiary.Contracts;
using Xunit;

namespace SomaticSeries.IntegrationTests.Projections;

/// <summary>QG707: rebuild == incremental и повторная доставка на реальном Postgres.</summary>
[Collection(SomaticSeriesApiCollectionDefinition.Name)]
[Trait("Requires", "Postgres")]
public sealed class ProjectionCoverageTests
{
    private readonly SomaticSeriesApiFixture _fixture;

    public ProjectionCoverageTests(SomaticSeriesApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task VerifyRebuildEquivalence_When_ReadStoreClearedAndRebuilt_Should_MatchIncrementalState()
    {
        if (!_fixture.Available) return;
        var owner = Guid.NewGuid();
        using var client = _fixture.CreateClient(owner);
        using (var response = await client.PostAsJsonAsync("/api/v1/somatic-series/points", new { T = "2026-11-19T10:00", Hr = 62, BodyBattery = 45 }))
        {
            var payload = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"RecordPoint failed: {(int)response.StatusCode} {payload}");
        }
        Assert.True(await _fixture.WaitForAsync(async () => (await _fixture.AllAsync()).Any(x => x.ClientId == owner && x.T == "2026-11-19T10:00")));

        var live = (await _fixture.AllAsync()).Single(x => x.ClientId == owner);
        var incremental = Snapshot(live);
        await _fixture.ClearReadStoreAsync();
        Assert.Null(await _fixture.ReadAsync(live.Id));

        using var scope = _fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<ISomaticSeries>>().RebuildAsync();

        var rebuilt = Snapshot(await _fixture.ReadAsync(live.Id));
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
        var command = CommandToAggregate.Commit(Guid.NewGuid(), "RecordPoint", "SomaticSeries", 101);
        var result = Aggregate.CreateInstance(new AnemicModel { Id = id, Version = 100 })
            .RecordPoint("2026-11-19T10:00", 62, 45, Guid.NewGuid(), command);
        var domainEvent = result.Event;
        var handler = _fixture.Factory.Services.GetRequiredService<SomaticSeriesEventHandler>();

        await handler.HandleAsync(domainEvent);
        var afterFirst = Snapshot(await _fixture.ReadAsync(id));
        await handler.HandleAsync(domainEvent);
        var afterSecond = Snapshot(await _fixture.ReadAsync(id));

        Assert.NotEqual("<none>", afterFirst);
        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
    }

    private static string Snapshot(SomaticSeriesReadModel? model)
        => model is null ? "<none>" : JsonSerializer.Serialize(model);
}
