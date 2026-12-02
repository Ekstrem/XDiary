namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Connect возможен, пока существующий Garmin-источник принадлежит тому же клиенту.</summary>
internal sealed class SingleSourcePerClientValidator : IBusinessOperationValidator<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Model.Root is not null
           && new SingleSourcePerClientSpecification().IsSatisfiedBy(obj.Model.Root.ClientId, obj.Aggregate);

    public string Reason => "validation_error";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
