namespace Client.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;

internal sealed class OtpAttemptsLimitValidator : IBusinessOperationValidator<IClients, IClientAnemicModel>
{
    private const int MaxOtpAttempts = 5;

    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj)
        => obj.Aggregate.OtpAttempts < MaxOtpAttempts;

    public string Reason => "Слишком много попыток, попробуйте позже.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
