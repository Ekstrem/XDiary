namespace GarminGateway.Domain.Abstraction;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using GarminGateway.Domain;

/// <summary>Агрегат GarminGateway: состояние (анемичная модель) + бизнес-операции.</summary>
public interface IGarminGatewayAggregate : IAggregate<IGarminGateway>, IGarminGatewayAnemicModel
{
    IGarminSyncRoot Root { get; }
    ICredentials Credentials { get; }
    ISyncConfig SyncConfig { get; }
    string LastSync { get; }
    string LastSyncStartedAt { get; }
    ISyncJob? CurrentJob { get; }
    /// <summary>BE-178: интервал троттлинга Sync в секундах (минимальный период между запусками).</summary>
    int SyncMinIntervalSeconds { get; }
    /// <summary>
    /// BE-178: сколько секунд осталось до разрешённого запуска Sync (0 — можно запускать). Домен считает
    /// это сам по своему состоянию; Application лишь транслирует значение в HTTP Retry-After, не зная
    /// правила троттлинга. Свойство, а не метод: это чтение состояния, не бизнес-операция.
    /// </summary>
    int SyncRetryAfterSeconds { get; }
    AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> Connect(Guid clientId, ICredentials credentials, CommandToAggregate? command = null);
    AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> Sync(ISyncConfig config, CommandToAggregate? command = null);
    AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> CompleteSyncJob(Guid jobId, int loadedDays, CommandToAggregate? command = null);
    AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> FailSyncJob(Guid jobId, string error, CommandToAggregate? command = null, int loadedDays = 0);
    AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> FetchActivities(CommandToAggregate? command = null);
}
