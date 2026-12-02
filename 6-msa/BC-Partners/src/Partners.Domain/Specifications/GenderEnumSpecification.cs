namespace Partners.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Partners.Domain;
using Partners.Domain.Abstraction;
internal sealed class GenderEnumSpecification : IBusinessOperationAssertion<IPartners, IPartnerAnemicModel>
{
    public string Normalize(string gender) => (gender ?? "").Trim().ToLowerInvariant();
    public bool IsSatisfiedBy(string gender) => Normalize(gender) is "male" or "female";
    public bool IsSatisfiedBy(BusinessOperationData<IPartners, IPartnerAnemicModel> obj) => IsSatisfiedBy(obj.Model.Gender);
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    public string Reason => "РџРѕР» РґРѕР»Р¶РµРЅ Р±С‹С‚СЊ male|female.";
}