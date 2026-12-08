using System.Runtime.CompilerServices;

// BE-178: integration-тесты проверяют replay агрегата из Event Store напрямую (GarminGatewayEventReplay.Apply) —
// тот же паттерн, что InternalsVisibleTo в Domain и в Journal.Storage.
[assembly: InternalsVisibleTo("GarminGateway.IntegrationTests")]
[assembly: InternalsVisibleTo("GarminGateway.Api")]
