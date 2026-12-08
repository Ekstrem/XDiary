using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GarminGateway.Application.Garmin;
using GarminGateway.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GarminGateway.IntegrationTests.Api;

/// <summary>BE-178 шаг 4: GET activities, imported и state.job на реальном host/Postgres.</summary>
public sealed class GarminActivitiesApiTests : GarminGatewayApiTestBase
{
    private const string Route = "/api/v1/garmin";

    public GarminActivitiesApiTests(GarminGatewayApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Activities_WhenOwnerHasCandidates_ShouldReturnOnlyOwnWindowTotalAndImported()
    {
        if (Unavailable) return;
        var started = await StartCompletedJobAsync();
        var from = DateOnly.Parse(started.From);
        var to = DateOnly.Parse(started.To);
        var firstId = $"first-{Guid.NewGuid():N}";
        var lastId = $"last-{Guid.NewGuid():N}";
        var outsideId = $"outside-{Guid.NewGuid():N}";
        var foreignId = Guid.NewGuid();
        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IGarminActivityStore>();
            await store.AppendAsync(started.JobId, started.ClientId, new[]
            {
                Activity(firstId, from, "07:15:00", 600),
                Activity(lastId, to, "08:20:00", 300),
                Activity(outsideId, to.AddDays(1), "09:00:00", 60),
            });
            // Тот же внешний id другого владельца не должен попасть в ответ.
            await store.AppendAsync(started.JobId, foreignId, new[] { Activity(firstId, from, "07:15:00", 600) });
        }
        Fixture.Factory.JournalImports.SetImported(started.ClientId, firstId);
        using var owner = Fixture.CreateClient(started.ClientId);

        using var response = await owner.GetAsync($"{Route}/activities");
        await AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = json.RootElement.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, json.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(2, items.Length);
        Assert.Equal(firstId, items[0].GetProperty("activityId").GetString());
        Assert.Equal($"{from:yyyy-MM-dd}T07:15", items[0].GetProperty("start").GetString());
        Assert.Equal($"{from:yyyy-MM-dd}T07:25", items[0].GetProperty("end").GetString());
        Assert.True(items[0].GetProperty("imported").GetBoolean());
        Assert.Equal(lastId, items[1].GetProperty("activityId").GetString());
        Assert.False(items[1].GetProperty("imported").GetBoolean());
        Assert.DoesNotContain(items, x => x.GetProperty("activityId").GetString() == outsideId);

        // Явный фильтр inclusive: from == to оставляет только запись этой даты.
        using var explicitRange = await owner.GetAsync($"{Route}/activities?from={from:yyyy-MM-dd}&to={from:yyyy-MM-dd}");
        await AssertStatusAsync(explicitRange, HttpStatusCode.OK);
        using var filtered = JsonDocument.Parse(await explicitRange.Content.ReadAsStringAsync());
        Assert.Equal(1, filtered.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(firstId, filtered.RootElement.GetProperty("items")[0].GetProperty("activityId").GetString());
    }

    [Fact]
    public async Task Activities_WhenNoJob_ShouldReturnEmpty()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());

        using var response = await client.GetAsync($"{Route}/activities");

