namespace Privacy.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

/// <summary>
/// Неизменяемый VO-вход команды с текущим PIN. Не входит в AnemicModel/Invariants/GetValueObjects,
/// событие или persistence; ToString намеренно скрывает значение.
/// </summary>
public sealed class CurrentPinCandidate : IValueObject
{
    private CurrentPinCandidate(string value) => Value = value;

    public string Value { get; }

    public static CurrentPinCandidate Create(string? raw) => new(raw ?? string.Empty);

    public override string ToString() => "CurrentPinCandidate(<hidden>)";
}
