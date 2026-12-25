using GarminGateway.Application.Garmin;

namespace GarminGateway.IntegrationTests.Infrastructure;

/// <summary>Контролируемый Garmin для integration-хоста; по умолчанию возвращает пустую страницу, сети нет.</summary>
public sealed class FakeGarminPersonalApiClient : IGarminPersonalApiClient
{
    private readonly object _gate = new();
    private readonly List<(string ApiKey, DateOnly From, DateOnly To)> _calls = new();

    public Func<string, DateOnly, DateOnly, CancellationToken, Task<IReadOnlyList<GarminActivityDto>>>? OnActivities { get; set; }

    public IReadOnlyList<(string ApiKey, DateOnly From, DateOnly To)> Calls
    {
        get { lock (_gate) return _calls.ToArray(); }
    }

    public Task<string> GetTokenAsync(string apiKey, CancellationToken ct = default) => Task.FromResult("fake-token");

    public Task<IReadOnlyList<GarminActivityDto>> GetActivitiesAsync(string apiKey, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        lock (_gate) _calls.Add((apiKey, from, to));
        return OnActivities?.Invoke(apiKey, from, to, ct)
            ?? Task.FromResult<IReadOnlyList<GarminActivityDto>>(Array.Empty<GarminActivityDto>());
    }
}
