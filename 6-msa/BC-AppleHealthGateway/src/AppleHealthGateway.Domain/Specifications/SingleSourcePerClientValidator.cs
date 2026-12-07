namespace AppleHealthGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using AppleHealthGateway.Domain;
using AppleHealthGateway.Domain.Abstraction;

/// <summary>Configure возможен, пока существующий Apple Health-источник принадлежит тому же клиенту.</summary>
internal sealed class SingleSourcePerClientValidator : IBusinessOperationValidator<IAppleHealthGateway, IAppleHealthGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IAppleHealthGateway, IAppleHealthGatewayAnemicModel> obj)
        => obj.Model.Root is not null
           && new SingleSourcePerClientSpecification().IsSatisfiedBy(obj.Model.Root.ClientId, obj.Aggregate);

    public string Reason => new SingleSourcePerClientSpecification().Reason;

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
