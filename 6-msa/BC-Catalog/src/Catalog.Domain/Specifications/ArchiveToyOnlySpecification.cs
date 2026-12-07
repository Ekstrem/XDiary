namespace Catalog.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
internal sealed class ArchiveToyOnlySpecification : IBusinessOperationValidator<ICatalog, ICatalogAnemicModel>
{
    public bool IsSatisfiedBy(ICatalogAnemicModel model) => model.Root.Kind == "toy";
    public bool IsSatisfiedBy(BusinessOperationData<ICatalog, ICatalogAnemicModel> obj) => IsSatisfiedBy(obj.Aggregate);
    public string Reason => "Archive применяется только для toy.";
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}