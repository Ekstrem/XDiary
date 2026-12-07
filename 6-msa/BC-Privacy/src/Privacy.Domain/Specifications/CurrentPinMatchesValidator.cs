namespace Privacy.Domain.Specifications;

using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Privacy.Domain;
using Privacy.Domain.Abstraction;
using Privacy.Domain.Security;

/// <summary>Input-aware command validator: сравнивает immutable VO-вход с PBKDF2-хешем исходного агрегата.</summary>
public sealed class CurrentPinMatchesValidator : IBusinessOperationValidator<IPrivacy, IPinCredentialAnemicModel>
{
    private readonly CurrentPinCandidate? _candidate;

    public CurrentPinMatchesValidator(CurrentPinCandidate? candidate) => _candidate = candidate;

    public bool IsSatisfiedBy(BusinessOperationData<IPrivacy, IPinCredentialAnemicModel> data)
    {
        if (_candidate is null) return true; // отсутствие входа — не новый запрет; API передаёт candidate всегда.
        var root = data.Aggregate.Root;
        if (root is null || string.IsNullOrEmpty(root.Hash)) return true;
        return !string.IsNullOrWhiteSpace(_candidate.Value)
            && PinHasher.Verify(_candidate.Value, root.Salt, root.Hash, root.Iterations);
    }

    public string Reason => "Текущий PIN неверен";

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
}
