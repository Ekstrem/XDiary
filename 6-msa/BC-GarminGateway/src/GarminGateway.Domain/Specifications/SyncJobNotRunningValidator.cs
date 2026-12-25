namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>BE-178: новый Sync нельзя запускать, пока предыдущий job клиента ещё выполняется.</summary>
internal sealed class SyncJobNotRunningValidator : IBusinessOperationValidator<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Aggregate.CurrentJob is not { Status: "running" };

    public string Reason => "job_running";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
