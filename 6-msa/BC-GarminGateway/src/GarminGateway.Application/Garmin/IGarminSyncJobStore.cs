namespace GarminGateway.Application.Garmin;

using GarminGateway.InternalContracts;

/// <summary>Чтение заданий раннером и атомарное обновление их transient-прогресса.</summary>
public interface IGarminSyncJobStore
{
    Task<GarminSyncJobReadModel?> GetAsync(Guid jobId, CancellationToken ct = default);
    Task<IReadOnlyList<GarminSyncJobReadModel>> GetRunningAsync(CancellationToken ct = default);
    Task UpdateProgressAsync(Guid jobId, int loadedDays, CancellationToken ct = default);
    /// <summary>
    /// Межпроцессная блокировка клиента в PostgreSQL. null — другой Sync/runner уже держит клиента.
    /// Закрытие handle освобождает lock; смерть процесса закрывает session и тоже освобождает его.
    /// </summary>
    Task<IAsyncDisposable?> TryAcquireClientLockAsync(Guid clientId, CancellationToken ct = default);
}
