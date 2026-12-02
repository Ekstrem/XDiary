namespace DailyMetrics.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DailyMetrics.Domain;
using DailyMetrics.Domain.Abstraction;

/// <summary>RestingHr в новом состоянии неотрицателен.</summary>
internal sealed class RestingHrNonNegativeAssertion : IBusinessOperationAssertion<IDailyMetrics, IDailyMetricsAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IDailyMetrics, IDailyMetricsAnemicModel> obj)
        => new NonNegativeSpecification().IsSatisfiedBy(obj.Model.RestingHr);

    public string Reason => new NonNegativeSpecification().Reason;

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
