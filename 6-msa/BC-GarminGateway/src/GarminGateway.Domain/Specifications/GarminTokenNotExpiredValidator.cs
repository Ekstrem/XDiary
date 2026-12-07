namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Sync и FetchActivities возможны только с неистёкшим токеном текущего подключения.</summary>
internal sealed class GarminTokenNotExpiredValidator : IBusinessOperationValidator<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Aggregate.Credentials is null || !TokenExpiry.IsExpired(obj.Aggregate.Credentials.TokenExpiry);

    public string Reason => "token_expired";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
