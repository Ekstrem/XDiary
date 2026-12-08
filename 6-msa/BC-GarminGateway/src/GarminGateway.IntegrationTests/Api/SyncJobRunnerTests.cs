using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using GarminGateway.Application.Garmin;
using GarminGateway.IntegrationTests.Infrastructure;
using Xunit;

namespace GarminGateway.IntegrationTests.Api;

/// <summary>BE-178 шаг 3: фоновый SyncJob на реальном host/Postgres с управляемым Garmin-фейком.</summary>
public sealed class SyncJobRunnerTests : GarminGatewayApiTestBase
{
    public SyncJobRunnerTests(GarminGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task SyncJob_WhenInitialWindowSucceeds_ShouldDownloadChunksAndMoveLastSync()
    {
        if (Unavailable) return;
        var apiKey = NewKey();
        Fixture.Garmin.OnActivities = (key, from, _, _) => key == apiKey
            ? Task.FromResult<IReadOnlyList<GarminActivityDto>>(new[]
            {
                new GarminActivityDto
                {
                    ActivityId = $"success-{from:yyyyMMdd}", Name = "Morning", Type = "running",
                    StartTimeLocal = $"{from:yyyy-MM-dd} 07:15:00", DurationSeconds = 1800,
                },
            })
            : Empty();
        try
        {
            var started = await StartAsync(apiKey);

            Assert.True(await WaitForStatusAsync(started.JobId, "done"), "job не завершился");
            var job = await Fixture.JobAsync(started.JobId);
            var calls = Calls(apiKey);
            var activities = (await Fixture.ActivitiesAsync()).Where(x => x.JobId == started.JobId).ToArray();
            var sync = await Fixture.ReadAsync(started.AggregateId);

            Assert.Equal(13, calls.Length);
            Assert.All(calls, call => Assert.InRange(call.To.DayNumber - call.From.DayNumber + 1, 1, 30));
            Assert.Equal(365, job!.TotalDays);
            Assert.Equal(365, job.LoadedDays);
            Assert.Equal(13, activities.Length);
            Assert.False(string.IsNullOrEmpty(sync!.LastSync));
            // Connect + Sync + CompleteSyncJob; ни одного ES-события на занятие.
            Assert.Equal(3, await Fixture.EventCountAsync(started.AggregateId));
        }
        finally
        {
            Fixture.Garmin.OnActivities = null;
        }
    }

    [Fact]
    public async Task SyncJob_WhenUpstreamFailsOnChunk3_ShouldKeepLastSyncAndWindowForRetry()
    {
        if (Unavailable) return;
        var apiKey = NewKey();
        var attempts = 0;
        Fixture.Garmin.OnActivities = (key, from, _, _) =>
        {
            if (key != apiKey) return Empty();
            attempts++;
            return attempts == 3
                ? throw new HttpRequestException("chunk3 down")
                : Task.FromResult<IReadOnlyList<GarminActivityDto>>(new[]
                {
                    new GarminActivityDto
                    {
                        ActivityId = $"failed-job-{from:yyyyMMdd}", Name = "Morning", Type = "running",
                        StartTimeLocal = $"{from:yyyy-MM-dd} 07:15:00", DurationSeconds = 600,
                    },
                });
        };
        try
        {
            var started = await StartAsync(apiKey);

            Assert.True(await WaitForStatusAsync(started.JobId, "failed"), "job не перешёл в failed");
            var failed = await Fixture.JobAsync(started.JobId);
            var sync = await Fixture.ReadAsync(started.AggregateId);
            var activities = (await Fixture.ActivitiesAsync()).Where(x => x.JobId == started.JobId).ToArray();

            Assert.Equal(3, Calls(apiKey).Length);
            Assert.Equal(60, failed!.LoadedDays);
            Assert.Contains("chunk3 down", failed.Error);
            Assert.Equal(string.Empty, sync!.LastSync);
            Assert.Equal(2, activities.Length);
            Assert.Equal(3, await Fixture.EventCountAsync(started.AggregateId));
            // Durable окно не потеряно; доменный Sync_WhenJobFailed... доказывает его повтор после throttle.
            Assert.Equal("initial", failed.Mode);
            Assert.Equal(365, failed.TotalDays);
        }
        finally
        {
            Fixture.Garmin.OnActivities = null;
        }
    }

    [Fact]
    public async Task Garmin429_WhenRetryAfterExceedsLocalInterval_ShouldWaitAndRetrySameChunk()
    {
        if (Unavailable) return;
        var apiKey = NewKey();
        var attempts = 0;
        Fixture.Garmin.OnActivities = (key, _, _, _) =>
        {
            if (key != apiKey) return Empty();
            attempts++;
            return attempts == 1
                ? throw new GarminRateLimitedException(TimeSpan.FromMilliseconds(80))
                : Empty();
        };
        var watch = Stopwatch.StartNew();
        try
        {
            var started = await StartAsync(apiKey);

            Assert.True(await WaitForStatusAsync(started.JobId, "done"), "job после 429 не завершился");
            watch.Stop();
            var calls = Calls(apiKey);

            Assert.True(calls.Length >= 2);
            Assert.Equal(calls[0].From, calls[1].From);
            Assert.Equal(calls[0].To, calls[1].To);
            Assert.True(watch.Elapsed >= TimeSpan.FromMilliseconds(60), $"Retry-After не выдержан: {watch.Elapsed}");
        }
        finally
        {
            Fixture.Garmin.OnActivities = null;
        }
    }

    [Fact]
    public void SyncJobRunner_DelayFor_WhenRetryAfterExceedsLocal_ShouldUseUpstream()
    {
        Assert.Equal(TimeSpan.FromSeconds(12), SyncJobRunner.DelayFor(TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(12)));
    }

    [Fact]
    public void SyncJobRunner_DelayFor_WhenRetryAfterBelowLocal_ShouldKeepLocal()
    {
        Assert.Equal(TimeSpan.FromSeconds(1.5), SyncJobRunner.DelayFor(TimeSpan.FromSeconds(1.5), TimeSpan.FromMilliseconds(100)));
    }

    private async Task<(Guid AggregateId, Guid JobId)> StartAsync(string apiKey)
    {
        var clientId = Guid.NewGuid();
        using var client = Fixture.CreateClient(clientId);
        using (var connect = await client.PostAsJsonAsync("/api/v1/garmin/connect", new
        {
            Credentials = new { ApiKey = apiKey, TokenExpiry = "2999-01-01T00:00:00+00:00" }
        }))
            await AssertStatusAsync(connect, HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.AllAsync()).Any(x => x.ClientId == clientId)));
        var aggregateId = (await Fixture.AllAsync()).Single(x => x.ClientId == clientId).Id;

        using (var sync = await client.PostAsJsonAsync("/api/v1/garmin/sync", new { Config = new { Metrics = new[] { "hr" }, WindowDays = 7 } }))
            await AssertStatusAsync(sync, HttpStatusCode.OK);
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.JobsAsync()).Any(x => x.ClientId == clientId)));
        var job = (await Fixture.JobsAsync()).Single(x => x.ClientId == clientId);
        return (aggregateId, job.Id);
    }

    private (string ApiKey, DateOnly From, DateOnly To)[] Calls(string apiKey)
        => Fixture.Garmin.Calls.Where(x => x.ApiKey == apiKey).ToArray();

    private Task<bool> WaitForStatusAsync(Guid jobId, string status)
        => Fixture.WaitForAsync(async () => string.Equals((await Fixture.JobAsync(jobId))?.Status, status, StringComparison.Ordinal), 20000);

    private static string NewKey() => $"test-{Guid.NewGuid():N}";

    private static Task<IReadOnlyList<GarminActivityDto>> Empty()
        => Task.FromResult<IReadOnlyList<GarminActivityDto>>(Array.Empty<GarminActivityDto>());
}
