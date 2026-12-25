using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using XDiary.Contracts;
using Xunit;

namespace GarminGateway.Domain.Tests;

/// <summary>BE-178 шаг 3: серверное окно SyncJob и durable-решения Complete/Fail.</summary>
public sealed class SyncJobTests
{
    private const string FutureExpiry = "2999-01-01T00:00:00+00:00";

    private static IGarminGatewayAnemicModel Connected()
        => Aggregate.CreateInstance(new AnemicModel())
            .Connect(Guid.NewGuid(), Credentials.CreateInstance("key", "token", FutureExpiry), AggregateTestCommand.Create("Connect"))
            .Model();

    private static ISyncConfig Config(int windowDays = 30) => SyncConfig.CreateInstance(new[] { "hr" }, windowDays);

    private static IGarminGatewayAnemicModel Started(IGarminGatewayAnemicModel? model = null)
        => Aggregate.CreateInstance(model ?? Connected()).Sync(Config(), AggregateTestCommand.Create("Sync")).Model();

    private static IGarminGatewayAnemicModel WithoutThrottle(IGarminGatewayAnemicModel model)
        => model is AnemicModel anemic
            ? anemic with { LastSyncStartedAt = DateTimeOffset.UtcNow.AddSeconds(-301).ToString("o") }
            : model;

    [Fact]
    public void Sync_WhenLastSyncEmpty_ShouldPlanInitial365Days()
    {
        var result = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        var job = result.Model().CurrentJob!;
        var to = DateOnly.Parse(job.To);
        Assert.Equal("initial", job.Mode);
        Assert.Equal(to.AddDays(-365), DateOnly.Parse(job.From));
        Assert.Equal(365, job.TotalDays);
        Assert.Equal(0, job.LoadedDays);
        Assert.Equal("running", job.Status);
        Assert.NotEqual(Guid.Empty, job.JobId);
        Assert.NotEqual(Guid.Empty, job.ClientId);
        // Проверяем сам durable payload, а не только Model(): именно он попадёт в ES/rebuild.
        var eventJob = Assert.IsAssignableFrom<ISyncJob>(result.Event.ChangedValueObjects["SyncJob"]);
        Assert.Equal(job.JobId, eventJob.JobId);
    }

    [Fact]
    public void Sync_WhenLastSyncSet_ShouldPlanIncrementalFromLastSyncMinus1Day()
    {
        var connected = (AnemicModel)Connected();
        var cursor = DateTimeOffset.UtcNow.AddDays(-10);
        var withCursor = connected with { LastSync = cursor.ToString("o") };

        var result = Aggregate.CreateInstance(withCursor).Sync(Config(), AggregateTestCommand.Create("Sync"));

        var job = result.Model().CurrentJob!;
        Assert.Equal("incremental", job.Mode);
        Assert.Equal(DateOnly.FromDateTime(cursor.UtcDateTime).AddDays(-1), DateOnly.Parse(job.From));
        Assert.Equal(DateOnly.FromDateTime(DateTimeOffset.Parse(job.StartedAt).UtcDateTime), DateOnly.Parse(job.To));
        Assert.Equal(11, job.TotalDays);
    }

    [Fact]
    public void Sync_WhenWindowDaysSent_ShouldIgnoreIt()
    {
        var model = Connected();

        var zero = Aggregate.CreateInstance(model).Sync(Config(0), AggregateTestCommand.Create("Sync"));
        var seven = Aggregate.CreateInstance(model).Sync(Config(7), AggregateTestCommand.Create("Sync"));

        Assert.Equal(DomainOperationResultEnum.Success, zero.Result);
        Assert.Equal(zero.Model().CurrentJob!.From, seven.Model().CurrentJob!.From);
        Assert.Equal(zero.Model().CurrentJob!.To, seven.Model().CurrentJob!.To);
        Assert.Equal(365, zero.Model().CurrentJob!.TotalDays);
        Assert.Equal(365, seven.Model().CurrentJob!.TotalDays);
    }

