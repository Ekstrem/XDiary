namespace Journal.Api.Events;

using System.Diagnostics.Metrics;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Journal.Domain;
using Journal.Domain.Abstraction;
using Journal.Domain.Implementation;
using Journal.InternalContracts;
using XDiary.Contracts;

public sealed class JournalEventHandler : IDomainEventHandler<IJournal>, IObserver<IDomainEvent<IJournal>>
{
    private readonly IReadModelStore<IJournal, JournalReadModel>? _readStore;
    private readonly IReadRepository<IJournal, JournalReadModel>? _readRepo;
    private readonly IReadModelStore<IJournal, JournalDefaultsReadModel>? _defaultsStore;
    private readonly IReadRepository<IJournal, JournalDefaultsReadModel>? _defaultsRead;
    private readonly IServiceScopeFactory? _scopeFactory;

    /// <summary>
    /// BE-166: <c>OnNext</c> — fire-and-forget, события одного агрегата/клиента обрабатываются КОНКУРЕНТНО.
    /// Read-modify-write (запись MV по Command.Version, регистр defaults) без сериализации по ключу даёт
    /// lost update: поймано QG-707-покрытием (rebuild == incremental) — Place пропадал из регистра defaults.
    /// Сериализуем по ключу stripe-локами (ограничено, без роста словаря); коллизии только снижают параллелизм.
    /// </summary>
    private static readonly SemaphoreSlim[] AggregateGates = CreateGates();
    private static readonly SemaphoreSlim[] ClientGates = CreateGates();

    private static SemaphoreSlim[] CreateGates()
    {
        var gates = new SemaphoreSlim[64];
        for (var i = 0; i < gates.Length; i++) gates[i] = new SemaphoreSlim(1, 1);
        return gates;
    }

    private static SemaphoreSlim Gate(SemaphoreSlim[] gates, Guid key)
    {
        unchecked { return gates[(int)((uint)key.GetHashCode() % (uint)gates.Length)]; }
    }

