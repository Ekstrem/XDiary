namespace GarminGateway.Application.Garmin;

/// <summary>Прямая идемпотентная запись внешних занятий в read-store, без событий ES.</summary>
public interface IGarminActivityStore
{
    /// <returns>Число действительно вставленных строк; повторы возвращают 0.</returns>
    Task<int> AppendAsync(Guid jobId, Guid clientId, IReadOnlyCollection<GarminActivityDto> activities, CancellationToken ct = default);
}
