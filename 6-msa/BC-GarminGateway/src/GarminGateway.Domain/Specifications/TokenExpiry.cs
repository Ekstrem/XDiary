namespace GarminGateway.Domain.Specifications;

using System.Globalization;

/// <summary>Чистые правила формата и истечения TokenExpiry, общие для command/state-спецификаций.</summary>
internal static class TokenExpiry
{
    public static bool IsValid(string? value)
        => string.IsNullOrWhiteSpace(value)
           || DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _);

    public static bool IsExpired(string? value)
        => !string.IsNullOrWhiteSpace(value)
           && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expiry)
           && expiry <= DateTimeOffset.UtcNow;
}
