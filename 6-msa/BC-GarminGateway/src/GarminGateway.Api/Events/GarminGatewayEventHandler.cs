namespace GarminGateway.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;

public sealed class GarminGatewayEventHandler : IDomainEventHandler<IGarminGateway>, IObserver<IDomainEvent<IGarminGateway>>
{
    private static readonly SemaphoreSlim[] AggregateGates = CreateGates();
    private readonly IServiceScopeFactory _scopeFactory;

    private static SemaphoreSlim[] CreateGates()
    {
        var gates = new SemaphoreSlim[64];
        for (var i = 0; i < gates.Length; i++) gates[i] = new SemaphoreSlim(1, 1);
        return gates;
    }

    private static SemaphoreSlim Gate(Guid key)
    {
        unchecked { return AggregateGates[(int)((uint)key.GetHashCode() % (uint)AggregateGates.Length)]; }
    }

    // hosted service резолвится из root-scope, а IReadModelStore/IReadRepository — scoped (класс BE-134).
    public GarminGatewayEventHandler(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public void OnNext(IDomainEvent<IGarminGateway> e) => _ = DependencyMetrics.TrackDelivery(e, nameof(GarminGatewayEventHandler), () => HandleAsync(e)).ContinueWith(t =>
    {
        if (t.IsFaulted) Console.Error.WriteLine($"[event] {e.Id} failed: {t.Exception?.GetBaseException().Message}");
    }, TaskScheduler.Default);
    public void OnError(Exception error) { }
    public void OnCompleted() { }

    public async Task HandleAsync(IDomainEvent<IGarminGateway> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return;

        // OnNext fire-and-forget: Connect/Sync/Complete одного агрегата могут прийти конкурентно.
        // Сериализация по aggregateId защищает read-modify-write обеих проекций (класс JournalEventHandler).
        var gate = Gate(domainEvent.Id);
        await gate.WaitAsync();
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var readStore = scope.ServiceProvider.GetRequiredService<IReadModelStore<IGarminGateway, GarminSyncReadModel>>();
            var readRepo = scope.ServiceProvider.GetRequiredService<IReadRepository<IGarminGateway, GarminSyncReadModel>>();
            var eventVersion = domainEvent.Command.Version;

            var existing = await readRepo.GetByIdAsync(domainEvent.Id, default) ?? new GarminSyncReadModel { Id = domainEvent.Id };
            if (!IsStale(existing.Version, eventVersion))
            {
                GarminGatewayProjection.ApplyVos(existing, vos);
                existing.Version = eventVersion;
                await readStore.UpsertAsync(existing);
            }

            if (vos.TryGetValue("SyncJob", out var jobValue) && jobValue is ISyncJob job && job.JobId != Guid.Empty)
            {
                var jobStore = scope.ServiceProvider.GetRequiredService<IReadModelStore<IGarminGateway, GarminSyncJobReadModel>>();
                var jobRepo = scope.ServiceProvider.GetRequiredService<IReadRepository<IGarminGateway, GarminSyncJobReadModel>>();
                var existingJob = await jobRepo.GetByIdAsync(job.JobId, default)
                    ?? new GarminSyncJobReadModel { Id = job.JobId };
                if (!IsStale(existingJob.Version, eventVersion))
                {
                    // Промежуточный LoadedDays обновляет runner напрямую; duplicate/более старое событие
                    // не должно откатить его. Финальный LoadedDays приходит в done/failed VO.
                    var progress = existingJob.LoadedDays;
                    GarminGatewayProjection.ApplyJobVos(existingJob, job, domainEvent.Id);
                    existingJob.LoadedDays = Math.Max(progress, existingJob.LoadedDays);
                    existingJob.Version = eventVersion;
                    await jobStore.UpsertAsync(existingJob);
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static bool IsStale(long existingVersion, long eventVersion)
    {
        const long LegacyTimestampFloor = 1_000_000_000_000L;
        return existingVersion >= eventVersion && (existingVersion < LegacyTimestampFloor || eventVersion >= LegacyTimestampFloor);
    }
}
