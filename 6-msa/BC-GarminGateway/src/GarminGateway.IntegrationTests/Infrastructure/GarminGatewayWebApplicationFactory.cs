using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using GarminGateway.Application.Garmin;
using Npgsql;

namespace GarminGateway.IntegrationTests.Infrastructure;

/// <summary>Self-hosted Garmin API: одноразовый Postgres и настоящая JWT-валидация.</summary>
public sealed class GarminGatewayWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string SigningKeyBase64 = "eGRpYXJ5LWRldi1zaWduaW5nLWtleS1taW5pbXVtLTMyLWJ5dGVzLTIwMjY=";
    public const string Issuer = "xdiary";
    private readonly Dictionary<string, string?> _previousEnvironment = new(StringComparer.Ordinal);

    public GarminGatewayWebApplicationFactory(string databaseName)
    {
        DatabaseName = databaseName;
        ConnectionString = GarminGatewayTestDatabase.ConnectionStringFor(databaseName);
        SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironmentVariable("ConnectionStrings__CommandDb", ConnectionString);
        SetEnvironmentVariable("ConnectionStrings__ReadDb", ConnectionString);
        SetEnvironmentVariable("Jwt__Issuer", Issuer);
        SetEnvironmentVariable("Jwt__SigningKey", SigningKeyBase64);
        SetEnvironmentVariable("Logging__LogLevel__Default", "Critical");
        SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", "None");
        // Runner в тестах не ждёт производственные 1,5 с и никогда не ходит в реальный Garmin.
        SetEnvironmentVariable("GarminSync__ChunkPauseMilliseconds", "0");
    }

    public string DatabaseName { get; }
    public string ConnectionString { get; }
    public FakeGarminPersonalApiClient Garmin { get; } = new();
    public FakeGarminJournalImportReader JournalImports { get; } = new();

    public async Task ShutdownAsync()
    {
        await DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        foreach (var pair in _previousEnvironment) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        _previousEnvironment.Clear();
    }

    public static string ResolveApiContentRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(GarminGatewayWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "GarminGateway.Api");
            if (File.Exists(Path.Combine(candidate, "GarminGateway.Api.csproj"))) return candidate;
        }
        throw new DirectoryNotFoundException("Content root GarminGateway.Api не найден от сборки IntegrationTests.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(ResolveApiContentRoot());
        builder.UseSetting("Logging:LogLevel:Default", "None");
        builder.UseSetting("Logging:EventLog:LogLevel:Default", "None");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IGarminPersonalApiClient>();
            services.AddSingleton<IGarminPersonalApiClient>(Garmin);
            services.RemoveAll<IGarminJournalImportReader>();
            services.AddSingleton<IGarminJournalImportReader>(JournalImports);
        });
    }

    private void SetEnvironmentVariable(string name, string value)
    {
        _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }
}
