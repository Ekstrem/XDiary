namespace Journal.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Journal.Domain;
using Journal.Domain.Abstraction;
using Journal.Domain.Specifications;
using XDiary.Contracts;

/// <summary>
/// Агрегат Record: бизнес-методы по экранам визарда (классический CEQRS, без metadata-driven).
/// BE-161: все операции строятся через типизированный <see cref="AggregateOperation{TBoundedContext}"/>;
/// command validators проверяют возможность команды, state assertions — корректность нового состояния.
/// </summary>
internal sealed class Aggregate : IRecordAggregate
{
    public IJournalAnemicModel Model { get; }

    private Aggregate(IJournalAnemicModel model) => Model = model;

    public static Aggregate CreateInstance(IJournalAnemicModel model) => new(model);

    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    public IRecordRoot Root => Model.Root;
    public Guid? ClientId => Model.ClientId;
    public int DurationMin => Model.DurationMin;
    public string Place => Model.Place;
    public IReadOnlyList<string> Positions => Model.Positions;
    public IReadOnlyList<string> Costumes => Model.Costumes;
    public IReadOnlyList<string> Toys => Model.Toys;
    public IReadOnlyList<string> Fantasies => Model.Fantasies;
    public IReadOnlyList<string> Tags => Model.Tags;
    public IReadOnlyList<string> Contraceptives => Model.Contraceptives;
    public int ContraceptiveCount => Model.ContraceptiveCount;
    public IReadOnlyList<IOrgasms> Orgasms => Model.Orgasms;
    public bool Garmin => Model.Garmin;
    public string GarminId => Model.GarminId;
    public string CreatedAt => Model.CreatedAt;
    public string UpdatedAt => Model.UpdatedAt;
    public RecordState State => Model.State;
    public bool Deleted => Model.Deleted;

    /// <summary>Метаданные команды — часть кандидата; builder их не вычисляет и не исправляет.</summary>
    private static IJournalAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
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
        ClientId = Model.ClientId,
        Root = Model.Root,
        DurationMin = Model.DurationMin,
        Place = Model.Place,
        Positions = Model.Positions,
        Costumes = Model.Costumes,
        Toys = Model.Toys,
        Fantasies = Model.Fantasies,
        Tags = Model.Tags,
        Contraceptives = Model.Contraceptives,
        ContraceptiveCount = Model.ContraceptiveCount,
        Orgasms = Model.Orgasms,
        Garmin = Model.Garmin,
        GarminId = Model.GarminId,
        CreatedAt = Model.CreatedAt,
        UpdatedAt = Model.UpdatedAt,
        State = Model.State,
        Deleted = Model.Deleted
    };

    public AggregateResult<IJournal, IJournalAnemicModel> StartManualEntry(Guid clientId, CommandToAggregate command)
    {
        var now = DateTimeOffset.UtcNow.ToString("o");
        var anemic = new AnemicModel
        {
            Id = Model.Id, // id агрегата стабилен: проекция/чтение ищут по нему, а не по id события
            Root = RecordRoot.CreateInstance(Array.Empty<string>(), default),
            ClientId = clientId,
            Garmin = false,
            State = RecordState.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> StartFromGarmin(string startedAt, int durationMin, string garminId, Guid clientId, CommandToAggregate command)
    {
        // Чистый парсер только нормализует кандидата; решение об отказе принимает stateless-спецификация.
        new WhenIsoParser().TryParse(startedAt, out var normalizedWhen);
        var now = DateTimeOffset.UtcNow.ToString("o");
        var anemic = new AnemicModel
        {
            Id = Model.Id,
            Root = RecordRoot.CreateInstance(Array.Empty<string>(), normalizedWhen),
            ClientId = clientId,
            DurationMin = durationMin,
            Garmin = true,
            GarminId = garminId,
            State = RecordState.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<WhenIsoValidAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> SpecifyWhen(string startedAt, CommandToAggregate command)
    {
        new WhenIsoParser().TryParse(startedAt, out var normalized);
        var anemic = Clone() with { Root = RecordRoot.CreateInstance(Model.Root.Partners, normalized) };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .ValidateState<WhenIsoValidAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> AddPartner(string partnerId, CommandToAggregate command)
    {
        var partners = new List<string>(Model.Root.Partners);
        if (!partners.Contains(partnerId))
            partners.Add(partnerId);

        var anemic = Clone() with { Root = RecordRoot.CreateInstance(partners, Model.Root.StartedAt) };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> RemovePartner(string partnerId, CommandToAggregate command)
    {
        var partners = Model.Root.Partners.Where(p => p != partnerId).ToList();
        var anemic = Clone() with { Root = RecordRoot.CreateInstance(partners, Model.Root.StartedAt) };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> SpecifyPlace(string place, CommandToAggregate command)
    {
        var anemic = Clone() with { Place = place };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> AddPositions(IEnumerable<string> positions, CommandToAggregate command)
    {
        var anemic = Clone() with { Positions = positions.ToList() };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> AddAccessories(
        IEnumerable<string> costumes, IEnumerable<string> toys, IEnumerable<string> fantasies, IEnumerable<string> tags, CommandToAggregate command)
    {
        var anemic = Clone() with { Costumes = costumes.ToList(), Toys = toys.ToList(), Fantasies = fantasies.ToList(), Tags = tags.ToList() };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> RecordContraception(IEnumerable<string> contraceptives, int count, CommandToAggregate command)
    {
        var anemic = Clone() with { Contraceptives = contraceptives.ToList(), ContraceptiveCount = count };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> SpecifyDuration(int durationMin, CommandToAggregate command)
    {
        var anemic = Clone() with { DurationMin = durationMin };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .ValidateState<DurationPositiveValidator>()
            .ToAggregateResult();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> RecordOrgasms(IEnumerable<IOrgasms> orgasms, CommandToAggregate command)
    {
        var list = orgasms.ToList();
        var anemic = Clone() with { Orgasms = list };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .ValidateState<RatingRangeValidator>()
            .ToAggregateResult();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> Complete(CommandToAggregate command)
    {
        var anemic = Clone() with { State = RecordState.Recorded, UpdatedAt = DateTimeOffset.UtcNow.ToString("o") };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordIsDraftValidator>()
            .ValidateState<WhenRequiredValidator>()
            .ToAggregateResult();
    }

    public AggregateResult<IJournal, IJournalAnemicModel> Delete(CommandToAggregate command)
    {
        var anemic = Clone() with { State = RecordState.Deleted, Deleted = true };
        return AggregateOperation<IJournal>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<RecordNotDeletedValidator>()
            .ValidateCommand<RecordDeletableValidator>()
            .WithoutStateAssertions();
    }
}
