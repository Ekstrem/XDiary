using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace GarminGateway.InternalContracts;

/// <summary>BE-178: read-модель задания; durable поля проецируются из ES, прогресс обновляет runner.</summary>
public sealed class GarminSyncJobReadModel : IReadModel<GarminGateway.Domain.IGarminGateway>
{
    public Guid Id { get; set; }
    public Guid AggregateId { get; set; }
    public Guid ClientId { get; set; }
    public long Version { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public int LoadedDays { get; set; }
    public int TotalDays { get; set; }
    public string StartedAt { get; set; } = string.Empty;
    public string FinishedAt { get; set; } = string.Empty;
    public string Error { get; set; } = string.Empty;
}
