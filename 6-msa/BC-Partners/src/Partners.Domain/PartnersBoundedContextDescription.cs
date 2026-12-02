using DigiTFactory.Libraries.SeedWorks.Definition;

namespace Partners.Domain;

/// <summary>Описание ограниченного контекста партнёров.</summary>
public class PartnersBoundedContextDescription : IBoundedContextDescription
{
    public string ContextName => "Partners";
    public int MicroserviceVersion => 1;
}
