using System.Reflection;

namespace XDiary.Contracts.Versioning;

/// <summary>
/// ADR-035 (единая SemVer релиза: контракт = API = сервис; digest — идентичность): что отдаёт <c>GET /version</c>.
/// <list type="bullet">
/// <item><c>Version</c> — из <c>AssemblyInformationalVersion</c> (форма <c>1.0.0+&lt;sha&gt;</c>): <c>&lt;Version&gt;</c> csproj сервиса;</item>
/// <item><c>Commit</c> — суффикс после <c>+</c> (SourceLink / <c>-p:SourceRevisionId=</c> в Docker-сборке); <see langword="null"/>, если сборка без sha;</item>
/// <item><c>BuiltAt</c> — <c>AssemblyMetadata("buildTimestamp")</c> из <c>6-msa/Directory.Build.props</c>;</item>
/// <item><c>Digest</c> — из env <c>IMAGE_DIGEST</c> (деплой подаёт из lock); в образ не запекается: digest образа возникает только после push (круг) — ADR-035 §3.</item>
/// </list>
/// </summary>
public sealed record BuildInfo(string Version, string? Commit, string? BuiltAt, string? Digest)
{
    public const string DigestEnvironmentVariable = "IMAGE_DIGEST";
    private const string BuildTimestampMetadataKey = "buildTimestamp";

    public static BuildInfo Read(Assembly? assembly)
    {
        var version = "0.0.0";
        string? commit = null;
        var informational = assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+');
            if (plus > 0)
            {
                version = informational[..plus];
                commit = informational[(plus + 1)..];
            }
            else
            {
                version = informational;
            }
        }

        string? builtAt = null;
        foreach (var meta in assembly?.GetCustomAttributes<AssemblyMetadataAttribute>() ?? Enumerable.Empty<AssemblyMetadataAttribute>())
        {
            if (string.Equals(meta.Key, BuildTimestampMetadataKey, StringComparison.OrdinalIgnoreCase))
            {
                builtAt = meta.Value;
                break;
            }
        }

        var digest = Environment.GetEnvironmentVariable(DigestEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(digest)) digest = null;

        return new BuildInfo(version, string.IsNullOrWhiteSpace(commit) ? null : commit, string.IsNullOrWhiteSpace(builtAt) ? null : builtAt, digest);
    }
}
