using System.Net;
using System.Reflection;
using System.Text.Json;
using Journal.IntegrationTests.Infrastructure;
using Xunit;

namespace Journal.IntegrationTests.Api;

/// <summary>
/// ADR-035 (BE-163): <c>GET /version</c> отдаёт {version, commit, builtAt, digest} анонимно, как /health.
/// Версия — из сборки самого сервиса (<c>typeof(Program).Assembly</c>), а не тестового хоста: под
/// WebApplicationFactory entry-сборка — тестовый проект, поэтому helper принимает сборку явно.
/// </summary>
public sealed class VersionEndpointTests : JournalApiTestBase
{
    public VersionEndpointTests(JournalApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Version_When_Anonymous_Should_ReturnServiceBuildInfo()
    {
        if (Unavailable) return;
        var c = Fixture.CreateClient();

        var resp = await c.SendAnonymousAsync(HttpMethod.Get, "/version");
        resp.Ensure(HttpStatusCode.OK);

        using var doc = JsonDocument.Parse(resp.Body);
        var root = doc.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);

        var service = typeof(Program).Assembly;

        // Версия — из AssemblyInformationalVersion сборки Journal.Api: «1.0.0» или «1.0.0+<sha>».
        var informational = service.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var plus = informational.IndexOf('+');
        var expectedVersion = plus > 0 ? informational[..plus] : informational;
        Assert.Equal(expectedVersion, root.GetProperty("version").GetString());

        // builtAt — AssemblyMetadata("buildTimestamp") из 6-msa/Directory.Build.props.
        var expectedBuiltAt = service.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(m => m.Key == "buildTimestamp")?.Value;
        Assert.False(string.IsNullOrWhiteSpace(expectedBuiltAt));
        Assert.Equal(expectedBuiltAt, root.GetProperty("builtAt").GetString());

        // commit — суффикс после «+» (сборка с SourceRevisionId); иначе null. digest — env IMAGE_DIGEST (в тестах нет) → null.
        var expectedCommit = plus > 0 ? informational[(plus + 1)..] : null;
        Assert.Equal(expectedCommit, root.GetProperty("commit").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("digest").ValueKind);
    }
}
