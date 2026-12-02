using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;
using XDiary.Contracts;

namespace SomaticSeries.IntegrationTests.Infrastructure;

/// <summary>Self-hosted SomaticSeries с одноразовой БД и настоящей JWT-валидацией.</summary>
public sealed class SomaticSeriesWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string Issuer = "xdiary";
    private readonly Dictionary<string, string?> _previousEnvironment = new(StringComparer.Ordinal);

    public SomaticSeriesWebApplicationFactory(string databaseName)
    {
        DatabaseName = databaseName;
        ConnectionString = SomaticSeriesTestDatabase.ConnectionStringFor(databaseName);
        SigningKey = Convert.ToBase64String(JwtSigningKey.Resolve(null, isDevelopment: true));
        SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironmentVariable("ConnectionStrings__CommandDb", ConnectionString);
        SetEnvironmentVariable("ConnectionStrings__ReadDb", ConnectionString);
        SetEnvironmentVariable("Jwt__Issuer", Issuer);
        SetEnvironmentVariable("Jwt__SigningKey", SigningKey);
        SetEnvironmentVariable("Services__Analytics", "http://127.0.0.1:1");
        SetEnvironmentVariable("Logging__LogLevel__Default", "Critical");
        SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", "None");
    }

    public string DatabaseName { get; }
    public string ConnectionString { get; }
    public string SigningKey { get; }

    public async Task ShutdownAsync()
    {
        await DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        foreach (var pair in _previousEnvironment) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        _previousEnvironment.Clear();
    }

    public static string ResolveApiContentRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(SomaticSeriesWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "SomaticSeries.Api");
            if (File.Exists(Path.Combine(candidate, "SomaticSeries.Api.csproj"))) return candidate;
        }

        throw new DirectoryNotFoundException(
            $"Content root SomaticSeries.Api не найден от {typeof(SomaticSeriesWebApplicationFactory).Assembly.Location}; " +
            "тесты и SomaticSeries.Api должны лежать в одном src/.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(ResolveApiContentRoot());
        builder.UseSetting("Logging:LogLevel:Default", "None");
        builder.UseSetting("Logging:EventLog:LogLevel:Default", "None");
        builder.ConfigureLogging(logging => logging.ClearProviders());
    }

    private void SetEnvironmentVariable(string name, string value)
    {
        _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }
}
