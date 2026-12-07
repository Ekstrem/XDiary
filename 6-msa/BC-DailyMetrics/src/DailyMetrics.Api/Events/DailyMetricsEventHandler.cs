namespace DailyMetrics.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using DailyMetrics.Domain;
using DailyMetrics.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;

public sealed class DailyMetricsEventHandler : IDomainEventHandler<IDailyMetrics>, IObserver<IDomainEvent<IDailyMetrics>>
{
    private readonly IServiceScopeFactory _scopeFactory;

    // hosted service резолвится из root-scope, а IReadModelStore/IReadRepository — scoped (класс BE-134).
    public DailyMetricsEventHandler(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public void OnNext(IDomainEvent<IDailyMetrics> e) => _ = DependencyMetrics.TrackDelivery(e, nameof(DailyMetricsEventHandler), () => HandleAsync(e)).ContinueWith(t =>
    {
        if (t.IsFaulted) Console.Error.WriteLine($"[event] {e.Id} failed: {t.Exception?.GetBaseException().Message}");
    }, TaskScheduler.Default);
    public void OnError(Exception error) { }
    public void OnCompleted() { }

    public async Task HandleAsync(IDomainEvent<IDailyMetrics> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return;
        using var scope = _scopeFactory.CreateScope();
        var readStore = scope.ServiceProvider.GetRequiredService<IReadModelStore<IDailyMetrics, DailyMetricsReadModel>>();
        var readRepo = scope.ServiceProvider.GetRequiredService<IReadRepository<IDailyMetrics, DailyMetricsReadModel>>();
        var existing = await readRepo.GetByIdAsync(domainEvent.Id, default) ?? new DailyMetricsReadModel { Id = domainEvent.Id };
        // Command.Version — новая версия агрегата; legacy-timestamp строки не блокируют первое событие.
        var eventVersion = domainEvent.Command.Version;
        const long LegacyTimestampFloor = 1_000_000_000_000L;
        if (existing.Version >= eventVersion && (existing.Version < LegacyTimestampFloor || eventVersion >= LegacyTimestampFloor)) return;
        DailyMetricsProjection.ApplyVos(existing, vos);
        existing.Version = eventVersion;
        await readStore.UpsertAsync(existing);
    }
}
