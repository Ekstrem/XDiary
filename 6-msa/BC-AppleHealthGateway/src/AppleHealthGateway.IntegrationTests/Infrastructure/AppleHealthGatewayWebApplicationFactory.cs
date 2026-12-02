using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AppleHealthGateway.IntegrationTests.Infrastructure;

/// <summary>Self-hosted Apple Health API: одноразовый Postgres и настоящая JWT-валидация.</summary>
public sealed class AppleHealthGatewayWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string SigningKeyBase64 = "eGRpYXJ5LWRldi1zaWduaW5nLWtleS1taW5pbXVtLTMyLWJ5dGVzLTIwMjY=";
    public const string Issuer = "xdiary";
    private readonly Dictionary<string, string?> _previousEnvironment = new(StringComparer.Ordinal);

    public AppleHealthGatewayWebApplicationFactory(string databaseName)
    {
        DatabaseName = databaseName;
        ConnectionString = AppleHealthGatewayTestDatabase.ConnectionStringFor(databaseName);
        SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironmentVariable("ConnectionStrings__CommandDb", ConnectionString);
        SetEnvironmentVariable("ConnectionStrings__ReadDb", ConnectionString);
        SetEnvironmentVariable("Jwt__Issuer", Issuer);
        SetEnvironmentVariable("Jwt__SigningKey", SigningKeyBase64);
        SetEnvironmentVariable("Logging__LogLevel__Default", "Critical");
        SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", "None");
    }

    public string DatabaseName { get; }
    public string ConnectionString { get; }

    public async Task ShutdownAsync()
    {
        await DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        foreach (var pair in _previousEnvironment) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        _previousEnvironment.Clear();
    }

    public static string ResolveApiContentRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(AppleHealthGatewayWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "AppleHealthGateway.Api");
            if (File.Exists(Path.Combine(candidate, "AppleHealthGateway.Api.csproj"))) return candidate;
        }
        throw new DirectoryNotFoundException("Content root AppleHealthGateway.Api не найден от сборки IntegrationTests.");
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
