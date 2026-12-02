namespace Client.Domain.Specifications;
using DigiTFactory.Libraries.SeedWorks.Invariants;
using DigiTFactory.Libraries.SeedWorks.Result;
using Client.Domain;
using Client.Domain.Abstraction;
public sealed class PhoneRequiredSpecification : IBusinessOperationAssertion<IClients, IClientAnemicModel>
{
    public bool IsSatisfiedBy(IClientAnemicModel model) => IsSatisfiedByPhone(model.Root.Phone);
    public bool IsSatisfiedBy(BusinessOperationData<IClients, IClientAnemicModel> obj) => IsSatisfiedBy(obj.Model);

    /// <summary>BE-149/QG-213: проверка входа без сборки доменной модели в хендлере.</summary>
    public static bool IsSatisfiedByPhone(string? phone) => !string.IsNullOrWhiteSpace(phone);

    public DomainOperationResultEnum DomainResult => DomainOperationResultEnum.Exception;
    public string Reason => "Номер телефона обязателен.";
}