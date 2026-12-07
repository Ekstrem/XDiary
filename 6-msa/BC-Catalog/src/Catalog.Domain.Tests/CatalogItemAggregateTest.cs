using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Result;
using Catalog.Domain.Implementation;
using Xunit;

public class CatalogItemAggregateTest
{
    [Fact]
    public void Add_Then_Rename_Then_Remove()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).AddItem("toy", "Ball", Guid.NewGuid(), AggregateTestCommands.Create("AddItem"));
        Assert.Equal(DomainOperationResultEnum.Success, start.Result);
        var rename = Aggregate.CreateInstance(start.Model()).Rename("Big Ball", AggregateTestCommands.Create("Rename"));
        Assert.Equal(DomainOperationResultEnum.Success, rename.Result);
        var remove = Aggregate.CreateInstance(rename.Model()).Remove(AggregateTestCommands.Create("Remove"));
        Assert.Equal(DomainOperationResultEnum.Success, remove.Result);
    }

    [Fact]
    public void AddItem_WhenCommandProvided_ShouldUseCommandMetadata()
    {
        var command = AggregateTestCommands.Create("AddItem");

        var result = Aggregate.CreateInstance(new AnemicModel()).AddItem("toy", "Ball", Guid.NewGuid(), command);

        Assert.Equal(command.Version, result.Model().Version);
        Assert.Equal(command.CommandName, result.Model().CommandName);
        Assert.Equal(command.SubjectName, result.Model().SubjectName);
        Assert.Equal(command.CorrelationToken, result.Model().CorrelationToken);
    }

    [Fact]
    public void NameRequiredSpecification_WhenRenamedToWhitespace_ShouldFail()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).AddItem("toy", "Ball", Guid.NewGuid(), AggregateTestCommands.Create("AddItem"));
        var result = Aggregate.CreateInstance(start.Model()).Rename(" ", AggregateTestCommands.Create("Rename"));
        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void KindEnumSpecification_WhenKindInvalid_ShouldFail()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).AddItem("bad", "X", Guid.NewGuid(), AggregateTestCommands.Create("AddItem"));
        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void AddItem_WhenCommandMissing_ShouldFailFast()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Aggregate.CreateInstance(new AnemicModel()).AddItem("toy", "Ball", Guid.NewGuid()));
    }

    [Fact]
    public void ArchiveToyOnlySpecification_WhenItemIsNotToy_ShouldFail()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).AddItem("costume", "Costume", Guid.NewGuid(), AggregateTestCommands.Create("AddItem"));
        var result = Aggregate.CreateInstance(start.Model()).Archive(AggregateTestCommands.Create("Archive"));
        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void RestoreToyOnlySpecification_WhenItemIsNotToy_ShouldFail()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).AddItem("costume", "Costume", Guid.NewGuid(), AggregateTestCommands.Create("AddItem"));
        var result = Aggregate.CreateInstance(start.Model()).Restore(AggregateTestCommands.Create("Restore"));
        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void Archive_Toy_Succeeds()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).AddItem("toy", "Ball", Guid.NewGuid(), AggregateTestCommands.Create("AddItem"));
        var result = Aggregate.CreateInstance(start.Model()).Archive(AggregateTestCommands.Create("Archive"));
        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
    }
}
