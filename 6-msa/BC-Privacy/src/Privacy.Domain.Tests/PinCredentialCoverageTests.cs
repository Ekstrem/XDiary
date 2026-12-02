using System.Reflection;
using DigiTFactory.Libraries.SeedWorks.Events;
using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.Testing;
using Privacy.Domain;
using Privacy.Domain.Abstraction;
using Privacy.Domain.Implementation;
using Privacy.Domain.Security;
using Privacy.Domain.Specifications;
using Xunit;

// BE-149 / QG-702: coverage-assertion — каждый бизнес-метод и каждый инвариант
// агрегата PinCredential обязан иметь тест (Verify + VerifyInvariants).
public class PinCredentialCoverageTests
{
    private static bool IsTest(MethodInfo m)
        => m.GetCustomAttributes().Any(a => a.GetType().Name is "FactAttribute" or "TheoryAttribute");

    private static CommandToAggregate Command(string name, long version = 1)
        => CommandToAggregate.Commit(Guid.NewGuid(), name, "Privacy", version);

    [Fact]
    public void Coverage_VerifyAndVerifyInvariants_Passes()
    {
        AggregateCoverage.Verify<Aggregate>(Assembly.GetExecutingAssembly(), IsTest);
        AggregateCoverage.VerifyInvariants(typeof(Aggregate).Assembly, Assembly.GetExecutingAssembly(), IsTest);
    }

    // ---- ChangePin ----
    [Fact]
    public void ChangePin_WhenPinSet_ShouldSucceed()
    {
        var set = Aggregate.CreateInstance(new AnemicModel()).SetPin(Guid.NewGuid(), "salt", "hash", 100000, Command("SetPin"));
        var result = Aggregate.CreateInstance(set.Model()).ChangePin("salt2", "hash2", 100000, Command("ChangePin", 2));
        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
    }

    // ---- Remove ----
    [Fact]
    public void Remove_WhenPinSet_ShouldSucceed()
    {
        var set = Aggregate.CreateInstance(new AnemicModel()).SetPin(Guid.NewGuid(), "salt", "hash", 100000, Command("SetPin"));
        var result = Aggregate.CreateInstance(set.Model()).Remove(Command("Remove", 2));
        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void CurrentPinMatchesValidator_WhenCurrentPinWrong_ShouldReturnExceptionWithoutPublishableEvent()
    {
        var known = PinHasher.Hash("1234");
        var set = Aggregate.CreateInstance(new AnemicModel())
            .SetPin(Guid.NewGuid(), known.Salt, known.Hash, known.Iter, Command("SetPin"));

        var result = Aggregate.CreateInstance(set.Model()).ChangePin(
            "salt2", "hash2", 100000, Command("ChangePin", 2), CurrentPinCandidate.Create("0000"));

        Assert.Equal(DomainOperationResultEnum.Exception, result.Result);
        Assert.Contains("Текущий PIN неверен", result.Reason);
        Assert.False(result is IPublishableAggregateResult<Privacy.Domain.IPrivacy, IPinCredentialAnemicModel>);
        Assert.Throws<InvalidOperationException>(() => result.Event);
    }

    [Fact]
    public void ChangePin_WhenCurrentPinCandidateMatches_ShouldSucceedWithoutPersistingInput()
    {
        var known = PinHasher.Hash("1234");
        var set = Aggregate.CreateInstance(new AnemicModel())
            .SetPin(Guid.NewGuid(), known.Salt, known.Hash, known.Iter, Command("SetPin"));
        var candidate = CurrentPinCandidate.Create("1234");

        var result = Aggregate.CreateInstance(set.Model()).ChangePin(
            "salt2", "hash2", 100000, Command("ChangePin", 2), candidate);

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.DoesNotContain(result.Model().GetValueObjects().Values, value => value is CurrentPinCandidate);
        Assert.DoesNotContain("1234", candidate.ToString());
    }
}
