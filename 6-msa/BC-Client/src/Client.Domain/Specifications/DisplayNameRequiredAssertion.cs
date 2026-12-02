namespace Client.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;

internal sealed class DisplayNameRequiredAssertion : IBusinessOperationAssertion<IClients, IClientAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj)
        => !string.IsNullOrWhiteSpace(obj.Model.DisplayName);

    public string Reason => "displayName обязателен.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
