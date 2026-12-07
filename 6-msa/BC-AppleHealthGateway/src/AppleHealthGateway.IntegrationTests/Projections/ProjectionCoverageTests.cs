using System.Net.Http.Json;
using System.Text.Json;
using AppleHealthGateway.Api.Events;
using AppleHealthGateway.Domain;
using AppleHealthGateway.IntegrationTests.Api;
using AppleHealthGateway.IntegrationTests.Infrastructure;
using AppleHealthGateway.InternalContracts;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using DigiTFactory.Libraries.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AppleHealthGateway.IntegrationTests.Projections;

/// <summary>QG707: реальный Postgres, production projector/rebuild и существующий projection handler.</summary>
public sealed class ProjectionCoverageTests : AppleHealthGatewayApiTestBase
{
    public ProjectionCoverageTests(AppleHealthGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task VerifyRebuildEquivalence_WhenReadStoreCleared_ShouldMatchIncrementalState()
    {
        if (Unavailable) return;
        var id = await CreateConfiguredAsync();
        var incremental = Snapshot(await Fixture.ReadAsync(id));

        await Fixture.ClearReadStoreAsync();
        Assert.Null(await Fixture.ReadAsync(id));
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IAppleHealthGateway>>().RebuildAsync();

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
        var id = await CreateConfiguredAsync();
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

    private async Task<Guid> CreateConfiguredAsync()
    {
        using var client = Fixture.CreateClient(Guid.NewGuid());
        using var response = await client.PostAsJsonAsync("/api/v1/apple-health/configure", new { Metrics = new[] { "hr", "sleep" } });
        await AssertStatusAsync(response, System.Net.HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("id").GetGuid();
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.ReadAsync(id))?.Metrics.Count == 2));
        return id;
    }

    private static string Snapshot(AppleImportReadModel? model)
        => model is null ? "<none>" : JsonSerializer.Serialize(model);
}
