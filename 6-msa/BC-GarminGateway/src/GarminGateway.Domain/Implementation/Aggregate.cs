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
        LastSync = Model.LastSync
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
        var anemic = Clone() with { SyncConfig = config, LastSync = DateTimeOffset.UtcNow.ToString("o") };
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<GarminConnectedValidator>()
            .ValidateCommand<GarminTokenNotExpiredValidator>()
            .ValidateState<SyncConfigAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IGarminGateway, IGarminGatewayAnemicModel> FetchActivities(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { LastSync = DateTimeOffset.UtcNow.ToString("o") };
        return AggregateOperation<IGarminGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<GarminConnectedValidator>()
            .ValidateCommand<GarminTokenNotExpiredValidator>()
            .WithoutStateAssertions();
    }
}
