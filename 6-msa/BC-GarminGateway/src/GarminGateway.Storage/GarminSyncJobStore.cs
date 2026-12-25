namespace GarminGateway.Storage;

using System.Buffers.Binary;
using System.Security.Cryptography;
using GarminGateway.Application.Garmin;
using GarminGateway.InternalContracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

    public async Task<IAsyncDisposable?> TryAcquireClientLockAsync(Guid clientId, CancellationToken ct = default)
    {
        // Session-level advisory lock на отдельном соединении: долгая загрузка не держит EF-транзакцию.
        var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        try
        {
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT pg_try_advisory_lock(@key)";
            command.Parameters.AddWithValue("key", Key(clientId));
            var acquired = (bool)(await command.ExecuteScalarAsync(ct))!;
            if (acquired) return new ClientLock(connection);
            await connection.DisposeAsync();
            return null;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static long Key(Guid clientId)
        => BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(clientId.ToByteArray()).AsSpan(0, 8));

    private sealed class ClientLock(NpgsqlConnection connection) : IAsyncDisposable
    {
        private NpgsqlConnection? _connection = connection;
        public async ValueTask DisposeAsync()
        {
            var current = Interlocked.Exchange(ref _connection, null);
            if (current is not null) await current.DisposeAsync();
        }
    }
}
