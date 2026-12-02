namespace Client.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

internal sealed record NullableStringValueObject(string? Value) : IValueObject;
