using DigiTFactory.Libraries.SeedWorks.Events;
using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Portability.Domain;
using Portability.Domain.Abstraction;
using Portability.Domain.Implementation;
using Portability.Domain.Specifications;
using Xunit;

public class CsvDocumentAggregateTest
{
    private static CommandToAggregate Command(string name)
        => CommandToAggregate.Commit(Guid.NewGuid(), name, "Portability", 1);

    [Fact]
    public void ExportRecords_Valid_Succeeds()
    { var r = Aggregate.CreateInstance(new AnemicModel()).ExportRecords(new[] { "row1", "row2" }, Guid.NewGuid(), Command("ExportRecords")); Assert.Equal(DomainOperationResultEnum.Success, r.Result); Assert.Equal(2, r.Model().Rows.Count); }
    [Fact]
    public void ImportRecords_Valid_Succeeds()
    { var r = Aggregate.CreateInstance(new AnemicModel()).ImportRecords(new[] { "row1" }, Guid.NewGuid(), Command("ImportRecords")); Assert.Equal(DomainOperationResultEnum.Success, r.Result); }
    [Fact]
    public void ImportSomatic_Valid_Succeeds()
    { var r = Aggregate.CreateInstance(new AnemicModel()).ImportSomatic(new[] { "row1" }, Guid.NewGuid(), Command("ImportSomatic")); Assert.Equal(DomainOperationResultEnum.Success, r.Result); }

    [Fact]
    public void HeaderContractSpecification_WhenHeadersDiffer_ShouldReturnFalse()
    {
        var model = new AnemicModel { Root = CsvDocumentRoot.CreateInstance(new[] { "unexpected" }) };
        var data = BusinessOperationData<IPortability, ICsvDocumentAnemicModel>
            .Commit<IPortability, ICsvDocumentAnemicModel>(model, model);

        Assert.False(new HeaderContractSpecification().IsSatisfiedBy(data));
    }
}
