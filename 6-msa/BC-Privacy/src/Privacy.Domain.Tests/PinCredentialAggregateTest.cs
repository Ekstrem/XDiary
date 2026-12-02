using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using Privacy.Domain.Implementation;
using Xunit;

public class PinCredentialAggregateTest
{
    private static CommandToAggregate Command(string name, long version = 1)
        => CommandToAggregate.Commit(Guid.NewGuid(), name, "Privacy", version);

    [Fact]
    public void SetPin_Valid_Succeeds()
    { var r = Aggregate.CreateInstance(new AnemicModel()).SetPin(Guid.NewGuid(), "salt", "hash", 100000, Command("SetPin")); Assert.Equal(DomainOperationResultEnum.Success, r.Result); }
    [Fact]
    public void SetPin_HashRequiredAssertion_WhenHashIsEmpty_ShouldFail()
    { var r = Aggregate.CreateInstance(new AnemicModel()).SetPin(Guid.NewGuid(), "salt", "", 100000, Command("SetPin")); Assert.NotEqual(DomainOperationResultEnum.Success, r.Result); }
    [Fact]
    public void SinglePinPerClientSpecification_WhenClientChanges_ShouldFail()
    {
        var first = Aggregate.CreateInstance(new AnemicModel())
            .SetPin(Guid.NewGuid(), "salt", "hash", 100000, Command("SetPin"));

        var result = Aggregate.CreateInstance(first.Model())
            .SetPin(Guid.NewGuid(), "salt", "hash", 100000, Command("SetPin", 2));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.Contains(result.Reason, reason => reason.Contains("только один PIN", StringComparison.Ordinal));
    }
    [Fact]
    public void Lock_Then_Unlock()
    {
        var set = Aggregate.CreateInstance(new AnemicModel()).SetPin(Guid.NewGuid(), "salt", "hash", 100000, Command("SetPin"));
        var locked = Aggregate.CreateInstance(set.Model()).Lock(Command("Lock", 2));
        Assert.True(locked.Model().Locked);
        var unlocked = Aggregate.CreateInstance(locked.Model()).Unlock(Command("Unlock", 3));
        Assert.False(unlocked.Model().Locked);
    }
}
