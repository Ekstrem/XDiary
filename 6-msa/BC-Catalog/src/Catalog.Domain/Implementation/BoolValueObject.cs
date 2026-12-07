namespace Catalog.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

internal sealed record BoolValueObject(bool Value) : IValueObject;
