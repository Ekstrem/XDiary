namespace GarminGateway.Application.Garmin;

/// <summary>Персональный ключ не принят Garmin: истёк, отозван или неверен. Требует повторного Connect.</summary>
public sealed class GarminAuthException(string message) : Exception(message);
