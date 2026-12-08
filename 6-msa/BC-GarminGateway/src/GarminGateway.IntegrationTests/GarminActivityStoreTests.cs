using System.Net;
using System.Net.Http.Json;
using GarminGateway.Application.Garmin;
using GarminGateway.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using GarminGateway.Domain;
using Xunit;

namespace GarminGateway.IntegrationTests;

/// <summary>BE-178 шаг 3: garmin_activity — идемпотентные reference data вне Event Store.</summary>
public sealed class GarminActivityStoreTests : Api.GarminGatewayApiTestBase
{
    public GarminActivityStoreTests(GarminGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Append_WhenSameChunkRepeated_ShouldNotCreateDuplicates()
    {
        if (Unavailable) return;
        var clientId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var activities = new[] { Activity("act-1"), Activity("act-2") };
        var eventsBefore = await Fixture.EventCountAsync();

        using (var scope = Fixture.Factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IGarminActivityStore>();
            Assert.Equal(2, await store.AppendAsync(jobId, clientId, activities));
            Assert.Equal(0, await store.AppendAsync(jobId, clientId, activities));
        }

        Assert.Equal(2, (await Fixture.ActivitiesAsync()).Count(x => x.ClientId == clientId));
        Assert.Equal(eventsBefore, await Fixture.EventCountAsync());
    }

    [Fact]
    public async Task Append_WhenTwoClientsShareActivityId_ShouldKeepBothRows()
    {
        if (Unavailable) return;
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var activities = new[] { Activity("shared-act") };

        using (var scope = Fixture.Factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IGarminActivityStore>();
            await store.AppendAsync(Guid.NewGuid(), first, activities);
            await store.AppendAsync(Guid.NewGuid(), second, activities);
        }

        var rows = (await Fixture.ActivitiesAsync()).Where(x => x.ActivityId == "shared-act").ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { first, second }.OrderBy(x => x), rows.Select(x => x.ClientId).OrderBy(x => x));
    }

    [Fact]
    public async Task Rebuild_WhenActivitiesCleared_ShouldNotRestoreExternalReferenceData()
    {
        if (Unavailable) return;
        Fixture.Garmin.OnActivities = (key, from, _, _) => key == "external-test"
            ? Task.FromResult<IReadOnlyList<GarminActivityDto>>(new[]
            {
                new GarminActivityDto
                {
                    ActivityId = $"external-{from:yyyyMMdd}", Name = "External", Type = "running",
                    StartTimeLocal = $"{from:yyyy-MM-dd} 07:15:00", DurationSeconds = 300,
                },
            })
            : Task.FromResult<IReadOnlyList<GarminActivityDto>>(Array.Empty<GarminActivityDto>());
        try
        {
            var clientId = Guid.NewGuid();
            using var client = Fixture.CreateClient(clientId);
            using (var connect = await client.PostAsJsonAsync("/api/v1/garmin/connect", new
            {
                Credentials = new { ApiKey = "external-test", TokenExpiry = "2999-01-01T00:00:00+00:00" }
            }))
                await AssertStatusAsync(connect, HttpStatusCode.OK);
            Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == clientId)));
            var aggregateId = (await Fixture.AllAsync()).Single(x => x.ClientId == clientId).Id;
            using (var sync = await client.PostAsJsonAsync("/api/v1/garmin/sync", new { Config = new { Metrics = new[] { "hr" }, WindowDays = 7 } }))
                await AssertStatusAsync(sync, HttpStatusCode.OK);
            Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.JobsAsync()).Any(x => x.ClientId == clientId && x.Status == "done"), 20000));
            Assert.NotEmpty((await Fixture.ActivitiesAsync()).Where(x => x.ClientId == clientId));

            await Fixture.ClearActivitiesAsync(clientId);
            using var scope = Fixture.Factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IRebuildService<IGarminGateway>>().RebuildAsync();

            Assert.Empty((await Fixture.ActivitiesAsync()).Where(x => x.ClientId == clientId));
            Assert.NotNull(await Fixture.ReadAsync(aggregateId));
            Assert.Contains(await Fixture.JobsAsync(), x => x.ClientId == clientId && x.Status == "done");
        }
        finally
        {
            Fixture.Garmin.OnActivities = null;
        }
    }

    private static GarminActivityDto Activity(string id) => new()
    {
        ActivityId = id,
        Name = "Morning",
        Type = "running",
        StartTimeLocal = "2026-11-03 07:15:00",
        DurationSeconds = 600,
    };
}
