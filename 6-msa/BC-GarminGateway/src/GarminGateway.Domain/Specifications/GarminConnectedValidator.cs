namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Sync и FetchActivities возможны только для подключённого Garmin-источника.</summary>
internal sealed class GarminConnectedValidator : IBusinessOperationValidator<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Aggregate.Root is not null && !string.IsNullOrWhiteSpace(obj.Aggregate.Credentials?.ApiKey);

    public string Reason => "not_connected";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
