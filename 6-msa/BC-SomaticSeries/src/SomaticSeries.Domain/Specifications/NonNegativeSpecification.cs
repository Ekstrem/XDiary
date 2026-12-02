namespace SomaticSeries.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using SomaticSeries.Domain;
using SomaticSeries.Domain.Abstraction;

internal sealed class NonNegativeSpecification : IBusinessOperationAssertion<ISomaticSeries, ISomaticSeriesAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<ISomaticSeries, ISomaticSeriesAnemicModel> obj)
        => obj.Model.Hr >= 0 && obj.Model.BodyBattery >= 0;

    public string Reason => "hr и body_battery должны быть >= 0.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
