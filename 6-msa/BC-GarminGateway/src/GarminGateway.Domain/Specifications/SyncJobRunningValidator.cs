namespace GarminGateway.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;

/// <summary>BE-178: Complete/Fail принимаются только для активного job с тем же идентификатором.</summary>
internal sealed class SyncJobRunningValidator : IBusinessOperationValidator<IGarminGateway, IGarminGatewayAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IGarminGateway, IGarminGatewayAnemicModel> obj)
        => obj.Aggregate.CurrentJob is { Status: "running" } current
           && obj.Model.CurrentJob is not null
           && current.JobId == obj.Model.CurrentJob.JobId;

    public string Reason => "job_not_running";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
