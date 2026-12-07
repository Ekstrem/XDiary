namespace Portability.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Portability.Domain;
using Portability.Domain.Abstraction;

internal sealed class HeaderContractSpecification : IBusinessOperationAssertion<IPortability, ICsvDocumentAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IPortability, ICsvDocumentAnemicModel> obj)
        => obj.Model.Root.Headers.SequenceEqual(CsvHeaderContract.All);

    public string Reason => "Колонки CSV должны совпадать с CSV_HEADERS.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