    /// <summary>BE-151: per-event scope — scoped DbContext не живёт в singleton-хендлере.</summary>
    public JournalEventHandler(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public JournalEventHandler(
        IReadModelStore<IJournal, JournalReadModel> readStore,
        IReadRepository<IJournal, JournalReadModel> readRepo,
        IReadModelStore<IJournal, JournalDefaultsReadModel> defaultsStore,
        IReadRepository<IJournal, JournalDefaultsReadModel> defaultsRead)
    {
        _readStore = readStore;
        _readRepo = readRepo;
        _defaultsStore = defaultsStore;
        _defaultsRead = defaultsRead;
    }

    public async Task HandleAsync(IDomainEvent<IJournal> domainEvent)
    {
        if (_scopeFactory is not null)
        {
            using var scope = _scopeFactory.CreateScope();
            var sp = scope.ServiceProvider;
            await HandleCoreAsync(
                domainEvent,
                sp.GetRequiredService<IReadModelStore<IJournal, JournalReadModel>>(),
                sp.GetRequiredService<IReadRepository<IJournal, JournalReadModel>>(),
                sp.GetRequiredService<IReadModelStore<IJournal, JournalDefaultsReadModel>>(),
                sp.GetRequiredService<IReadRepository<IJournal, JournalDefaultsReadModel>>());
            return;
        }

        await HandleCoreAsync(domainEvent, _readStore!, _readRepo!, _defaultsStore!, _defaultsRead!);
    }

    private async Task HandleCoreAsync(
        IDomainEvent<IJournal> domainEvent,
        IReadModelStore<IJournal, JournalReadModel> readStore,
        IReadRepository<IJournal, JournalReadModel> readRepo,
        IReadModelStore<IJournal, JournalDefaultsReadModel> defaultsStore,
        IReadRepository<IJournal, JournalDefaultsReadModel> defaultsRead)
    {
        var gate = Gate(AggregateGates, domainEvent.Id);
        await gate.WaitAsync();
        try
        {
            await HandleCoreUngatedAsync(domainEvent, readStore, readRepo, defaultsStore, defaultsRead);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task HandleCoreUngatedAsync(
        IDomainEvent<IJournal> domainEvent,
        IReadModelStore<IJournal, JournalReadModel> readStore,
        IReadRepository<IJournal, JournalReadModel> readRepo,
        IReadModelStore<IJournal, JournalDefaultsReadModel> defaultsStore,
        IReadRepository<IJournal, JournalDefaultsReadModel> defaultsRead)
    {
        Console.WriteLine("[handle] entered");
        // Канон §6: store пишет command-path (JournalCommandRepository.SaveAsync — BusAdapter «сохранить И опубликовать»),
        // здесь — только проекция MV (подписчик шины).

        // проекция MV (UpsertAsync) из changed-VO — per-field merge (BE-077/@TL 21:37, @AR 22:05 §15):
        // отсутствие ключа ≠ пропуск; применяем только имеющиеся поля, null — только при пустом diff.
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0)
        {
            Console.WriteLine("[handle] no applicable fields (skip projection)");
        }
        else
        {
            var existing = await readRepo.GetByIdAsync(domainEvent.Id, default) ?? new JournalReadModel { Id = domainEvent.Id };
            // BE-150: Command.Version — новая версия агрегата; идемпотентность проекции по ней.
            // DomainEvent.Version — acted-on версия для оптимистичной блокировки, здесь не используется.
            var eventVersion = domainEvent.Command.Version;
            if (existing.Version >= eventVersion)
            {
                Console.WriteLine("[handle] stale/duplicate event (Command.Version) — skip projection");
            }
            else
            {
                JournalProjection.ApplyVos(existing, vos);
                existing.Version = eventVersion;
                await readStore.UpsertAsync(existing);
            }
        }

        // 3) pre-computed defaults (E1 §1.2) — read-modify-write per-client.
        await MergeDefaultsAsync(domainEvent, readRepo, defaultsStore, defaultsRead);
    }

    private async Task MergeDefaultsAsync(
        IDomainEvent<IJournal> domainEvent,
        IReadRepository<IJournal, JournalReadModel> readRepo,
        IReadModelStore<IJournal, JournalDefaultsReadModel> defaultsStore,
        IReadRepository<IJournal, JournalDefaultsReadModel> defaultsRead)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null) return;
        // BE-151: ClientId есть в diff не у каждого события — берём его из уже спроецированной записи.
        var clientId = vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv
            ? cv.Value
            : (await readRepo.GetByIdAsync(domainEvent.Id, default))?.ClientId;
        if (clientId is null) return;

        var clientGate = Gate(ClientGates, clientId.Value);
        await clientGate.WaitAsync();
        try
        {
            var current = await defaultsRead.GetByIdAsync(clientId.Value, default);
            var place = vos.TryGetValue("Place", out var p) && p is PlaceValue sv ? sv.Value : string.Empty;
            var positions = vos.TryGetValue("Positions", out var pp) && pp is PositionsValue pl ? pl.Value : Array.Empty<string>();
            var accessories = vos.TryGetValue("Accessories", out var ac) && ac is AccessoriesValue av ? av : null;
            var fantasies = accessories?.Fantasies ?? Array.Empty<string>();
            var tags = accessories?.Tags ?? Array.Empty<string>();
            var contraceptives = vos.TryGetValue("Contraception", out var cp) && cp is ContraceptionValue cl ? cl.Contraceptives : Array.Empty<string>();

            var defaults = current ?? new JournalDefaultsReadModel { Id = clientId.Value, ClientId = clientId.Value };
            if (!string.IsNullOrWhiteSpace(place)) defaults.LastPlace = place;
            defaults.Places = (defaults.Places ?? Array.Empty<string>()).Concat(string.IsNullOrWhiteSpace(place) ? Array.Empty<string>() : new[] { place }).Distinct().ToList();
            defaults.Fantasies = (defaults.Fantasies ?? Array.Empty<string>()).Concat(fantasies).Distinct().ToList();
            defaults.Positions = (defaults.Positions ?? Array.Empty<string>()).Concat(positions).Distinct().ToList();
            defaults.Tags = (defaults.Tags ?? Array.Empty<string>()).Concat(tags).Distinct().ToList();
            defaults.Contraceptives = (defaults.Contraceptives ?? Array.Empty<string>()).Concat(contraceptives).Distinct().ToList();

            await defaultsStore.UpsertAsync(defaults);
        }
        finally
        {
            clientGate.Release();
        }
    }

    // DF InMemoryEventBus.Publish кастит хендлер к IObserver<IDomainEvent<T>> (Rx) — адаптер.
    // Канон §4: потеря события — отказ, не деградация; fire-and-forget с ВИДИМЫМ падением (счётчик + лог),
    // а не молчаливый unobserved.
    private static readonly Counter<long> EventFailures = new Meter("Journal.Events").CreateCounter<long>("event.failures", description: "unhandled event failures");

    public void OnNext(IDomainEvent<IJournal> e) => _ = DependencyMetrics.TrackDelivery(e, nameof(JournalEventHandler), () => HandleAsync(e)).ContinueWith(t =>
    {
        if (t.IsFaulted)
        {
            EventFailures.Add(1);
            Console.Error.WriteLine($"[event] {e.Id} failed: {t.Exception?.GetBaseException().Message}");
        }
    }, TaskScheduler.Default);
    public void OnError(Exception error) { }
    public void OnCompleted() { }
}
