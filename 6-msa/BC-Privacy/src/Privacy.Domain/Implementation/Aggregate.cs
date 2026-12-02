namespace Privacy.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Privacy.Domain;
using Privacy.Domain.Abstraction;
using Privacy.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : IPinCredentialAggregate
{
    public IPinCredentialAnemicModel Model { get; }
    private Aggregate(IPinCredentialAnemicModel model) => Model = model;
    public static Aggregate CreateInstance(IPinCredentialAnemicModel model) => new(model);

    // IAggregate<TBC> / IAnemicModel<TBC>:
    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    // IPrivacyAnemicModel:
    public IPinCredentialRoot Root => Model.Root;
    public bool Locked => Model.Locked;

    private static IPinCredentialAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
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
        Locked = Model.Locked
    };

    public AggregateResult<IPrivacy, IPinCredentialAnemicModel> SetPin(Guid clientId, string salt, string hash, int iterations, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(Clone() with
        {
            Root = PinCredentialRoot.CreateInstance(clientId, salt, hash, iterations),
            Locked = false
        }, command);
        return AggregateOperation<IPrivacy>.Commit(Model, candidate)
            .ValidateCommand<SinglePinPerClientSpecification>()
            .ValidateState<HashRequiredAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IPrivacy, IPinCredentialAnemicModel> ChangePin(string salt, string hash, int iterations, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(Clone() with
        {
            Root = PinCredentialRoot.CreateInstance(Model.Root.ClientId, salt, hash, iterations),
            Locked = false
        }, command);
        return AggregateOperation<IPrivacy>.Commit(Model, candidate)
            .WithoutCommandValidation()
            .ValidateState<HashRequiredAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IPrivacy, IPinCredentialAnemicModel> Remove(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(Clone() with
        {
            Root = PinCredentialRoot.CreateInstance(Model.Root.ClientId, "", "", 0),
            Locked = false
        }, command);
        return AggregateOperation<IPrivacy>.Commit(Model, candidate)
            .WithoutValidation();
    }

    public AggregateResult<IPrivacy, IPinCredentialAnemicModel> RejectCurrentPin(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(Clone(), command);
        return AggregateOperation<IPrivacy>.Commit(Model, candidate)
            .ValidateCommand<CurrentPinMismatchValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IPrivacy, IPinCredentialAnemicModel> Lock(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(Clone() with { Locked = true }, command);
        return AggregateOperation<IPrivacy>.Commit(Model, candidate)
            .WithoutValidation();
    }

    public AggregateResult<IPrivacy, IPinCredentialAnemicModel> Unlock(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var candidate = ForCommand(Clone() with { Locked = false }, command);
        return AggregateOperation<IPrivacy>.Commit(Model, candidate)
            .WithoutValidation();
    }
}
