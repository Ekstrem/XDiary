namespace GarminGateway.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : IGarminGatewayAggregate
{
    public IGarminGatewayAnemicModel Model { get; }
    private Aggregate(IGarminGatewayAnemicModel model) => Model = model;
    public static Aggregate CreateInstance(IGarminGatewayAnemicModel model) => new(model);

    // IAggregate<TBC> / IAnemicModel<TBC>:
    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    // IGarminGatewayAnemicModel:
    public IGarminSyncRoot Root => Model.Root;
    public ICredentials Credentials => Model.Credentials;
    public ISyncConfig SyncConfig => Model.SyncConfig;
    public string LastSync => Model.LastSync;
    public string LastSyncStartedAt => Model.LastSyncStartedAt;
    public ISyncJob? CurrentJob => Model.CurrentJob;

    public int SyncRetryAfterSeconds => SyncThrottleValidator.RemainingSeconds(Model.LastSyncStartedAt);
    public int SyncMinIntervalSeconds => SyncThrottleValidator.MinIntervalSeconds;

    /// <summary>Метаданные команды — часть кандидата; builder их не вычисляет и не исправляет.</summary>
    private static IGarminGatewayAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
        => newModel with
        {
            Version = command.Version,
            CommandName = command.CommandName,
            SubjectName = command.SubjectName,
            CorrelationToken = command.CorrelationToken
        };

    private AnemicModel Clone() => new AnemicModel
    {
        Id = Model.Id,
        Version = Model.Version,
        CorrelationToken = Model.CorrelationToken,
        Root = Model.Root,
        Credentials = Model.Credentials,
        SyncConfig = Model.SyncConfig,
        LastSync = Model.LastSync,
        LastSyncStartedAt = Model.LastSyncStartedAt,
        CurrentJob = Model.CurrentJob
    };

    public AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> Connect(Guid clientId, ICredentials credentials, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = GarminSyncRoot.CreateInstance(clientId, "garmin"), Credentials = credentials };
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<SingleSourcePerClientValidator>()
            .ValidateState<CredentialsAssertion>()
            .ValidateState<TokenNotExpiredAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> Sync(ISyncConfig config, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        // BE-178 (AR-168): Sync фиксирует ЗАПУСК задания. LastSync — курсор инкремента, он двигается
        // только по завершении успешного задания (CompleteSyncJob), поэтому здесь НЕ пишется.
        var now = DateTimeOffset.UtcNow;
        var to = DateOnly.FromDateTime(now.UtcDateTime);
        var hasCursor = DateTimeOffset.TryParse(Model.LastSync, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var cursor);
        var from = hasCursor
            ? DateOnly.FromDateTime(cursor.UtcDateTime).AddDays(-1)
            : to.AddDays(-365);
        if (from > to) from = to.AddDays(-1);
        var mode = hasCursor ? "incremental" : "initial";
        // TotalDays — длительность окна в днях по контракту; даты Garmin включительны и дают перекрытие.
        var totalDays = hasCursor ? Math.Max(1, to.DayNumber - from.DayNumber) : 365;
        var job = SyncJob.CreateInstance(
            Guid.NewGuid(), Model.Root?.ClientId ?? Guid.Empty, "running", mode,
            from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"), 0, totalDays,
            now.ToString("o"), string.Empty, string.Empty);
        var anemic = Clone() with { SyncConfig = config, LastSyncStartedAt = now.ToString("o"), CurrentJob = job };
        // Порядок проверок по контракту 07 §5: троттлинг (429) — до token/connected (400), до обращения к Garmin.
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<SyncThrottleValidator>()
            .ValidateCommand<SyncJobNotRunningValidator>()
            .ValidateCommand<GarminConnectedValidator>()
            .ValidateCommand<GarminTokenNotExpiredValidator>()
            .ValidateState<SyncConfigAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> CompleteSyncJob(Guid jobId, int loadedDays, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfNegative(loadedDays);
        var current = Model.CurrentJob;
        var canComplete = current is { Status: "running" } && current.JobId == jobId;
        var now = DateTimeOffset.UtcNow.ToString("o");
        var anemic = Clone() with
        {
            // Единственное место, где успешное задание двигает курсор инкремента.
            LastSync = canComplete ? now : Model.LastSync,
            CurrentJob = SyncJob.CreateInstance(
                jobId, current?.ClientId ?? Guid.Empty, canComplete ? "done" : current?.Status ?? string.Empty,
                current?.Mode ?? string.Empty, current?.From ?? string.Empty, current?.To ?? string.Empty,
                loadedDays, current?.TotalDays ?? 0, current?.StartedAt ?? string.Empty,
                canComplete ? now : current?.FinishedAt ?? string.Empty, string.Empty)
        };
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<SyncJobRunningValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> FailSyncJob(Guid jobId, string error, CommandToAggregate? command = null, int loadedDays = 0)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        ArgumentOutOfRangeException.ThrowIfNegative(loadedDays);
        var current = Model.CurrentJob;
        var canFail = current is { Status: "running" } && current.JobId == jobId;
        var now = DateTimeOffset.UtcNow.ToString("o");
        var anemic = Clone() with
        {
            // LastSync намеренно сохраняется: следующий Sync обязан повторить то же окно.
            CurrentJob = SyncJob.CreateInstance(
                jobId, current?.ClientId ?? Guid.Empty, canFail ? "failed" : current?.Status ?? string.Empty,
                current?.Mode ?? string.Empty, current?.From ?? string.Empty, current?.To ?? string.Empty,
                loadedDays, current?.TotalDays ?? 0, current?.StartedAt ?? string.Empty,
                canFail ? now : current?.FinishedAt ?? string.Empty, canFail ? error : current?.Error ?? string.Empty)
        };
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<SyncJobRunningValidator>()
            .WithoutStateAssertions();
    }

    /// <summary>
    /// Deprecated (AR-168, контракт 07 §4.4) — снимается на шаге 4 BE-178 после перевода клиента (FE-058).
    /// BE-178: больше не двигает <see cref="LastSync"/> — курсор инкремента меняется только по завершении
    /// успешного SyncJob. Иначе этот второй путь записи обходил бы защиту курсора, введённую в Sync.
    /// К Garmin не обращается, поэтому троттлинг на него не распространяется.
    /// </summary>
    public AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> FetchActivities(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone();
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<GarminConnectedValidator>()
            .ValidateCommand<GarminTokenNotExpiredValidator>()
            .WithoutStateAssertions();
    }
}
