namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>
/// BE-178 (AR-168, решение @DR 313411db): защита токена Garmin — не более одного запуска Sync в
/// <see cref="MinInterval"/> на клиента. Правило выбора — доменное, поэтому живёт в агрегате и читает
/// его состояние, а не проекцию. Проверяется ДО token/connected — порядок 429 → 400 → Garmin.
/// </summary>
internal sealed class SyncThrottleValidator : IBusinessOperationValidator<IGarminGateway, IGarminGatewayAnemicModel>
{
    /// <summary>Минимальный интервал между запусками Sync в секундах (контракт 07-activities-contract §5).</summary>
    public const int MinIntervalSeconds = 300;

    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => RemainingSeconds(obj.Aggregate.LastSyncStartedAt) <= 0;

    /// <summary>Сколько секунд осталось до разрешённого запуска; 0 — можно запускать.</summary>
    public static int RemainingSeconds(string? lastSyncStartedAt)
    {
        if (string.IsNullOrWhiteSpace(lastSyncStartedAt)) return 0;
        if (!DateTimeOffset.TryParse(lastSyncStartedAt, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var started)) return 0;
        var remaining = TimeSpan.FromSeconds(MinIntervalSeconds) - (DateTimeOffset.UtcNow - started);
        // Округление вверх: клиенту не разрешается повтор раньше границы интервала.
        return remaining <= TimeSpan.Zero ? 0 : (int)Math.Ceiling(remaining.TotalSeconds);
    }

    public string Reason => "rate_limited";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
