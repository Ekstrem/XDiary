using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using DigiTFactory.Libraries.SeedWorks.Result;
using XDiary.Contracts;
using Xunit;

public sealed class AggregateOperationTests
{
    [Fact]
    public void Connect_WhenCommandVersionIsLowerThanCurrent_ShouldCopyCommandMetadataExactly()
    {
        var command = AggregateTestCommand.Create("Connect", 42);
        var current = new AnemicModel { Version = command.Version + 1000 };

        var result = Aggregate.CreateInstance(current)
            .Connect(Guid.NewGuid(), Credentials.CreateInstance("key", "token", "2999-01-01T00:00:00+00:00"), command);

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.Equal(command.Version, result.Model().Version);
        Assert.Equal(command.CommandName, result.Model().CommandName);
        Assert.Equal(command.SubjectName, result.Model().SubjectName);
        Assert.Equal(command.CorrelationToken, result.Model().CorrelationToken);
    }

    [Fact]
    public void SingleSourcePerClientValidator_WhenClientChanges_ShouldRejectWithoutPublishableEvent()
    {
        var current = new AnemicModel { Root = GarminSyncRoot.CreateInstance(Guid.NewGuid(), "garmin") };

        var result = Aggregate.CreateInstance(current)
            .Connect(Guid.NewGuid(), Credentials.CreateInstance("key", "token", "2999-01-01T00:00:00+00:00"), AggregateTestCommand.Create("Connect"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.False(result is IPublishableAggregateResult<IGarminGateway, IGarminGatewayAnemicModel>);
        Assert.Throws<InvalidOperationException>(() => result.Event);
    }

    [Fact]
    public void Connect_WhenCommandIsMissing_ShouldFailFast()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Aggregate.CreateInstance(new AnemicModel()).Connect(Guid.NewGuid(), Credentials.CreateInstance("key", "token", ""), command: null));
    }
}
