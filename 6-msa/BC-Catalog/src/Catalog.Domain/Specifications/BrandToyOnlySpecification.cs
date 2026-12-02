namespace Catalog.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
internal sealed class BrandToyOnlySpecification : IBusinessOperationAssertion<ICatalog, ICatalogAnemicModel>
{
    public bool IsSatisfiedBy(ICatalogAnemicModel model) => string.IsNullOrEmpty(model.Brand) || model.Root.Kind == "toy";
    public bool IsSatisfiedBy(BusinessOperationData<ICatalog, ICatalogAnemicModel> obj) => IsSatisfiedBy(obj.Model);
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    public string Reason => "brand заполняется только для toy.";
}