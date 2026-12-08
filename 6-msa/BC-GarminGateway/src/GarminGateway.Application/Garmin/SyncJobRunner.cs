namespace GarminGateway.Application.Garmin;

using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.Channels;
using GarminGateway.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.InternalContracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using XDiary.Contracts;

/// <summary>
/// BE-178 шаг 3: фоновое выполнение durable SyncJob. Решения job — в ES; занятия и промежуточный
/// прогресс — только в read-store. Одна очередь на процесс исключает параллельные запросы к Garmin.
/// </summary>
public sealed class SyncJobRunner : BackgroundService, IDomainEventHandler<IGarminGateway>, IObserver<IDomainEvent<IGarminGateway>>
{
    private const int MaxChunkDays = 30;
    private const int PageSize = 100;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SyncJobRunner> _logger;
    private readonly TimeSpan _localPause;
    private readonly int _maxRateLimitRetries;
    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>();
    private readonly ConcurrentDictionary<Guid, byte> _queued = new();

    public SyncJobRunner(
        IEventBusConsumer consumer,
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<SyncJobRunner> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _localPause = TimeSpan.FromMilliseconds(configuration.GetValue("GarminSync:ChunkPauseMilliseconds", 1500));
        _maxRateLimitRetries = configuration.GetValue("GarminSync:MaxRateLimitRetries", 3);
        consumer.Subscribe(this);
    }

    public void OnNext(IDomainEvent<IGarminGateway> domainEvent)
    {
        if (domainEvent.Command.CommandName != "Sync") return;
        if (domainEvent.ChangedValueObjects.TryGetValue("SyncJob", out var value)
            && value is ISyncJob { Status: "running" } job)
            Enqueue(job.JobId);
    }

    public void OnError(Exception error) => _logger.LogError(error, "Garmin SyncJob event stream failed");
    public void OnCompleted() { }

    public Task HandleAsync(IDomainEvent<IGarminGateway> domainEvent)
    {
        OnNext(domainEvent);
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var recovery = RecoveryLoopAsync(stoppingToken);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RecoverRunningJobsAsync(stoppingToken);
                    while (await _queue.Reader.WaitToReadAsync(stoppingToken))
                    {
                        while (_queue.Reader.TryRead(out var jobId))
                        {
                            var retry = false;
                            try
                            {
                                retry = await ProcessJobAsync(jobId, stoppingToken);
                            }
                            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                            {
                                throw;
                            }
                            catch (Exception error)
                            {
                                _logger.LogError(error, "Garmin SyncJob {JobId} failed unexpectedly", jobId);
                                retry = true;
                            }
                            finally
                            {
                                _queued.TryRemove(jobId, out _);
                            }

                            if (retry)
                            {
                                await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
                                Enqueue(jobId);
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // Не переводим job в failed: running останется в read-store и будет продолжен после рестарта.
                    return;
                }
                catch (Exception error)
                {
                    // Supervisor не даёт hosted service умереть из-за временного сбоя recovery/канала.
                    _logger.LogError(error, "Garmin SyncJob runner recovery failed; retrying");
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
            }
        }
        finally
        {
            try { await recovery; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }
    }

    private async Task RecoveryLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            try
            {
                // InMemory bus не доставляет события другим репликам. Периодический scan даёт failover:
                // любой живой процесс подхватит running job, если creator умер после записи ES.
                await RecoverRunningJobsAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                _logger.LogError(error, "Garmin SyncJob periodic recovery failed");
            }
        }
    }

    internal static TimeSpan DelayFor(TimeSpan localPause, TimeSpan? retryAfter)
        => retryAfter is { } upstream && upstream > localPause ? upstream : localPause;

    private void Enqueue(Guid jobId)
    {
        if (_queued.TryAdd(jobId, 0)) _queue.Writer.TryWrite(jobId);
    }

