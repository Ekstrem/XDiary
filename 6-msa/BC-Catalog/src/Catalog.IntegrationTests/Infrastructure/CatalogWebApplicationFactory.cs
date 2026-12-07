using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Catalog.IntegrationTests.Infrastructure;

/// <summary>Реальный Catalog API host с одноразовой БД и настоящей JWT-аутентификацией.</summary>
public sealed class CatalogWebApplicationFactory : WebApplicationFactory<Program>
{
    public static string SigningKeyBase64 { get; } = Convert.ToBase64String(new byte[32]);
    public const string Issuer = "xdiary";

    private readonly Dictionary<string, string?> _previousEnvironment = new(StringComparer.Ordinal);

    public CatalogWebApplicationFactory(string databaseName)
    {
        DatabaseName = databaseName;
        ConnectionString = CatalogTestDatabase.ConnectionStringFor(databaseName);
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
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(CatalogWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Catalog.Api");
            if (File.Exists(Path.Combine(candidate, "Catalog.Api.csproj"))) return candidate;
        }

        throw new DirectoryNotFoundException("Content root Catalog.Api не найден от сборки Catalog.IntegrationTests.");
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
