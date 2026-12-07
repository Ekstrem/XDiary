namespace GarminGateway.Api.Contracts;

/// <summary>Машиночитаемая ошибка без внутренних ответов Garmin, stack trace и секретов.</summary>
public sealed record GarminApiError(string Code, string Message);
