namespace Client.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;

internal sealed class OtpNotExpiredValidator : IBusinessOperationValidator<IClients, IClientAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj)
        => obj.Aggregate.OtpExpiresAt is not null && obj.Aggregate.OtpExpiresAt.Value >= DateTime.UtcNow;

    public string Reason => "Код истёк.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
