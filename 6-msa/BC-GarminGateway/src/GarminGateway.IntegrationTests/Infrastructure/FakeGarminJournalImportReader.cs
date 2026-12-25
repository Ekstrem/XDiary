using GarminGateway.Application.Garmin;

namespace GarminGateway.IntegrationTests.Infrastructure;

/// <summary>Контролируемый imported-статус Journal для integration-хоста.</summary>
public sealed class FakeGarminJournalImportReader : IGarminJournalImportReader
{
    private readonly Dictionary<Guid, HashSet<string>> _imported = new();

    public Exception? Error { get; set; }

    public void SetImported(Guid clientId, params string[] garminIds)
        => _imported[clientId] = garminIds.ToHashSet(StringComparer.Ordinal);

    public Task<IReadOnlySet<string>> GetImportedGarminIdsAsync(Guid clientId, CancellationToken ct = default)
    {
        if (Error is not null) throw Error;
        return Task.FromResult<IReadOnlySet<string>>(_imported.TryGetValue(clientId, out var ids)
            ? ids
            : new HashSet<string>(StringComparer.Ordinal));
    }
}
