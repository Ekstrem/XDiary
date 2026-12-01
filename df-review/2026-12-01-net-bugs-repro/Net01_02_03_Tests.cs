using System.Reflection;
using DigiTFactory.Libraries.EventBus.Kafka;
using DigiTFactory.Libraries.EventBus.Postgres;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.Serialization;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Xunit;

namespace NetBugRepro;

public class Net01_02_03_Tests
{
    // ---------- NET-01: AggregateBusinessOperation + failed ValidateModel ----------

    [Fact]
    public void NET01_FailedValidateModel_MustBe_ExceptionWithReason()
    {
        var op = new ValidatedOperation(new AlwaysFailsValidator());
        var result = op.Handle(new ProbeModel(), CommandToAggregate.Commit(Guid.NewGuid(), "X", "Y"), new Scope());

        Probe.Record($"NET-01 failed ValidateModel (SeedWorks {typeof(ValidatedOperation).Assembly.GetName().Version}): " +
                     $"Result={result.Result}; Reason=[{string.Join(" | ", result.Reason)}]");

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.NotEmpty(result.Reason);
    }

    [Fact]
    public void NET01_Control_PassingValidator_IsSuccess()
    {
        var op = new ValidatedOperation(new AlwaysPassesValidator());
        var result = op.Handle(new ProbeModel(), CommandToAggregate.Commit(Guid.NewGuid(), "X", "Y"), new Scope());

        Probe.Record($"NET-01 CONTROL passing validator: Result={result.Result}");
        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
    }

    // ---------- NET-02: сериализация VO в конвертах ----------

    [Fact]
    public void NET02_KafkaEnvelope_MustKeepValueObjectPayload()
    {
        var asm = typeof(KafkaEventBus).Assembly;
        var serializer = asm.GetType("DigiTFactory.Libraries.EventBus.Kafka.DomainEventSerializer", throwOnError: true)!;
        var serialize = serializer.GetMethod("Serialize", BindingFlags.Public | BindingFlags.Static)!;
        var json = (string)serialize.MakeGenericMethod(typeof(IProbe)).Invoke(null, new object[] { Probe.NewEvent() })!;
        var cvo = Probe.ExtractCvo(json);

        Probe.Record($"NET-02 EventBus.Kafka {asm.GetName().Version} Serialize: changedValueObjectsJson={cvo}");
        Assert.Contains("Ivanov", cvo, StringComparison.Ordinal);
    }

    [Fact]
    public void NET02_PostgresEnvelope_MustKeepValueObjectPayload()
    {
        var asm = typeof(PostgresEventBus).Assembly;
        var serializer = asm.GetType("DigiTFactory.Libraries.EventBus.Postgres.DomainEventSerializer", throwOnError: true)!;
        var toEnvelope = serializer.GetMethod("ToEnvelope", BindingFlags.Public | BindingFlags.Static)!;
        var envelope = toEnvelope.MakeGenericMethod(typeof(IProbe)).Invoke(null, new object[] { Probe.NewEvent() })!;
        var cvo = Probe.ExtractCvo(envelope);

        Probe.Record($"NET-02 EventBus.Postgres {asm.GetName().Version} ToEnvelope: changedValueObjectsJson={cvo}");
        Assert.Contains("Ivanov", cvo, StringComparison.Ordinal);
    }

    [Fact]
    public void NET02_Control_SeedWorksValueObjectSerializer_KeepsPayload()
    {
        var registry = new ValueObjectTypeRegistry().Register<PartnerName>();
        var serializer = ValueObjectSerializerFactory.CreateDefault(registry);
        var json = serializer.Serialize(Probe.Vos());

        Probe.Record($"NET-02 CONTROL SeedWorks IValueObjectSerializer: {json}");
        Assert.Contains("Ivanov", json, StringComparison.Ordinal);
    }

    // ---------- NET-03 / NET-04: внешний подписчик не может наблюдать конверт ----------

    [Theory]
    [InlineData("Kafka")]
    [InlineData("Postgres")]
    public void NET03_04_Envelope_MustBePublicForExternalSubscribers(string bus)
    {
        var asm = bus == "Kafka" ? typeof(KafkaEventBus).Assembly : typeof(PostgresEventBus).Assembly;
        var envelope = asm.GetType($"DigiTFactory.Libraries.EventBus.{bus}.DomainEventEnvelope", throwOnError: true)!;

        Probe.Record($"{bus} {asm.GetName().Version}: DomainEventEnvelope IsPublic={envelope.IsPublic}; " +
                     $"IDomainEventHandler<T> members={(typeof(IDomainEventHandler<IProbe>).GetMembers().Length)} (маркер без методов)");

        // Dispatch идёт через `handler is IObserver<DomainEventEnvelope>`; при internal-конверте внешний обработчик
        // этот интерфейс реализовать не может — событие некому получить.
        Assert.True(envelope.IsPublic, "DomainEventEnvelope internal: внешний IObserver<DomainEventEnvelope> невозможен (CS0122)");
    }
}
