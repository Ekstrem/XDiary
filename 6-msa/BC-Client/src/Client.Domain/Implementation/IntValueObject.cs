namespace Client.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

internal sealed record IntValueObject(int Value) : IValueObject;
