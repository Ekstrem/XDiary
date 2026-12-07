namespace Portability.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Portability.Domain.Abstraction;
using Portability.Domain.Implementation;
using Portability.InternalContracts;

public static class PortabilityProjection
{
    public static void ApplyVos(CsvDocumentReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is ICsvDocumentRoot root) m.Headers = root.Headers;
        if (vos.TryGetValue("Rows", out var rw) && rw is StringListValueObject rv) m.Rows = rv.Value;
        if (vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv) m.ClientId = cv.Value;
    }
}
