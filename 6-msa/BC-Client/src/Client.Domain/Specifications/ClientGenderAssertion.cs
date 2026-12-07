namespace Client.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;

internal sealed class ClientGenderAssertion : IBusinessOperationAssertion<IClients, IClientAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj)
        => obj.Model.Gender is "male" or "female";

    public string Reason => "gender: допустимо male или female.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
