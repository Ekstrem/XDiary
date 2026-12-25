namespace GarminGateway.Application.Garmin;

/// <summary>Query-time чтение GarminId, уже добавленных в Journal, через internal API.</summary>
public interface IGarminJournalImportReader
{
    Task<IReadOnlySet<string>> GetImportedGarminIdsAsync(Guid clientId, CancellationToken ct = default);
}