    private async Task RecoverRunningJobsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var jobs = await scope.ServiceProvider.GetRequiredService<IGarminSyncJobStore>().GetRunningAsync(ct);
        foreach (var job in jobs) Enqueue(job.Id);
    }

    private async Task<bool> ProcessJobAsync(Guid jobId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var jobStore = services.GetRequiredService<IGarminSyncJobStore>();
        GarminSyncJobReadModel? job;
        try
        {
            job = await WaitForJobProjectionAsync(jobStore, jobId, ct);
        }
        catch (Exception error)
        {
            _logger.LogWarning(error, "Garmin SyncJob {JobId} projection read failed; retrying", jobId);
            return true;
        }
        if (job is null) return true;
        if (job.Status != "running") return false;
        var loadedDays = job.LoadedDays;
        IAsyncDisposable? clientLock = null;

        try
        {
            // Межпроцессный mutex: другая реплика/HTTP Sync уже работает с этим клиентом.
            clientLock = await jobStore.TryAcquireClientLockAsync(job.ClientId, ct);
            if (clientLock is null) return true;
            // После ожидания/конкуренции читаем статус повторно: другая реплика могла уже завершить job.
            job = await jobStore.GetAsync(jobId, ct);
            if (job is null) return true;
            if (job.Status != "running") return false;
            loadedDays = job.LoadedDays;

            var provider = services.GetRequiredService<IAggregateProvider<IGarminGateway, IGarminGatewayAggregate>>();
            var aggregate = await provider.GetAggregateAsync(job.AggregateId, ct);
            // Проекция может отставать. ES — источник истины: другая реплика могла уже записать done/failed,
            // поэтому до первого вызова Garmin сверяем jobId и статус именно в replayed aggregate.
            if (aggregate.CurrentJob is not { Status: "running" } current || current.JobId != job.Id) return false;
            var apiKey = aggregate.Credentials.ApiKey;
            var client = services.GetRequiredService<IGarminPersonalApiClient>();
            var activityStore = services.GetRequiredService<IGarminActivityStore>();
            var from = DateOnly.Parse(job.From, CultureInfo.InvariantCulture);
            var to = DateOnly.Parse(job.To, CultureInfo.InvariantCulture);

            for (var chunkFrom = from; chunkFrom <= to;)
            {
                var chunkTo = chunkFrom.AddDays(MaxChunkDays - 1);
                if (chunkTo > to) chunkTo = to;
                await DownloadChunkAsync(client, activityStore, job, apiKey, chunkFrom, chunkTo, ct);

                // TotalDays — длительность окна; inclusive-даты Garmin не должны дать прогресс > 100%.
                loadedDays = Math.Min(job.TotalDays, chunkTo.DayNumber - from.DayNumber + 1);
                await jobStore.UpdateProgressAsync(job.Id, loadedDays, ct);
                chunkFrom = chunkTo.AddDays(1);
            }
            if (!await CompleteAsync(job, loadedDays, ct)) return true;
            return false;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            _logger.LogWarning(error, "Garmin SyncJob {JobId} failed at {From}..{To}", job.Id, job.From, job.To);
            try
            {
                var recorded = await FailAsync(job, error.Message, loadedDays, ct);
                return !recorded;
            }
            catch (Exception failure)
            {
                // Если даже durable Fail не записан, job остаётся running и должен быть повторён.
                _logger.LogError(failure, "Garmin SyncJob {JobId} could not persist failure; retrying", jobId);
                return true;
            }
        }
        finally
        {
            // Lock держится и через Complete/Fail: новый Sync не может вклиниться до durable-решения.
            if (clientLock is not null) await clientLock.DisposeAsync();
        }
    }

    private static async Task<GarminSyncJobReadModel?> WaitForJobProjectionAsync(IGarminSyncJobStore store, Guid jobId, CancellationToken ct)
    {
        // ES publish и runner подписка не означают, что асинхронная MV уже записана.
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var job = await store.GetAsync(jobId, ct);
            if (job is not null) return job;
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
        }
        return null;
    }

    private async Task DownloadChunkAsync(
        IGarminPersonalApiClient client,
        IGarminActivityStore activityStore,
        GarminSyncJobReadModel job,
        string apiKey,
        DateOnly from,
        DateOnly to,
        CancellationToken ct)
    {
        var activities = await GetActivitiesWithRetryAsync(client, apiKey, from, to, ct);
        if (activities.Count >= PageSize)
        {
            // Полная страница не доказывает конец данных. Делим окно; для одного дня пагинация
            // не подтверждена контрактом, поэтому явно фейлим job вместо тихой потери занятий.
            if (from == to)
                throw new InvalidOperationException($"Garmin returned {PageSize} activities for {from:yyyy-MM-dd}; page completeness is not proven");
            var middle = from.AddDays((to.DayNumber - from.DayNumber) / 2);
            await DownloadChunkAsync(client, activityStore, job, apiKey, from, middle, ct);
            await DownloadChunkAsync(client, activityStore, job, apiKey, middle.AddDays(1), to, ct);
            return;
        }

        await activityStore.AppendAsync(job.Id, job.ClientId, activities, ct);
    }

    private async Task<IReadOnlyList<GarminActivityDto>> GetActivitiesWithRetryAsync(
        IGarminPersonalApiClient client,
        string apiKey,
        DateOnly from,
        DateOnly to,
        CancellationToken ct)
    {
        TimeSpan? retryAfter = null;
        for (var attempt = 0; ; attempt++)
        {
            // Первая попытка каждого запроса выдерживает локальную паузу; после 429 —
            // max(local, Retry-After). Повторяется тот же chunk, курсор не двигается.
            await Task.Delay(DelayFor(_localPause, retryAfter), ct);
            try
            {
                return await client.GetActivitiesAsync(apiKey, from, to, ct);
            }
            catch (GarminRateLimitedException error) when (attempt < _maxRateLimitRetries)
            {
                retryAfter = error.RetryAfter;
            }
        }
    }

    private async Task<bool> CompleteAsync(GarminSyncJobReadModel job, int loadedDays, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var provider = services.GetRequiredService<IAggregateProvider<IGarminGateway, IGarminGatewayAggregate>>();
        var observer = services.GetRequiredService<IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>>();
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IGarminGateway, IGarminGatewayAggregate>)provider)
            .GetAggregateWithCompletionAsync(job.AggregateId, ct);
        ((IObservable<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>)aggregate).Subscribe(observer);
        var result = aggregate.CompleteSyncJob(job.Id, loadedDays, AggregateCommandFactory.Create("CompleteSyncJob"));
        await completion;
        if (result.ErrorMessage() is { Length: > 0 } error)
            _logger.LogWarning("Garmin SyncJob {JobId} completion rejected: {Reason}", job.Id, error);
        return result.IsSuccess();
    }

    private async Task<bool> FailAsync(GarminSyncJobReadModel job, string error, int loadedDays, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var provider = services.GetRequiredService<IAggregateProvider<IGarminGateway, IGarminGatewayAggregate>>();
        var observer = services.GetRequiredService<IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>>();
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IGarminGateway, IGarminGatewayAggregate>)provider)
            .GetAggregateWithCompletionAsync(job.AggregateId, ct);
        ((IObservable<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>)aggregate).Subscribe(observer);
        var result = aggregate.FailSyncJob(job.Id, error, AggregateCommandFactory.Create("FailSyncJob"), loadedDays);
        await completion;
        if (result.ErrorMessage() is { Length: > 0 } reason)
            _logger.LogWarning("Garmin SyncJob {JobId} failure was not recorded: {Reason}", job.Id, reason);
        return result.IsSuccess();
    }
}
