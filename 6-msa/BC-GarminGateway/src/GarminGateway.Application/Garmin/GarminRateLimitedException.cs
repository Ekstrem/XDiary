namespace GarminGateway.Application.Garmin;

/// <summary>Garmin ограничил запросы (429). <see cref="RetryAfter"/> — сколько ждать из заголовка Retry-After.</summary>
public sealed class GarminRateLimitedException(TimeSpan retryAfter) : Exception("Garmin rate limited the request")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}
