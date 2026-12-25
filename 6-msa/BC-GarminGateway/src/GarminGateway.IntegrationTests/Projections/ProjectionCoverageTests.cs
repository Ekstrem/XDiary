using System.Net.Http.Json;
using System.Text.Json;
using GarminGateway.Api.Events;
using GarminGateway.Domain;
using GarminGateway.IntegrationTests.Api;
using GarminGateway.IntegrationTests.Infrastructure;
using GarminGateway.InternalContracts;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using DigiTFactory.Libraries.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GarminGateway.IntegrationTests.Projections;

/// <summary>QG707: реальный Postgres, production projector/rebuild и существующий projection handler.</summary>
public sealed class ProjectionCoverageTests : GarminGatewayApiTestBase
{
    public ProjectionCoverageTests(GarminGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task VerifyRebuildEquivalence_WhenReadStoreCleared_ShouldMatchIncrementalState()
    {
        if (Unavailable) return;
        var id = await CreateConnectedAsync();
        var incremental = Snapshot(await Fixture.ReadAsync(id));

        await Fixture.ClearReadStoreAsync();
        Assert.Null(await Fixture.ReadAsync(id));
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IGarminGateway>>().RebuildAsync();

        var rebuilt = Snapshot(await Fixture.ReadAsync(id));
        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incremental),
            () => Task.FromResult(rebuilt),
            (a, b) => a.Equals(b));
        Assert.NotEqual("<none>", rebuilt);
    }

    [Fact]
    public async Task VerifyIdempotency_WhenStoredEventProjectedTwice_ShouldNotChangeReadModel()
    {
        if (Unavailable) return;
        var id = await CreateConnectedAsync();
        var entry = await Fixture.EventAsync(id);
        Assert.NotNull(entry);
        await Fixture.ClearReadStoreAsync();

        using var scope = Fixture.Factory.Services.CreateScope();
        var projector = scope.ServiceProvider.GetRequiredService<IEventProjector>();
        await projector.ProjectAsync(entry);
        var afterFirst = Snapshot(await Fixture.ReadAsync(id));
        await projector.ProjectAsync(entry);
        var afterSecond = Snapshot(await Fixture.ReadAsync(id));

        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
        Assert.NotEqual("<none>", afterFirst);
    }

    [Fact]
    public async Task VerifyRebuildEquivalence_WhenSyncJobCompleted_ShouldMatchBothEventSourcedStores()
    {
        if (Unavailable) return;
        Fixture.Garmin.OnActivities = null;
        var clientId = Guid.NewGuid();
        using var client = Fixture.CreateClient(clientId);
        using (var connect = await client.PostAsJsonAsync("/api/v1/garmin/connect", new
        {
            Credentials = new { ApiKey = "job-rebuild", TokenExpiry = "2999-01-01T00:00:00+00:00" }
        }))
            await AssertStatusAsync(connect, System.Net.HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == clientId)));
        var aggregateId = (await Fixture.AllAsync()).Single(x => x.ClientId == clientId).Id;
        using (var sync = await client.PostAsJsonAsync("/api/v1/garmin/sync", new { Config = new { Metrics = new[] { "hr" }, WindowDays = 7 } }))
            await AssertStatusAsync(sync, System.Net.HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.JobsAsync()).Any(x => x.ClientId == clientId && x.Status == "done"), 20000));

        var incrementalSync = Snapshot(await Fixture.ReadAsync(aggregateId));
        var incrementalJobs = JsonSerializer.Serialize((await Fixture.JobsAsync()).Where(x => x.ClientId == clientId).OrderBy(x => x.Id));
        await Fixture.ClearEventSourcedReadStoresAsync();
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IGarminGateway>>().RebuildAsync();

        var rebuiltSync = Snapshot(await Fixture.ReadAsync(aggregateId));
        var rebuiltJobs = JsonSerializer.Serialize((await Fixture.JobsAsync()).Where(x => x.ClientId == clientId).OrderBy(x => x.Id));
        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incrementalSync), () => Task.FromResult(rebuiltSync), (a, b) => a.Equals(b));
        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incrementalJobs), () => Task.FromResult(rebuiltJobs), (a, b) => a.Equals(b));
        Assert.NotEqual("<none>", rebuiltSync);
        Assert.Contains("\"Status\":\"done\"", rebuiltJobs);
    }

    private async Task<Guid> CreateConnectedAsync()
    {
        var clientId = Guid.NewGuid();
        using var client = Fixture.CreateClient(clientId);
        using var response = await client.PostAsJsonAsync("/api/v1/garmin/connect", new
        {
            Credentials = new { ApiKey = "projection-key", TokenExpiry = "2999-01-01T00:00:00+00:00" }
        });
        await AssertStatusAsync(response, System.Net.HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == clientId && x.SourceId == "garmin")));
        return (await Fixture.AllAsync()).Single(x => x.ClientId == clientId && x.SourceId == "garmin").Id;
    }

    private static string Snapshot(GarminSyncReadModel? model)
        => model is null ? "<none>" : JsonSerializer.Serialize(model);
}
