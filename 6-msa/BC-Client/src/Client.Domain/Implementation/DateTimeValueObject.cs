namespace Client.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

internal sealed record DateTimeValueObject(DateTime? Value) : IValueObject;
