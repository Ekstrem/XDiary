namespace SomaticSeries.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using SomaticSeries.Domain;
using SomaticSeries.Domain.Abstraction;
using SomaticSeries.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : ISomaticSeriesAggregate
{
    public ISomaticSeriesAnemicModel Model { get; }
    private Aggregate(ISomaticSeriesAnemicModel model) => Model = model;
    public static Aggregate CreateInstance(ISomaticSeriesAnemicModel model) => new(model);

    // IAggregate<TBC> / IAnemicModel<TBC>:
    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    // ISomaticSeriesAnemicModel:
    public ISomaticPointRoot Root => Model.Root;
    public int Hr => Model.Hr;
    public int BodyBattery => Model.BodyBattery;
    public Guid? ClientId => Model.ClientId;

    private static ISomaticSeriesAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
        => newModel with
        {
            Version = command.Version,
            CommandName = command.CommandName,
            SubjectName = command.SubjectName,
            CorrelationToken = command.CorrelationToken
        };

    public AggregateResult<ISomaticSeries, ISomaticSeriesAnemicModel> RecordPoint(string t, int hr, int bodyBattery, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(new AnemicModel
        {
            Id = Model.Id,
            Version = Model.Version,
            CorrelationToken = Model.CorrelationToken,
            Root = SomaticPointRoot.CreateInstance(t),
            Hr = hr,
            BodyBattery = bodyBattery,
            ClientId = clientId
        }, command);
        return AggregateOperation<ISomaticSeries>.Commit(Model, candidate)
            .WithoutCommandValidation()
            .ValidateState<MinuteGranularitySpecification>()
            .ValidateState<NonNegativeSpecification>()
            .ToAggregateResult();
    }
}
