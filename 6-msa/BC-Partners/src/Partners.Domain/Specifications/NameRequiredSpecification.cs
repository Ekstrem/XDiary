namespace Partners.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Partners.Domain;
using Partners.Domain.Abstraction;
internal sealed class NameRequiredSpecification : IBusinessOperationAssertion<IPartners, IPartnerAnemicModel>
{
    public bool IsSatisfiedBy(IPartnerAnemicModel model) => !string.IsNullOrWhiteSpace(model.Root.Name);
    public bool IsSatisfiedBy(BusinessOperationData<IPartners, IPartnerAnemicModel> obj) => IsSatisfiedBy(obj.Model);
    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    public string Reason => "РРјСЏ РїР°СЂС‚РЅС‘СЂР° РѕР±СЏР·Р°С‚РµР»СЊРЅРѕ.";
}