        await AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(0, json.RootElement.GetProperty("total").GetInt32());
        Assert.Empty(json.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Activities_WhenFromAfterTo_ShouldReturn400()
    {
        if (Unavailable) return;
        using var client = Fixture.CreateClient(Guid.NewGuid());

        using var response = await client.GetAsync($"{Route}/activities?from=2026-11-08&to=2026-11-01");

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Activities_WhenJournalUnavailable_ShouldReturn502NotImportedFalse()
    {
        if (Unavailable) return;
        var started = await StartCompletedJobAsync();
        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IGarminActivityStore>().AppendAsync(started.JobId, started.ClientId,
                new[] { Activity($"unavailable-{Guid.NewGuid():N}", DateOnly.Parse(started.From), "07:15:00", 600) });
        }
        Fixture.Factory.JournalImports.Error = new HttpRequestException("Journal unavailable");
        using var owner = Fixture.CreateClient(started.ClientId);
        try
        {
            using var response = await owner.GetAsync($"{Route}/activities");

            await AssertStatusAsync(response, HttpStatusCode.BadGateway);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("upstream_unavailable", json.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            Fixture.Factory.JournalImports.Error = null;
        }
    }

    [Fact]
    public async Task State_WhenJobRunning_ShouldIncludeCurrentJob()
    {
        if (Unavailable) return;
        var apiKey = $"state-{Guid.NewGuid():N}";
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Fixture.Garmin.OnActivities = async (key, _, _, _) =>
        {
            if (key == apiKey) await gate.Task;
            return Array.Empty<GarminActivityDto>();
        };
        try
        {
            var clientId = Guid.NewGuid();
            using var owner = Fixture.CreateClient(clientId);
            using (var connect = await owner.PostAsJsonAsync($"{Route}/connect", new
            {
                Credentials = new { ApiKey = apiKey, TokenExpiry = "2999-01-01T00:00:00+00:00" }
            }))
                await AssertStatusAsync(connect, HttpStatusCode.OK);
            using var sync = await owner.PostAsJsonAsync($"{Route}/sync", new { Config = new { Metrics = new[] { "hr" }, WindowDays = 7 } });
            await AssertStatusAsync(sync, HttpStatusCode.OK);
            using var syncJson = JsonDocument.Parse(await sync.Content.ReadAsStringAsync());
            var jobId = syncJson.RootElement.GetProperty("jobId").GetGuid();
            Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.JobAsync(jobId))?.Status == "running"));

            using var state = await owner.GetAsync($"{Route}/state");
            await AssertStatusAsync(state, HttpStatusCode.OK);
            using var stateJson = JsonDocument.Parse(await state.Content.ReadAsStringAsync());
            Assert.Equal(jobId, stateJson.RootElement.GetProperty("job").GetProperty("jobId").GetGuid());
            Assert.Equal("running", stateJson.RootElement.GetProperty("job").GetProperty("status").GetString());
        }
        finally
        {
            gate.TrySetResult();
            Fixture.Garmin.OnActivities = null;
        }
    }

    [Fact]
    public void OpenApi_Activities_WhenPublished_ShouldLinkSchemaAndDocumentParametersAndErrors()
    {
        var directory = new DirectoryInfo(GarminGatewayWebApplicationFactory.ResolveApiContentRoot());
        for (var i = 0; i < 4; i++) directory = directory.Parent!;
        var path = Path.Combine(directory.FullName, "openapi", "garmin-gateway.json");
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var get = json.RootElement.GetProperty("paths").GetProperty("/api/v1/garmin/activities").GetProperty("get");

        Assert.Equal("#/components/schemas/Activities",
            get.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        var parameters = get.GetProperty("parameters").EnumerateArray().ToArray();
        foreach (var name in new[] { "from", "to" })
        {
            var parameter = parameters.Single(x => x.GetProperty("name").GetString() == name);
            Assert.Equal("query", parameter.GetProperty("in").GetString());
            Assert.False(parameter.GetProperty("required").GetBoolean());
            Assert.Equal("date", parameter.GetProperty("schema").GetProperty("format").GetString());
        }
        Assert.True(get.GetProperty("responses").TryGetProperty("400", out _));
        Assert.True(get.GetProperty("responses").TryGetProperty("502", out _));
        var schema = json.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("Activities");
        Assert.Contains("total", schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal("integer", schema.GetProperty("properties").GetProperty("total").GetProperty("type").GetString());
    }

    private async Task<(Guid ClientId, Guid JobId, string From, string To)> StartCompletedJobAsync()
    {
        Fixture.Garmin.OnActivities = null;
        Fixture.Factory.JournalImports.Error = null;
        var clientId = Guid.NewGuid();
        using var client = Fixture.CreateClient(clientId);
        using (var connect = await client.PostAsJsonAsync($"{Route}/connect", new
        {
            Credentials = new { ApiKey = $"activities-{Guid.NewGuid():N}", TokenExpiry = "2999-01-01T00:00:00+00:00" }
        }))
            await AssertStatusAsync(connect, HttpStatusCode.OK);
        using var sync = await client.PostAsJsonAsync($"{Route}/sync", new { Config = new { Metrics = new[] { "hr" }, WindowDays = 7 } });
        await AssertStatusAsync(sync, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await sync.Content.ReadAsStringAsync());
        var jobId = json.RootElement.GetProperty("jobId").GetGuid();
        var from = json.RootElement.GetProperty("from").GetString()!;
        var to = json.RootElement.GetProperty("to").GetString()!;
        Assert.True(await Fixture.WaitForAsync(async () => (await Fixture.JobAsync(jobId))?.Status == "done", 20000));
        return (clientId, jobId, from, to);
    }

    private static GarminActivityDto Activity(string id, DateOnly date, string time, int duration) => new()
    {
        ActivityId = id,
        Name = "Morning",
        Type = "running",
        StartTimeLocal = $"{date:yyyy-MM-dd} {time}",
        DurationSeconds = duration,
    };
}
