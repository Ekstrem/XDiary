namespace GarminGateway.Storage;

using GarminGateway.Application.Garmin;
using GarminGateway.InternalContracts;
using Microsoft.EntityFrameworkCore;

/// <summary>Read-side задания; прогресс обновляется атомарно и не перезаписывает durable поля.</summary>
public sealed class GarminSyncJobStore(ReadDbContext db) : IGarminSyncJobStore
{
    public Task<GarminSyncJobReadModel?> GetAsync(Guid jobId, CancellationToken ct = default)
        => db.SyncJobs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == jobId, ct);

    public async Task<IReadOnlyList<GarminSyncJobReadModel>> GetRunningAsync(CancellationToken ct = default)
        => await db.SyncJobs.AsNoTracking().Where(x => x.Status == "running").OrderBy(x => x.StartedAt).ToListAsync(ct);

    public Task UpdateProgressAsync(Guid jobId, int loadedDays, CancellationToken ct = default)
        => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE garmin_sync_job SET \"LoadedDays\" = {loadedDays} WHERE \"Id\" = {jobId}", ct);
}
