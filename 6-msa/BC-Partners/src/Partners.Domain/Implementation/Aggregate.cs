namespace Partners.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Partners.Domain;
using Partners.Domain.Abstraction;
using Partners.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : IPartnerAggregate
{
    public IPartnerAnemicModel Model { get; }

    private Aggregate(IPartnerAnemicModel model) => Model = model;

    public static Aggregate CreateInstance(IPartnerAnemicModel model) => new(model);

    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    public IPartnerRoot Root => Model.Root;
    public string Photo => Model.Photo;
    public string Gender => Model.Gender;
    public string Notes => Model.Notes;
    public Guid? ClientId => Model.ClientId;
    public DateTime? DeletedAt => Model.DeletedAt;

    /// <summary>Метаданные и версия кандидата приходят только из команды.</summary>
    private static IPartnerAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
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
        Photo = Model.Photo,
        Gender = Model.Gender,
        Notes = Model.Notes,
        ClientId = Model.ClientId,
        DeletedAt = Model.DeletedAt
    };

    public AggregateResult<IPartners, IPartnerAnemicModel> Register(string name, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = new AnemicModel
        {
            Id = Model.Id,
            Root = PartnerRoot.CreateInstance(name),
            ClientId = clientId
        };
        return AggregateOperation<IPartners>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<NameRequiredSpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<IPartners, IPartnerAnemicModel> Rename(string name, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = PartnerRoot.CreateInstance(name) };
        return AggregateOperation<IPartners>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<NameRequiredSpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<IPartners, IPartnerAnemicModel> UpdateProfile(string photo, string gender, string notes, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var specification = new GenderEnumSpecification();
        var anemic = Clone() with { Photo = photo, Gender = specification.Normalize(gender), Notes = notes };
        return AggregateOperation<IPartners>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<GenderEnumSpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<IPartners, IPartnerAnemicModel> LinkClient(Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { ClientId = clientId };
        return AggregateOperation<IPartners>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }

    public AggregateResult<IPartners, IPartnerAnemicModel> UnlinkClient(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { ClientId = null };
        return AggregateOperation<IPartners>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }

    public AggregateResult<IPartners, IPartnerAnemicModel> Remove(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Model.DeletedAt is not null
            ? Clone()
            : Clone() with { DeletedAt = DateTime.UtcNow };
        return AggregateOperation<IPartners>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }
}
