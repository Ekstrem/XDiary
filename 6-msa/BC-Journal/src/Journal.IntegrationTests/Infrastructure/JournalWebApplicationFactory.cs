using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Journal.IntegrationTests.Infrastructure;

/// <summary>Тестовый хост Journal: CommandDb/ReadDb в одноразовой БД, test-auth вместо JWT.</summary>
public sealed class JournalWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _previousEnvironment = new(StringComparer.Ordinal);

    public JournalWebApplicationFactory(string databaseName)
    {
        DatabaseName = databaseName;
        ConnectionString = JournalTestDatabase.ConnectionStringFor(databaseName);
        SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironmentVariable("JOURNAL_TESTS", "true");
        SetEnvironmentVariable("ConnectionStrings__CommandDb", ConnectionString);
        SetEnvironmentVariable("ConnectionStrings__ReadDb", ConnectionString);
        SetEnvironmentVariable("Jwt__Issuer", "xdiary");
        SetEnvironmentVariable("Jwt__SigningKey", new string('k', 64));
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
    }

    /// <summary>
    /// Абсолютный content root проекта <c>Journal.Api</c>, вычисленный ОТ СБОРКИ ТЕСТОВ.
    /// Не ищет .sln вверх по дереву — единственная зависимость: тесты и Api лежат в одном <c>src/</c>.
    /// </summary>
    public static string ResolveApiContentRoot()
    {
        // Идём вверх от каталога сборки тестов, пока не найдём каталог, где лежит Journal.Api.csproj.
        // Не привязываемся к числу уровней: при обычной сборке это bin/Release/net8.0/, но OutDir может
        // быть и другим (например -p:OutDir=bin/Release8/) — подсчёт «4 уровня» тогда молча даст неверный путь.
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(JournalWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Journal.Api");
            if (File.Exists(Path.Combine(candidate, "Journal.Api.csproj")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            $"Content root Journal.Api не найден: поднимались на 8 уровней от сборки тестов " +
            $"({typeof(JournalWebApplicationFactory).Assembly.Location}) и не встретили каталог Journal.Api/Journal.Api.csproj. " +
            "Тесты и Journal.Api должны лежать в одном каталоге src/.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // BE-157 (@DR 2026-11-29 09:43): content root задаём ЯВНО, абсолютным путём от сборки тестов.
        // По умолчанию WebApplicationFactory ищет {Context}.sln вверх — скрытая зависимость от формы дерева:
        // на другой машине (сторонняя генерация, другой способ сборки) падает DirectoryNotFoundException.
        // UseSolutionRelativeContentRoot не подходит: он сам ищет .sln и зависимость сохраняет.
        builder.UseContentRoot(ResolveApiContentRoot());
        builder.UseSetting("Logging:LogLevel:Default", "None");
        builder.UseSetting("Logging:EventLog:LogLevel:Default", "None");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { }));
    }

    private void SetEnvironmentVariable(string name, string value)
    {
        _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }
}
