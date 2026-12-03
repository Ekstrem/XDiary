namespace Client.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Client.Domain;
using Client.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;

public sealed class ClientEventHandler : IDomainEventHandler<IClients>, IObserver<IDomainEvent<IClients>>
{
    private readonly IServiceScopeFactory _scopeFactory;

    // BE-134 fix: hosted service резолвится из root-scope, а IReadModelStore/IReadRepository —
    // scoped (root их резолвить не может, Autofac DependencyResolutionException).
    // Поэтому хендлер держит только IServiceScopeFactory (singleton) и резолвит scoped на каждое событие.
    public ClientEventHandler(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public void OnNext(IDomainEvent<IClients> e) => _ = DependencyMetrics.TrackDelivery(e, nameof(ClientEventHandler), () => HandleAsync(e)).ContinueWith(t =>
    {
        if (t.IsFaulted) Console.Error.WriteLine($"[event] {e.Id} failed: {t.Exception?.GetBaseException().Message}");
    }, TaskScheduler.Default);
    public void OnError(Exception error) { }
    public void OnCompleted() { }

    public async Task HandleAsync(IDomainEvent<IClients> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return;
        using var scope = _scopeFactory.CreateScope();
        var readStore = scope.ServiceProvider.GetRequiredService<IReadModelStore<IClients, ClientReadModel>>();
        var readRepo = scope.ServiceProvider.GetRequiredService<IReadRepository<IClients, ClientReadModel>>();
        var existing = await readRepo.GetByIdAsync(domainEvent.Id, default) ?? new ClientReadModel { Id = domainEvent.Id };
        // Версия read-модели — версия команды; legacy high-existing + low incoming пропускаем к записи.
        var eventVersion = domainEvent.Command.Version;
        const long LegacyTimestampFloor = 1_000_000_000_000L;
        if (existing.Version >= eventVersion && (existing.Version < LegacyTimestampFloor || eventVersion >= LegacyTimestampFloor)) return;
        ClientProjection.ApplyVos(existing, vos);
        existing.Version = eventVersion;
        await readStore.UpsertAsync(existing);
    }
}
