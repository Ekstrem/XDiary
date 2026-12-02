namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Новая конфигурация синхронизации существует и имеет положительное окно.</summary>
internal sealed class SyncConfigAssertion : IBusinessOperationAssertion<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Model.SyncConfig is not null && obj.Model.SyncConfig.WindowDays > 0;

    public string Reason => "validation_error";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
