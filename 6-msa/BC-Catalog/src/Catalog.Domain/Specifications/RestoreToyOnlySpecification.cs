namespace Catalog.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Catalog.Domain;
using Catalog.Domain.Abstraction;

internal sealed class RestoreToyOnlySpecification : IBusinessOperationValidator<ICatalog, ICatalogAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<ICatalog, ICatalogAnemicModel> obj)
        => obj.Aggregate.Root.Kind == "toy";

    public string Reason => "Restore применяется только для toy.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
