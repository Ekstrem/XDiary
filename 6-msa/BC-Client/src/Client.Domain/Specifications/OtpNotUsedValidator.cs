namespace Client.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;

internal sealed class OtpNotUsedValidator : IBusinessOperationValidator<IClients, IClientAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj)
        => obj.Aggregate.OtpCode != string.Empty;

    public string Reason => "Код уже использован.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
