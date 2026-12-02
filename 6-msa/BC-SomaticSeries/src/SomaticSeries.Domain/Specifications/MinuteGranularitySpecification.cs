namespace SomaticSeries.Domain.Specifications;

using System.Text.RegularExpressions;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using SomaticSeries.Domain;
using SomaticSeries.Domain.Abstraction;

internal sealed class MinuteGranularitySpecification : IBusinessOperationAssertion<ISomaticSeries, ISomaticSeriesAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<ISomaticSeries, ISomaticSeriesAnemicModel> obj)
        => Regex.IsMatch(obj.Model.Root.T, @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$");

    public string Reason => "t должен быть 'YYYY-MM-DDTHH:mm'.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
