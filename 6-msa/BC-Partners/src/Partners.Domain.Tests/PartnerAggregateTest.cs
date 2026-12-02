using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Result;
using Partners.Domain.Implementation;
using Xunit;

public class PartnerAggregateTest
{
    [Fact]
    public void Register_Then_Rename_Then_Remove()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).Register("Alice", Guid.NewGuid(), AggregateTestCommands.Create("Register"));
        Assert.Equal(DomainOperationResultEnum.Success, start.Result);
        var rename = Aggregate.CreateInstance(start.Model()).Rename("Bob", AggregateTestCommands.Create("Rename"));
        Assert.Equal(DomainOperationResultEnum.Success, rename.Result);
        var remove = Aggregate.CreateInstance(rename.Model()).Remove(AggregateTestCommands.Create("Remove"));
        Assert.Equal(DomainOperationResultEnum.Success, remove.Result);
    }

    [Fact]
    public void Register_WhenCommandProvided_ShouldUseCommandMetadata()
    {
        var command = AggregateTestCommands.Create("Register");

        var result = Aggregate.CreateInstance(new AnemicModel()).Register("Alice", Guid.NewGuid(), command);

        Assert.Equal(command.Version, result.Model().Version);
        Assert.Equal(command.CommandName, result.Model().CommandName);
        Assert.Equal(command.SubjectName, result.Model().SubjectName);
        Assert.Equal(command.CorrelationToken, result.Model().CorrelationToken);
    }

    [Fact]
    public void NameRequiredSpecification_WhenNameEmpty_ShouldFail()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).Register("", Guid.NewGuid(), AggregateTestCommands.Create("Register"));
        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void Register_WhenCommandMissing_ShouldFailFast()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Aggregate.CreateInstance(new AnemicModel()).Register("Alice", Guid.NewGuid()));
    }

    [Fact]
    public void GenderEnumSpecification_WhenGenderInvalid_ShouldFail()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).Register("Alice", Guid.NewGuid(), AggregateTestCommands.Create("Register"));
        var result = Aggregate.CreateInstance(start.Model()).UpdateProfile("photo", "x", "note", AggregateTestCommands.Create("UpdateProfile"));
        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void Remove_SetsDeletedAt()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).Register("Alice", Guid.NewGuid(), AggregateTestCommands.Create("Register"));
        var remove = Aggregate.CreateInstance(start.Model()).Remove(AggregateTestCommands.Create("Remove"));
        Assert.Equal(DomainOperationResultEnum.Success, remove.Result);
        Assert.NotNull(remove.Model().DeletedAt);
    }

    [Fact]
    public void Remove_IsIdempotent()
    {
        var start = Aggregate.CreateInstance(new AnemicModel()).Register("Alice", Guid.NewGuid(), AggregateTestCommands.Create("Register"));
        var remove1 = Aggregate.CreateInstance(start.Model()).Remove(AggregateTestCommands.Create("Remove"));
        var remove2 = Aggregate.CreateInstance(remove1.Model()).Remove(AggregateTestCommands.Create("Remove"));
        Assert.Equal(DomainOperationResultEnum.Success, remove2.Result);
        Assert.Equal(remove1.Model().DeletedAt, remove2.Model().DeletedAt);
    }
}
