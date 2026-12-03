namespace SomaticSeries.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using SomaticSeries.Domain;
using SomaticSeries.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;

public sealed class SomaticSeriesEventHandler : IDomainEventHandler<ISomaticSeries>, IObserver<IDomainEvent<ISomaticSeries>>
{
    private readonly IServiceScopeFactory _scopeFactory;

    // hosted service резолвится из root-scope, а IReadModelStore/IReadRepository — scoped (класс BE-134).
    public SomaticSeriesEventHandler(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public void OnNext(IDomainEvent<ISomaticSeries> e) => _ = DependencyMetrics.TrackDelivery(e, nameof(SomaticSeriesEventHandler), () => HandleAsync(e)).ContinueWith(t =>
    {
        if (t.IsFaulted) Console.Error.WriteLine($"[event] {e.Id} failed: {t.Exception?.GetBaseException().Message}");
    }, TaskScheduler.Default);
    public void OnError(Exception error) { }
    public void OnCompleted() { }

    public async Task HandleAsync(IDomainEvent<ISomaticSeries> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return;
        using var scope = _scopeFactory.CreateScope();
        var readStore = scope.ServiceProvider.GetRequiredService<IReadModelStore<ISomaticSeries, SomaticSeriesReadModel>>();
        var readRepo = scope.ServiceProvider.GetRequiredService<IReadRepository<ISomaticSeries, SomaticSeriesReadModel>>();
        var existing = await readRepo.GetByIdAsync(domainEvent.Id, default) ?? new SomaticSeriesReadModel { Id = domainEvent.Id };
        // QG-305/replay: версия проекции — Command.Version. Единственный legacy-обход:
        // старая timestamp-строка не блокирует новое low-version событие; timestamp-duplicates при этом пропускаются.
        var eventVersion = domainEvent.Command.Version;
        const long LegacyTimestampFloor = 1_000_000_000_000L;
        if (existing.Version >= eventVersion && (existing.Version < LegacyTimestampFloor || eventVersion >= LegacyTimestampFloor)) return;
        SomaticSeriesProjection.ApplyVos(existing, vos);
        existing.Version = eventVersion;
        await readStore.UpsertAsync(existing);
    }
}
