namespace Privacy.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Privacy.Domain;
using Privacy.Domain.Abstraction;

/// <summary>Отказ неверного текущего PIN; вызывается после фактической проверки PBKDF2 по реальному агрегату.</summary>
public sealed class CurrentPinMismatchValidator : IBusinessOperationValidator<IPrivacy, IPinCredentialAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IPrivacy, IPinCredentialAnemicModel> obj) => false;

    public string Reason => "Текущий PIN неверен";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