    [Fact]
    public void CompleteSyncJob_ShouldMoveLastSync()
    {
        var started = Started();
        var jobId = started.CurrentJob!.JobId;

        var result = Aggregate.CreateInstance(started).CompleteSyncJob(jobId, 365, AggregateTestCommand.Create("CompleteSyncJob"));

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.True(DateTimeOffset.TryParse(result.Model().LastSync, out var completed));
        Assert.InRange(completed, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal("done", result.Model().CurrentJob!.Status);
        Assert.Equal(365, result.Model().CurrentJob!.LoadedDays);
        Assert.Equal(jobId, result.Model().CurrentJob!.JobId);
        var eventJob = Assert.IsAssignableFrom<ISyncJob>(result.Event.ChangedValueObjects["SyncJob"]);
        Assert.Equal(365, eventJob.LoadedDays);
    }

    [Fact]
    public void FailSyncJob_ShouldNotMoveLastSync()
    {
        var started = Started();
        var jobId = started.CurrentJob!.JobId;

        var result = Aggregate.CreateInstance(started).FailSyncJob(jobId, "chunk failed", AggregateTestCommand.Create("FailSyncJob"), loadedDays: 60);

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.Equal(started.LastSync, result.Model().LastSync);
        Assert.Equal("failed", result.Model().CurrentJob!.Status);
        Assert.Equal("chunk failed", result.Model().CurrentJob!.Error);
        Assert.Equal(60, result.Model().CurrentJob!.LoadedDays);
    }

    [Fact]
    public void Sync_WhenJobFailed_ShouldNotSkipWindowOnNextRun()
    {
        var started = Started();
        var failed = Aggregate.CreateInstance(started)
            .FailSyncJob(started.CurrentJob!.JobId, "upstream", AggregateTestCommand.Create("FailSyncJob"))
            .Model();

        var next = Aggregate.CreateInstance(WithoutThrottle(failed)).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal(DomainOperationResultEnum.Success, next.Result);
        Assert.Equal(started.CurrentJob!.From, next.Model().CurrentJob!.From);
        Assert.Equal(started.CurrentJob.Mode, next.Model().CurrentJob.Mode);
        Assert.NotEqual(started.CurrentJob.JobId, next.Model().CurrentJob.JobId);
    }

    [Fact]
    public void SyncJobNotRunningValidator_WhenJobRunning_ShouldRejectSecondSync()
    {
        var started = WithoutThrottle(Started());

        var result = Aggregate.CreateInstance(started).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal("job_running", result.ErrorMessage());
    }

    [Fact]
    public void SyncJobRunningValidator_CompleteSyncJob_WhenJobIdMismatch_ShouldRejectAndKeepCursor()
    {
        var started = Started();

        var result = Aggregate.CreateInstance(started)
            .CompleteSyncJob(Guid.NewGuid(), 365, AggregateTestCommand.Create("CompleteSyncJob"));

        Assert.Equal("job_not_running", result.ErrorMessage());
        Assert.Equal(started.LastSync, result.Model().LastSync);
        Assert.Equal("running", result.Model().CurrentJob!.Status);
    }

    [Fact]
    public void SyncJobRunningValidator_FailSyncJob_WhenAlreadyDone_ShouldReject()
    {
        var started = Started();
        var done = Aggregate.CreateInstance(started)
            .CompleteSyncJob(started.CurrentJob!.JobId, 365, AggregateTestCommand.Create("CompleteSyncJob"))
            .Model();

        var result = Aggregate.CreateInstance(done)
            .FailSyncJob(started.CurrentJob.JobId, "late failure", AggregateTestCommand.Create("FailSyncJob"));

        Assert.Equal("job_not_running", result.ErrorMessage());
        Assert.Equal("done", result.Model().CurrentJob!.Status);
    }
}
