namespace AppleHealthGateway.Api.Events;

using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.Serialization;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using AppleHealthGateway.Domain;
using Microsoft.Extensions.DependencyInjection;

/// <summary>Реальный rebuild-проектор: сохранённое событие → существующий projection handler.</summary>
public sealed class AppleHealthGatewayEventProjector : IEventProjector
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IValueObjectSerializer _serializer;

    public AppleHealthGatewayEventProjector(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
        _serializer = ValueObjectSerializerFactory.CreateDefault();
    }

    public async Task ProjectAsync(DomainEventEntry entry, CancellationToken ct = default)
    {
        var vos = _serializer.DeserializeWithLegacy(entry.ChangedValueObjectsJson);
        if (vos is null || vos.Count == 0) return;

        using var scope = _scopeFactory.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<AppleHealthGatewayEventHandler>();
        var command = CommandToAggregate.Commit(entry.CorrelationToken, entry.CommandName, entry.SubjectName, entry.Version);
        var domainEvent = new DomainEvent<IAppleHealthGateway>(
            entry.Id,
            entry.Version - 1,
            command,
            vos.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            BoundedContext<IAppleHealthGateway>.GetInfo(),
            DomainOperationResultEnum.Success,
            string.Empty);
        await handler.HandleAsync(domainEvent);
    }
}
