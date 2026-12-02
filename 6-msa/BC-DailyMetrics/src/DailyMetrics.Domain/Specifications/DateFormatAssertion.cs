namespace DailyMetrics.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using DailyMetrics.Domain;
using DailyMetrics.Domain.Abstraction;

/// <summary>Дата нового состояния имеет формат YYYY-MM-DD.</summary>
internal sealed class DateFormatAssertion : IBusinessOperationAssertion<IDailyMetrics, IDailyMetricsAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IDailyMetrics, IDailyMetricsAnemicModel> obj)
        => obj.Model.Root is not null && new DateFormatSpecification().IsSatisfiedBy(obj.Model.Root.Date);

    public string Reason => new DateFormatSpecification().Reason;

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
