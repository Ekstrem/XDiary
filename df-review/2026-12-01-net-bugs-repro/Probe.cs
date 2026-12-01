using System.Collections.Immutable;
using System.Text.Json;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Microsoft.Extensions.Logging;

namespace NetBugRepro;

// ---------- минимальный контекст, модель, событие ----------

public interface IProbe : IBoundedContext { }

public sealed class ProbeDescription : IBoundedContextDescription
{
    public string ContextName => "Probe";
    public int MicroserviceVersion => 1;
}

/// <summary>VO с реальными данными; в словаре лежит как IValueObject — ровно как в DomainEvent.ChangedValueObjects.</summary>
public sealed class PartnerName : IValueObject
{
    public string Value { get; init; } = "";
    public long Code { get; init; }
}

// init-аксессоры — иммутабельность по QG011 (анализаторы приезжают вместе с пакетом SeedWorks).
public sealed class ProbeModel : IAnemicModel<IProbe>
{
    public Guid Id { get; init; }
    public long Version { get; init; }
    public string CommandName { get; init; } = "AddPartner";
    public string SubjectName { get; init; } = "Probe";
    public Guid CorrelationToken { get; init; }
    public IDictionary<string, IValueObject> Invariants { get; init; } = new Dictionary<string, IValueObject>();
    public IDictionary<string, IValueObject> GetValueObjects() => Invariants;
}

public sealed class Scope : IBoundedContextScope<IProbe>
{
    public IReadOnlyDictionary<string, IAggregateBusinessOperation<IProbe>> Operations { get; }
        = ImmutableDictionary<string, IAggregateBusinessOperation<IProbe>>.Empty;
    public IReadOnlyList<IBusinessEntityValidator<IProbe>> Validators { get; } = Array.Empty<IBusinessEntityValidator<IProbe>>();
}

public sealed class AlwaysFailsValidator : IBusinessOperationValidator<IProbe>
{
    public string Name => "AlwaysFails";
    public bool ValidateModel(IAnemicModel<IProbe> anemicModel) => false;
}

public sealed class AlwaysPassesValidator : IBusinessOperationValidator<IProbe>
{
    public string Name => "AlwaysPasses";
    public bool ValidateModel(IAnemicModel<IProbe> anemicModel) => true;
}

public sealed class ValidatedOperation : AggregateBusinessOperation<ValidatedOperation, IProbe>
{
    public ValidatedOperation(IBusinessOperationValidator<IProbe> validator) : base(validator) { }
}

public static class Probe
{
    public static readonly string Results = Path.Combine(AppContext.BaseDirectory, "results.txt");
    public static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "outbox.log");

    public static Dictionary<string, IValueObject> Vos()
        => new() { ["Partner"] = new PartnerName { Value = "Ivanov", Code = 42 } };

    public static IDomainEvent<IProbe> NewEvent(long version = 1)
        => new DomainEvent<IProbe>(
            Guid.NewGuid(), version,
            CommandToAggregate.Commit(Guid.NewGuid(), "AddPartner", "Probe"),
            Vos(), new ProbeDescription(), DomainOperationResultEnum.Success, "ok");

    public static void Record(string line)
    {
        var text = $"{DateTime.UtcNow:HH:mm:ss.fff} {line}{Environment.NewLine}";
        File.AppendAllText(Results, text);
    }

    /// <summary>Вытащить changedValueObjectsJson из JSON конверта (Kafka) или из объекта конверта (Postgres).</summary>
    public static string ExtractCvo(object envelopeOrJson)
    {
        if (envelopeOrJson is string json)
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("changedValueObjectsJson").GetString() ?? "";
        }

        var p = envelopeOrJson.GetType().GetProperty("ChangedValueObjectsJson");
        return p?.GetValue(envelopeOrJson)?.ToString() ?? "";
    }
}

// ---------- простой логгер в файл (без Logging.Console) ----------

public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _path;
    private readonly object _gate = new();

    public FileLoggerProvider(string path)
    {
        _path = path;
        if (File.Exists(path)) File.Delete(path);
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() { }

    private void Write(string line)
    {
        lock (_gate) File.AppendAllText(_path, line + Environment.NewLine);
    }

    private sealed class FileLogger : ILogger
    {
        private readonly FileLoggerProvider _owner;
        private readonly string _category;

        public FileLogger(FileLoggerProvider owner, string category)
        {
            _owner = owner;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _owner.Write($"{DateTime.UtcNow:HH:mm:ss.fff} [{logLevel}] {_category}: {formatter(state, exception)}"
                + (exception is null ? "" : $" | {exception.GetType().Name}: {exception.Message}"));
    }
}
