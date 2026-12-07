namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Токен в кандидате Connect не истёк.</summary>
internal sealed class TokenNotExpiredAssertion : IBusinessOperationAssertion<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Model.Credentials is null || !TokenExpiry.IsExpired(obj.Model.Credentials.TokenExpiry);

    public string Reason => "token_expired";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
