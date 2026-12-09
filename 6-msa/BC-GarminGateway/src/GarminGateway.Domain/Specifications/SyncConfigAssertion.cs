namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>Конфигурация существует; WindowDays не проверяется: окно вычисляет сервер (BE-178).</summary>
internal sealed class SyncConfigAssertion : IBusinessOperationAssertion<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Model.SyncConfig is not null;

    public string Reason => "validation_error";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
