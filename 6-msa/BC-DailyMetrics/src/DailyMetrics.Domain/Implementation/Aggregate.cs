namespace DailyMetrics.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DailyMetrics.Domain;
using DailyMetrics.Domain.Abstraction;
using DailyMetrics.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : IDailyMetricsAggregate
{
    public IDailyMetricsAnemicModel Model { get; }
    private Aggregate(IDailyMetricsAnemicModel model) => Model = model;
    public static Aggregate CreateInstance(IDailyMetricsAnemicModel model) => new(model);

    // IAggregate<TBC> / IAnemicModel<TBC>:
    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    // IDailyMetricsAnemicModel:
    public IDailyMetricsRoot Root => Model.Root;
    public int Stress => Model.Stress;
    public int RestingHr => Model.RestingHr;
    public int Hrv => Model.Hrv;
    public ISleep Sleep => Model.Sleep;
    public Guid? ClientId => Model.ClientId;

    /// <summary>Метаданные команды — часть кандидата; builder их не вычисляет и не исправляет.</summary>
    private static IDailyMetricsAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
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
        Stress = Model.Stress,
        RestingHr = Model.RestingHr,
        Hrv = Model.Hrv,
        Sleep = Model.Sleep,
        ClientId = Model.ClientId
    };

    public AggregateResult<IDailyMetrics, IDailyMetricsAnemicModel> RecordStress(string date, int stress, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = DailyMetricsRoot.CreateInstance(date), Stress = stress, ClientId = clientId };
        return AggregateOperation<IDailyMetrics>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<DateFormatAssertion>()
            .ValidateState<StressNonNegativeAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IDailyMetrics, IDailyMetricsAnemicModel> RecordRestingHr(string date, int restingHr, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = DailyMetricsRoot.CreateInstance(date), RestingHr = restingHr, ClientId = clientId };
        return AggregateOperation<IDailyMetrics>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<DateFormatAssertion>()
            .ValidateState<RestingHrNonNegativeAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IDailyMetrics, IDailyMetricsAnemicModel> RecordHrv(string date, int hrv, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = DailyMetricsRoot.CreateInstance(date), Hrv = hrv, ClientId = clientId };
        return AggregateOperation<IDailyMetrics>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<DateFormatAssertion>()
            .ValidateState<HrvNonNegativeAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IDailyMetrics, IDailyMetricsAnemicModel> RecordSleep(string date, ISleep sleep, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = DailyMetricsRoot.CreateInstance(date), Sleep = sleep, ClientId = clientId };
        return AggregateOperation<IDailyMetrics>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<DateFormatAssertion>()
            .ToAggregateResult();
    }
}
