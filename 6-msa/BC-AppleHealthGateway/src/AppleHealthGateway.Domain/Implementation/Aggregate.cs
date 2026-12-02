namespace AppleHealthGateway.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using AppleHealthGateway.Domain;
using AppleHealthGateway.Domain.Abstraction;
using AppleHealthGateway.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : IAppleHealthGatewayAggregate
{
    public IAppleHealthGatewayAnemicModel Model { get; }
    private Aggregate(IAppleHealthGatewayAnemicModel model) => Model = model;
    public static Aggregate CreateInstance(IAppleHealthGatewayAnemicModel model) => new(model);

    // IAggregate<TBC> / IAnemicModel<TBC>:
    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    // IAppleHealthGatewayAnemicModel:
    public IAppleImportRoot Root => Model.Root;
    public IImportConfig ImportConfig => Model.ImportConfig;
    public string LastImport => Model.LastImport;
    public IReadOnlyList<string> ProcessedFiles => Model.ProcessedFiles;

    /// <summary>Метаданные команды — часть кандидата; builder их не вычисляет и не исправляет.</summary>
    private static IAppleHealthGatewayAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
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
        ImportConfig = Model.ImportConfig,
        LastImport = Model.LastImport,
        ProcessedFiles = Model.ProcessedFiles
    };

    public AggregateResult<IAppleHealthGateway, IAppleHealthGatewayAnemicModel> Configure(Guid clientId, IEnumerable<string> metrics, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with
        {
            Root = AppleImportRoot.CreateInstance(clientId, "apple"),
            ImportConfig = Implementation.ImportConfig.CreateInstance(metrics)
        };
        return AggregateOperation<IAppleHealthGateway>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<SingleSourcePerClientValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IAppleHealthGateway, IAppleHealthGatewayAnemicModel> ImportFile(string fileName, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone();
        if (!Model.ProcessedFiles.Contains(fileName))
        {
            var files = new List<string>(Model.ProcessedFiles) { fileName };
            anemic = Clone() with { ProcessedFiles = files, LastImport = DateTimeOffset.UtcNow.ToString("o") };
        }

        return AggregateOperation<IAppleHealthGateway>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }
}
