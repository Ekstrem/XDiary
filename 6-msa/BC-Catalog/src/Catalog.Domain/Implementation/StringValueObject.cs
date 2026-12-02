namespace Catalog.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

internal sealed record StringValueObject(string Value) : IValueObject;
