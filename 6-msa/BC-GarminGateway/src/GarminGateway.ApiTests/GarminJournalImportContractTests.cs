using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using XDiary.Tests.E2E;
using Xunit;

namespace GarminGateway.ApiTests;

/// <summary>BE-178 шаг 4: consumer-driven GarminGateway → Journal на dev, новый XDiary client на прогон.</summary>
public sealed class GarminJournalImportContractTests
{
    [GarminApiFact]
    public async Task Import_WhenGarminCandidateAddedToJournal_ShouldFlipImported()
    {
        using var client = E2EInfra.Client();
        var session = await E2EInfra.LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        var apiKey = Environment.GetEnvironmentVariable("XDIARY_E2E_GARMIN_KEY")!;

        using var connect = await client.PostAsJsonAsync("api/v1/garmin/connect", new
        {
            Credentials = new { ApiKey = apiKey, TokenExpiry = "2999-01-01T00:00:00+00:00" }
        });
        Assert.Equal(HttpStatusCode.OK, connect.StatusCode);
        using var sync = await client.PostAsJsonAsync("api/v1/garmin/sync", new { Config = new { Metrics = new[] { "hr" } } });
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        using var syncJson = JsonDocument.Parse(await sync.Content.ReadAsStringAsync());
        var jobId = syncJson.RootElement.GetProperty("jobId").GetGuid();
        await WaitForJobAsync(client, jobId);

        using var beforeResponse = await client.GetAsync("api/v1/garmin/activities");
        Assert.Equal(HttpStatusCode.OK, beforeResponse.StatusCode);
        using var beforeJson = JsonDocument.Parse(await beforeResponse.Content.ReadAsStringAsync());
        var candidate = beforeJson.RootElement.GetProperty("items").EnumerateArray().FirstOrDefault();
        Assert.True(candidate.ValueKind == JsonValueKind.Object, "На Garmin-аккаунте dev нет ни одного занятия-кандидата.");
        var activityId = candidate.GetProperty("activityId").GetString()!;
        Assert.False(candidate.GetProperty("imported").GetBoolean());
        var startedAt = candidate.GetProperty("start").GetString()!;
        var end = candidate.GetProperty("end").GetString()!;
        var durationMin = Math.Max(1, (int)Math.Round((DateTime.Parse(end) - DateTime.Parse(startedAt)).TotalMinutes));

        using var imported = await client.PostAsJsonAsync("api/v1/journal/records/from-garmin", new
        {
            StartedAt = startedAt,
            DurationMin = durationMin,
            GarminId = activityId,
        });
        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            using var after = await client.GetAsync("api/v1/garmin/activities");
            Assert.Equal(HttpStatusCode.OK, after.StatusCode);
            using var json = JsonDocument.Parse(await after.Content.ReadAsStringAsync());
            var item = json.RootElement.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("activityId").GetString() == activityId);
            if (item.GetProperty("imported").GetBoolean()) return;
            await Task.Delay(500);
        }
        throw new InvalidOperationException("imported не стал true после from-garmin за 30 с.");
    }

    private static async Task WaitForJobAsync(HttpClient client, Guid jobId)
    {
        var deadline = DateTime.UtcNow.AddMinutes(10);
        while (DateTime.UtcNow < deadline)
        {
            using var response = await client.GetAsync("api/v1/garmin/state");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var job = json.RootElement.GetProperty("job");
            if (job.GetProperty("jobId").GetGuid() == jobId)
            {
                var status = job.GetProperty("status").GetString();
                if (status == "done") return;
                if (status == "failed")
                    throw new InvalidOperationException($"Garmin SyncJob failed: {job.GetProperty("error").GetString()}");
            }
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        throw new TimeoutException("Garmin SyncJob не завершился за 10 минут.");
    }
}
