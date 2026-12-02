namespace Catalog.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
internal sealed class NameRequiredSpecification : IBusinessOperationAssertion<ICatalog, ICatalogAnemicModel>
{
    public bool IsSatisfiedBy(ICatalogAnemicModel model) => !string.IsNullOrWhiteSpace(model.Root.Name);
    public bool IsSatisfiedBy(BusinessOperationData<ICatalog, ICatalogAnemicModel> obj) => IsSatisfiedBy(obj.Model);
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    public string Reason => "Имя элемента обязательно.";
}