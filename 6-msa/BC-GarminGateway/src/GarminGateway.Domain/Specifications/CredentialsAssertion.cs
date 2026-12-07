namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Новое состояние содержит ApiKey и корректный формат TokenExpiry.</summary>
internal sealed class CredentialsAssertion : IBusinessOperationAssertion<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Model.Credentials is { } credentials
           && new CredentialsSpecification().IsSatisfiedBy(credentials)
           && TokenExpiry.IsValid(credentials.TokenExpiry);

    public string Reason => "validation_error";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
