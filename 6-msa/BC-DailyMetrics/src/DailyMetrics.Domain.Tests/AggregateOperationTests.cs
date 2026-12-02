using DailyMetrics.Domain;
using DailyMetrics.Domain.Abstraction;
using DailyMetrics.Domain.Implementation;
using DigiTFactory.Libraries.SeedWorks.Result;
using XDiary.Contracts;
using Xunit;

public sealed class AggregateOperationTests
{
    [Fact]
    public void RecordStress_WhenCommandVersionIsLowerThanCurrent_ShouldCopyCommandMetadataExactly()
    {
        var command = AggregateTestCommand.Create("RecordStress", 42);
        var current = new AnemicModel { Version = command.Version + 1000 };

        var result = Aggregate.CreateInstance(current).RecordStress("2026-10-29", 50, Guid.NewGuid(), command);

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.Equal(command.Version, result.Model().Version);
        Assert.Equal(command.CommandName, result.Model().CommandName);
        Assert.Equal(command.SubjectName, result.Model().SubjectName);
        Assert.Equal(command.CorrelationToken, result.Model().CorrelationToken);
    }

    [Fact]
    public void StressNonNegativeAssertion_WhenStressIsNegative_ShouldRejectWithoutPublishableEvent()
    {
        var result = Aggregate.CreateInstance(new AnemicModel())
            .RecordStress("2026-10-29", -1, Guid.NewGuid(), AggregateTestCommand.Create("RecordStress"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.False(result is IPublishableAggregateResult<IDailyMetrics, IDailyMetricsAnemicModel>);
        Assert.Throws<InvalidOperationException>(() => result.Event);
    }

    [Fact]
    public void RestingHrNonNegativeAssertion_WhenRestingHrIsNegative_ShouldReject()
    {
        var result = Aggregate.CreateInstance(new AnemicModel())
            .RecordRestingHr("2026-10-29", -1, Guid.NewGuid(), AggregateTestCommand.Create("RecordRestingHr"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
    }

    [Fact]
    public void RecordStress_WhenCommandIsMissing_ShouldFailFast()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Aggregate.CreateInstance(new AnemicModel()).RecordStress("2026-10-29", 50, Guid.NewGuid(), command: null));
    }
}
