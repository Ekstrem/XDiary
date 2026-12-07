namespace Privacy.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Privacy.Domain;
using Privacy.Domain.Abstraction;

internal sealed class SinglePinPerClientSpecification : IBusinessOperationValidator<IPrivacy, IPinCredentialAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IPrivacy, IPinCredentialAnemicModel> obj)
        => obj.Aggregate.Root.ClientId == Guid.Empty || obj.Aggregate.Root.ClientId == obj.Model.Root.ClientId;

    public string Reason => "У клиента может быть только один PIN.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
