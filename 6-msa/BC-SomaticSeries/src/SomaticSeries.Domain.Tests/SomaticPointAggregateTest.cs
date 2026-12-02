using DigiTFactory.Libraries.SeedWorks.Events;
using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Result;
using SomaticSeries.Domain.Implementation;
using Xunit;

public class SomaticPointAggregateTest
{
    private static CommandToAggregate Command()
        => CommandToAggregate.Commit(Guid.NewGuid(), "RecordPoint", "SomaticSeries", 1);

    [Fact]
    public void RecordPoint_Valid_Succeeds()
    {
        var res = Aggregate.CreateInstance(new AnemicModel()).RecordPoint("2026-10-29T21:00", 72, 55, Guid.NewGuid(), Command());
        Assert.Equal(DomainOperationResultEnum.Success, res.Result);
    }
    [Fact]
    public void RecordPoint_MinuteGranularitySpecification_WhenBadT_ShouldFail()
    {
        var res = Aggregate.CreateInstance(new AnemicModel()).RecordPoint("bad", 72, 55, Guid.NewGuid(), Command());
        Assert.NotEqual(DomainOperationResultEnum.Success, res.Result);
    }
    [Fact]
    public void RecordPoint_NonNegativeSpecification_WhenNegative_ShouldFail()
    {
        var res = Aggregate.CreateInstance(new AnemicModel()).RecordPoint("2026-10-29T21:00", -1, 55, Guid.NewGuid(), Command());
        Assert.NotEqual(DomainOperationResultEnum.Success, res.Result);
    }
}
