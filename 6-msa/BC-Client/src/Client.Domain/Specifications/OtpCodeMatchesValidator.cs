namespace Client.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;

/// <summary>VerifyOtp помещает результат сравнения кода в Verified кандидата.</summary>
internal sealed class OtpCodeMatchesValidator : IBusinessOperationValidator<IClients, IClientAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj)
        => obj.Model.Verified;

    public string Reason => "Неверный код.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
