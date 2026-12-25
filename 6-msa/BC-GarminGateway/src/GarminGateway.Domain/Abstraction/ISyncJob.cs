namespace GarminGateway.Domain.Abstraction;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

/// <summary>BE-178 шаг 3: durable-состояние текущего/последнего задания синхронизации.</summary>
public interface ISyncJob : IValueObject
{
    Guid JobId { get; }
    Guid ClientId { get; }
    string Status { get; }
    string Mode { get; }
    string From { get; }
    string To { get; }
    int LoadedDays { get; }
    int TotalDays { get; }
    string StartedAt { get; }
    string FinishedAt { get; }
    string Error { get; }
}
