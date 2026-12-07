using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using Journal.Domain;
using Journal.Domain.Abstraction;
using Journal.Domain.Implementation;
using XDiary.Contracts;
using Xunit;

/// <summary>
/// BE-161 / builder-пилот SeedWorks 0.10.0: контракт AggregateOperation, который не покрывают
/// перенесённые доменные сценарии — версия кандидата, явные стадии спецификаций и publishable-результат.
/// </summary>
public sealed class AggregateOperationBuilderTests
{
    private static CommandToAggregate Cmd(string name, long? version = null)
        => CommandToAggregate.Commit(Guid.NewGuid(), name, "test", version ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    private static IJournalAnemicModel StartManual()
        => Aggregate.CreateInstance(new AnemicModel())
            .StartManualEntry(Guid.NewGuid(), Cmd("StartManualEntry"))
            .Model();

    [Fact]
    public void StartManualEntry_WhenCommandVersionIsLowerThanCurrent_ShouldUseCommandVersionExactly()
    {
        var command = Cmd("StartManualEntry", 42);
        var current = new AnemicModel { Version = command.Version + 1000 };

        var result = Aggregate.CreateInstance(current).StartManualEntry(Guid.NewGuid(), command);

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.Equal(command.Version, result.Model().Version);
        Assert.Equal(command.CommandName, result.Model().CommandName);
        Assert.Equal(command.SubjectName, result.Model().SubjectName);
        Assert.Equal(command.CorrelationToken, result.Model().CorrelationToken);
    }

    [Fact]
    public void SpecifyDuration_WhenDurationIsZero_ShouldFailThroughStateSpecification()
    {
        var result = Aggregate.CreateInstance(StartManual()).SpecifyDuration(0, Cmd("SpecifyDuration"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.Contains(result.Reason, reason => reason.Contains("DurationPositive", StringComparison.Ordinal));
    }

    [Fact]
    public void WhenIsoValidAssertion_WhenInvalidIso_ShouldReturnException()
    {
        var result = Aggregate.CreateInstance(StartManual()).SpecifyWhen("не дата", Cmd("SpecifyWhen"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.Contains(result.Reason, reason => reason.Contains("ISO 8601", StringComparison.Ordinal));
    }

    [Fact]
    public void SpecifyWhen_WhenInvalidIso_ShouldNotHavePublishableEvent()
    {
        var result = Aggregate.CreateInstance(StartManual()).SpecifyWhen("не дата", Cmd("SpecifyWhen"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.False(result is IPublishableAggregateResult<IJournal, IJournalAnemicModel>);
        Assert.Throws<InvalidOperationException>(() => result.Event);
    }

    [Fact]
    public void StartManualEntry_WhenNoRulesExist_ShouldReturnPublishableSuccess()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).StartManualEntry(Guid.NewGuid(), Cmd("StartManualEntry"));

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        var publishable = Assert.IsAssignableFrom<IPublishableAggregateResult<IJournal, IJournalAnemicModel>>(result);
        Assert.Equal(DomainOperationResultEnum.Success, publishable.Event.Result);
    }
}
