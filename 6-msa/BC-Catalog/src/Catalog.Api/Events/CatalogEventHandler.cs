namespace Catalog.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Catalog.Domain;
using Catalog.Domain.Implementation;
using Catalog.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;

public sealed class CatalogEventHandler : IDomainEventHandler<ICatalog>, IObserver<IDomainEvent<ICatalog>>
{
    private readonly IServiceScopeFactory _scopeFactory;

    // BE-134-класс: hosted service резолвится из root-scope, а IReadModelStore/IReadRepository — scoped
    // (Autofac DependencyResolutionException). Держим только IServiceScopeFactory и открываем scope на событие.
    public CatalogEventHandler(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public void OnNext(IDomainEvent<ICatalog> e) => _ = DependencyMetrics.TrackDelivery(e, nameof(CatalogEventHandler), () => HandleAsync(e)).ContinueWith(t =>
    {
        if (t.IsFaulted) Console.Error.WriteLine($"[event] {e.Id} failed: {t.Exception?.GetBaseException().Message}");
    }, TaskScheduler.Default);
    public void OnError(Exception error) { }
    public void OnCompleted() { }

    public async Task HandleAsync(IDomainEvent<ICatalog> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return;
        using var scope = _scopeFactory.CreateScope();
        var readStore = scope.ServiceProvider.GetRequiredService<IReadModelStore<ICatalog, CatalogReadModel>>();
        var readRepo = scope.ServiceProvider.GetRequiredService<IReadRepository<ICatalog, CatalogReadModel>>();
        var existing = await readRepo.GetByIdAsync(domainEvent.Id, default) ?? new CatalogReadModel { Id = domainEvent.Id };
        // Версия read-модели — версия команды; legacy high-existing + low incoming пропускаем к записи.
        var eventVersion = domainEvent.Command.Version;
        const long LegacyTimestampFloor = 1_000_000_000_000L;
        if (existing.Version >= eventVersion && (existing.Version < LegacyTimestampFloor || eventVersion >= LegacyTimestampFloor)) return;
        // BE-147: Remove несёт DeletedAt — удаляем строку из read-store, а не делаем Upsert.
        if (vos.TryGetValue("DeletedAt", out var d) && d is DeletedAtValueObject { Value: not null })
        {
            await readStore.DeleteAsync(domainEvent.Id, default);
            return;
        }
        CatalogProjection.ApplyVos(existing, vos);
        existing.Version = eventVersion;
        await readStore.UpsertAsync(existing);
    }
}
