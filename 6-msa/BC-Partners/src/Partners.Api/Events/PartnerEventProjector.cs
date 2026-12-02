namespace Partners.Api.Events;

using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.Serialization;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Partners.Domain;
using Partners.Domain.Abstraction;
using Partners.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;

/// <summary>Применяет сохранённое событие через существующий projection handler в per-event scope.</summary>
public sealed class PartnerEventProjector : IEventProjector
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IValueObjectSerializer _serializer;

    public PartnerEventProjector(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
        _serializer = ValueObjectSerializerFactory.CreateDefault();
    }

    public async Task ProjectAsync(DomainEventEntry entry, CancellationToken ct = default)
    {
        var vos = _serializer.DeserializeWithLegacy(entry.ChangedValueObjectsJson);
        if (vos is null || vos.Count == 0) return;

        using var scope = _scopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        var handler = new PartnerEventHandler(
            sp.GetRequiredService<IEventStoreRepository<IPartners, IPartnerAnemicModel>>(),
            sp.GetRequiredService<IReadModelStore<IPartners, PartnersReadModel>>(),
            sp.GetRequiredService<IReadRepository<IPartners, PartnersReadModel>>(),
            sp.GetRequiredService<IPartnerEventPublisher>(),
            sp.GetRequiredService<IAnemicModelRepository<IPartners, IPartnerAnemicModel>>(),
            suppressOutbound: true); // rebuild не повторяет внешний HTTP Partner → Journal
        var command = CommandToAggregate.Commit(entry.CorrelationToken, entry.CommandName, entry.SubjectName, entry.Version);
        var domainEvent = new DomainEvent<IPartners>(
            entry.Id,
            entry.Version - 1,
            command,
            vos.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            BoundedContext<IPartners>.GetInfo(),
            DomainOperationResultEnum.Success,
            string.Empty);
        await handler.HandleAsync(domainEvent);
    }
}
