namespace Journal.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Journal.Domain;
using Journal.Domain.Abstraction;

/// <summary>
/// startedAt обязан быть ISO 8601. Чистый <c>WhenIsoParser</c> нормализует валидное значение;
/// невалидное оставляет default в кандидате. Спецификация stateless и не выполняет I/O.
/// </summary>
internal sealed class WhenIsoValidAssertion : IBusinessOperationAssertion<IJournal, IJournalAnemicModel>
{
    public bool IsSatisfiedBy(BusinessOperationData<IJournal, IJournalAnemicModel> obj)
        => obj.Model.Root.StartedAt != default;

    public string Reason => "startedAt должен быть датой в формате ISO 8601.";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
