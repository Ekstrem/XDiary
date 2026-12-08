namespace GarminGateway.Application.Queries;

using System.Globalization;
using GarminGateway.InternalContracts;

/// <summary>Занятие-кандидат; start/end — локальное время без зоны, до минут.</summary>
public sealed record ActivityItem
{
    public required string ActivityId { get; init; }
    public required string Start { get; init; }
    public required string End { get; init; }
    public required string Name { get; init; }
    public string Type { get; init; } = string.Empty;
    public double? HrAvg { get; init; }
    public bool Imported { get; init; }

    public static ActivityItem? FromReadModel(GarminActivityReadModel model, bool imported)
    {
        if (!DateTime.TryParse(model.StartTimeLocal, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var start))
            return null;
        return new ActivityItem
        {
            ActivityId = model.ActivityId,
            Start = Local(start),
            End = Local(start.AddSeconds(model.DurationSeconds)),
            Name = model.Name,
            Type = model.Type,
            HrAvg = null,
            Imported = imported,
        };
    }

    private static string Local(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
}
