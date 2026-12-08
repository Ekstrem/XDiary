namespace GarminGateway.Domain.Abstraction;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
public interface IGarminGatewayAnemicModel : IAnemicModel<IGarminGateway>
{
    IGarminSyncRoot Root { get; }
    ICredentials Credentials { get; }
    ISyncConfig SyncConfig { get; }
    string LastSync { get; }
    /// <summary>
    /// BE-178 (AR-168, решение @DR 313411db): момент запуска последнего Sync — часть aggregate state,
    /// не отдельный VO. Ключ троттлинга: <c>now − LastSyncStartedAt ≥ 300 с</c>, иначе RateLimited.
    /// Пустая строка — Sync ещё не запускался.
    /// </summary>
    string LastSyncStartedAt { get; }
    /// <summary>BE-178 шаг 3: текущее/последнее задание; null — события до SyncJob.</summary>
    ISyncJob? CurrentJob { get; }
}