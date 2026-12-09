namespace GarminGateway.Application.Garmin;

/// <summary>Занятие-кандидат ровно в полях, которые отдаёт Personal API (tools/garmin_proxy.py:303-308).</summary>
public sealed record GarminActivityDto
{
    public required string ActivityId { get; init; }
    public required string Name { get; init; }
    public string Type { get; init; } = string.Empty;
    /// <summary>Локальное время начала строкой без зоны — как отдаёт Garmin (startTimeLocal). Зону определяет вызывающий.</summary>
    public required string StartTimeLocal { get; init; }
    public int DurationSeconds { get; init; }
    public bool IsFavorite { get; init; }
}
