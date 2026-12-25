namespace GarminGateway.Domain.Implementation;

using GarminGateway.Domain.Abstraction;

/// <summary>
/// Значение задания Sync. Промежуточный прогресс живёт только в read-store; LoadedDays здесь —
/// итоговое значение на момент durable-решения done/failed, чтобы rebuild восстанавливал завершённые job.
/// </summary>
internal sealed record SyncJob(
    Guid JobId,
    Guid ClientId,
    string Status,
    string Mode,
    string From,
    string To,
    int LoadedDays,
    int TotalDays,
    string StartedAt,
    string FinishedAt,
    string Error) : ISyncJob
{
    public static ISyncJob CreateInstance(
        Guid jobId,
        Guid clientId,
        string status,
        string mode,
        string from,
        string to,
        int loadedDays,
        int totalDays,
        string startedAt,
        string finishedAt,
        string error)
        => new SyncJob(jobId, clientId, status, mode, from, to, loadedDays, totalDays, startedAt, finishedAt, error);
}
