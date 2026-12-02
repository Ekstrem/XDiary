namespace SomaticSeries.Api.Events;

using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.Serialization;
using SomaticSeries.Domain;
using XDiary.Contracts;

/// <summary>Восстанавливает одно сохранённое событие через штатную per-event projection.</summary>
public sealed class SomaticSeriesEventProjector : IEventProjector
{
    private readonly SomaticSeriesEventHandler _handler;

    public SomaticSeriesEventProjector(SomaticSeriesEventHandler handler) => _handler = handler;

    public async Task ProjectAsync(DomainEventEntry entry, CancellationToken ct = default)
    {
        var vos = ValueObjectSerializerFactory.CreateDefault().DeserializeWithLegacy(entry.ChangedValueObjectsJson);
        if (vos is null || vos.Count == 0) return;

        var command = CommandToAggregate.Commit(entry.CorrelationToken, entry.CommandName, entry.SubjectName, entry.Version);
        var domainEvent = new DomainEvent<ISomaticSeries>(
            entry.Id,
            entry.Version - 1,
            command,
            vos.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            BoundedContext<ISomaticSeries>.GetInfo(),
            DomainOperationResultEnum.Success,
            string.Empty);
        await _handler.HandleAsync(domainEvent);
    }
}
