namespace Client.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Client.Domain;
using Client.InternalContracts;
using Microsoft.Extensions.DependencyInjection;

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

    public void OnNext(IDomainEvent<IClients> e) => _ = HandleAsync(e).ContinueWith(t =>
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
        // BE-134 follow-up (@TL 04:55): register-событие несёт Version = ms-таймстамп (1795053…), а verify — маленькое число (2).
        // Без порога existing.Version (ms) >= domainEvent.Version (2) отбрасывает verify → verified остаётся false.
        const long LegacyTimestampFloor = 1_000_000_000_000L;
        if (existing.Version >= domainEvent.Version && existing.Version < LegacyTimestampFloor) return;
        ClientProjection.ApplyVos(existing, vos);
        existing.Version = domainEvent.Version;
        await readStore.UpsertAsync(existing);
    }
}
