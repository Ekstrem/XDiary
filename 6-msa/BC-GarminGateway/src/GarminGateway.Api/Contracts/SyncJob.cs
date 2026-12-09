namespace GarminGateway.Api.Contracts;

using GarminGateway.Domain.Abstraction;
using GarminGateway.InternalContracts;

/// <summary>BE-178: публичный SyncJob; внутренние AggregateId/ClientId/Version не раскрываются.</summary>
public sealed record SyncJob
{
    public Guid JobId { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Mode { get; init; } = string.Empty;
    public string From { get; init; } = string.Empty;
    public string To { get; init; } = string.Empty;
    public int LoadedDays { get; init; }
    public int TotalDays { get; init; }
    public string? Error { get; init; }

    public static SyncJob FromValueObject(ISyncJob job) => new()
    {
        JobId = job.JobId,
        Status = job.Status,
        Mode = job.Mode,
        From = job.From,
        To = job.To,
        LoadedDays = job.LoadedDays,
        TotalDays = job.TotalDays,
        Error = NullIfEmpty(job.Error),
    };

    public static SyncJob FromReadModel(GarminSyncJobReadModel job) => new()
    {
        JobId = job.Id,
        Status = job.Status,
        Mode = job.Mode,
        From = job.From,
        To = job.To,
        LoadedDays = job.LoadedDays,
        TotalDays = job.TotalDays,
        Error = NullIfEmpty(job.Error),
    };

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
