namespace GarminGateway.Application.Queries;

/// <summary>BE-178: ответ списка занятий-кандидатов.</summary>
public sealed record Activities
{
    public required IReadOnlyList<ActivityItem> Items { get; init; }
    public int Total { get; init; }
}
