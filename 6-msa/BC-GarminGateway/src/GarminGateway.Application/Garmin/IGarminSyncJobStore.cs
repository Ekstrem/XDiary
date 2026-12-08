namespace GarminGateway.Application.Garmin;

using GarminGateway.InternalContracts;

/// <summary>Чтение заданий раннером и атомарное обновление их transient-прогресса.</summary>
public interface IGarminSyncJobStore
{
    Task<GarminSyncJobReadModel?> GetAsync(Guid jobId, CancellationToken ct = default);
    Task<IReadOnlyList<GarminSyncJobReadModel>> GetRunningAsync(CancellationToken ct = default);
    Task UpdateProgressAsync(Guid jobId, int loadedDays, CancellationToken ct = default);
}
