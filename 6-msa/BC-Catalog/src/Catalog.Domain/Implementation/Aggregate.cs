namespace Catalog.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
using Catalog.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : ICatalogAggregate
{
    public ICatalogAnemicModel Model { get; }

    private Aggregate(ICatalogAnemicModel model) => Model = model;

    public static Aggregate CreateInstance(ICatalogAnemicModel model) => new(model);

    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    public ICatalogItemRoot Root => Model.Root;
    public string Photo => Model.Photo;
    public string Notes => Model.Notes;
    public string Brand => Model.Brand;
    public bool Archived => Model.Archived;
    public DateTime? DeletedAt => Model.DeletedAt;
    public string FantasyPartner => Model.FantasyPartner;
    public Guid? ClientId => Model.ClientId;

    /// <summary>Метаданные и версия кандидата приходят только из команды.</summary>
    private static ICatalogAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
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
        Notes = Model.Notes,
        Brand = Model.Brand,
        Archived = Model.Archived,
        DeletedAt = Model.DeletedAt,
        FantasyPartner = Model.FantasyPartner,
        ClientId = Model.ClientId
    };

    public AggregateResult<ICatalog, ICatalogAnemicModel> AddItem(string kind, string name, Guid clientId, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = new AnemicModel
        {
            Id = Model.Id,
            Root = CatalogItemRoot.CreateInstance(kind, name),
            ClientId = clientId
        };
        return AggregateOperation<ICatalog>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<KindEnumSpecification>()
            .ValidateState<NameRequiredSpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<ICatalog, ICatalogAnemicModel> Rename(string name, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Root = CatalogItemRoot.CreateInstance(Model.Root.Kind, name) };
        return AggregateOperation<ICatalog>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<NameRequiredSpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<ICatalog, ICatalogAnemicModel> UpdateDetails(string photo, string notes, string brand, string fantasyPartner, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Photo = photo, Notes = notes, Brand = brand, FantasyPartner = fantasyPartner };
        return AggregateOperation<ICatalog>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<BrandToyOnlySpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<ICatalog, ICatalogAnemicModel> Archive(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Archived = true };
        return AggregateOperation<ICatalog>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<ArchiveToyOnlySpecification>()
            .WithoutStateAssertions();
    }

    public AggregateResult<ICatalog, ICatalogAnemicModel> Restore(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { Archived = false };
        return AggregateOperation<ICatalog>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RestoreToyOnlySpecification>()
            .WithoutStateAssertions();
    }

    public AggregateResult<ICatalog, ICatalogAnemicModel> Remove(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Model.DeletedAt is not null
            ? Clone()
            : Clone() with { DeletedAt = DateTime.UtcNow };
        return AggregateOperation<ICatalog>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }
}
