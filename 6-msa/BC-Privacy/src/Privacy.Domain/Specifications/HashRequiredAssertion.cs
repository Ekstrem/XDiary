namespace Privacy.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Privacy.Domain;
using Privacy.Domain.Abstraction;

internal sealed class HashRequiredAssertion : IBusinessOperationAssertion<IPrivacy, IPinCredentialAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IPrivacy, IPinCredentialAnemicModel> obj)
        => !string.IsNullOrWhiteSpace(obj.Model.Root.Hash);

    public string Reason => "Hash обязателен (NoPlaintext).";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
