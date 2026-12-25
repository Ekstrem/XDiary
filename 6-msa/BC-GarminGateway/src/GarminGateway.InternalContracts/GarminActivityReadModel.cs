using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace GarminGateway.InternalContracts;

/// <summary>
/// BE-178: внешние reference data занятия-кандидата. Не восстанавливается из Event Store;
/// идемпотентность — уникальная пара (ClientId, ActivityId). imported вычисляется на шаге 4.
/// </summary>
public sealed class GarminActivityReadModel : IReadModel<GarminGateway.Domain.IGarminGateway>
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid ClientId { get; set; }
    public string ActivityId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string StartTimeLocal { get; set; } = string.Empty;
    public int DurationSeconds { get; set; }
    public bool IsFavorite { get; set; }
}
