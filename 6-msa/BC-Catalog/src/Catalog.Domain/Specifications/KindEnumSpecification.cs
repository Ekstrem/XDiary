namespace Catalog.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
internal sealed class KindEnumSpecification : IBusinessOperationAssertion<ICatalog, ICatalogAnemicModel>
{
    public bool IsSatisfiedBy(string kind) => kind is "costume" or "toy" or "fantasy" or "contraception";
    public bool IsSatisfiedBy(BusinessOperationData<ICatalog, ICatalogAnemicModel> obj) => IsSatisfiedBy(obj.Model.Root.Kind);
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    public string Reason => "kind должен быть costume|toy|fantasy|contraception.";
}