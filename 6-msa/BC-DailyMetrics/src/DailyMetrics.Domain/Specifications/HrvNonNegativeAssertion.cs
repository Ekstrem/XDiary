namespace DailyMetrics.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DailyMetrics.Domain;
using DailyMetrics.Domain.Abstraction;

/// <summary>Hrv в новом состоянии неотрицателен.</summary>
internal sealed class HrvNonNegativeAssertion : IBusinessOperationAssertion<IDailyMetrics, IDailyMetricsAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IDailyMetrics, IDailyMetricsAnemicModel> obj)
        => new NonNegativeSpecification().IsSatisfiedBy(obj.Model.Hrv);

    public string Reason => new NonNegativeSpecification().Reason;

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
