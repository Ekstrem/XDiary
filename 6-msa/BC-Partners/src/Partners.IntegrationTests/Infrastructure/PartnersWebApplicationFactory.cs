using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Partners.IntegrationTests.Infrastructure;

/// <summary>
/// Тестовый хост Partners (BE-157 + BE-158 часть B): CommandDb/ReadDb в одноразовой БД, реальные JWT.
/// Конфигурация — ТОЛЬКО через переменные окружения (с сохранением/восстановлением), не через
/// <c>WithWebHostBuilder.ConfigureAppConfiguration(AddInMemoryCollection)</c>.
/// Причина (BE-158, замер 2026-11-29): in-memory источник из <see cref="WebApplicationFactory{TProgram}.WithWebHostBuilder"/>
/// попадает в <c>IConfiguration</c> хоста только ПОСЛЕ того, как <c>Program.Main</c> уже прочитал конфигурацию
/// для «жадных» регистраций (<c>AddReadStorePostgres(…GetConnectionString("ReadDb")…)</c>) — хост получал
/// вполовину тестовую, вполовину dev-конфигурацию (ReadDbContext шёл в appsettings-базу, остальные — в тестовую).
/// Переменные окружения видны с <c>WebApplication.CreateBuilder</c> и одинаковы для всех чтений.
/// Провайдеры логирования очищаются: на Windows <c>CreateBuilder</c> по умолчанию добавляет EventLog-провайдер,
/// и в ограниченном окружении (отказ в записи в журнал) любой warn+ становится AggregateException внутри конвейера.
/// </summary>
public sealed class PartnersWebApplicationFactory : WebApplicationFactory<Program>
{
    /// <summary>Dev-ключ подписи (тот же фолбэк, что <c>JwtSigningKey.Resolve(null, isDevelopment: true)</c>).</summary>
    public const string SigningKeyBase64 = "eGRpYXJ5LWRldi1zaWduaW5nLWtleS1taW5pbXVtLTMyLWJ5dGVzLTIwMjY=";
    public const string Issuer = "xdiary";

    private readonly Dictionary<string, string?> _previousEnvironment = new(StringComparer.Ordinal);

    public PartnersWebApplicationFactory(string databaseName)
    {
        DatabaseName = databaseName;
        ConnectionString = PartnersTestDatabase.ConnectionStringFor(databaseName);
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

    /// <summary>Останавливает хост и возвращает переменные окружения процесса в исходное состояние.</summary>
    public async Task ShutdownAsync()
    {
        await DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        foreach (var pair in _previousEnvironment) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        _previousEnvironment.Clear();
    }

    /// <summary>
    /// Абсолютный content root проекта <c>Partners.Api</c>, вычисленный ОТ СБОРКИ ТЕСТОВ (BE-157, @DR 2026-11-29 09:43).
    /// По умолчанию <see cref="WebApplicationFactory{TProgram}"/> ищет {Context}.sln вверх от тестовой сборки —
    /// скрытая зависимость от формы дерева: на другой машине падает DirectoryNotFoundException, хотя код корректен.
    /// </summary>
    public static string ResolveApiContentRoot()
    {
        // Идём вверх от каталога сборки тестов, пока не найдём каталог, где лежит Partners.Api.csproj.
        // Не привязываемся к числу уровней: OutDir сборки может отличаться от bin/Release/net8.0/.
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(PartnersWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Partners.Api");
            if (File.Exists(Path.Combine(candidate, "Partners.Api.csproj")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            $"Content root Partners.Api не найден: поднимались на 8 уровней от сборки тестов " +
            $"({typeof(PartnersWebApplicationFactory).Assembly.Location}) и не встретили каталог Partners.Api/Partners.Api.csproj. " +
            "Тесты и Partners.Api должны лежать в одном каталоге src/.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSolutionRelativeContentRoot не подходит: он сам ищет .sln и зависимость сохраняет.
        builder.UseContentRoot(ResolveApiContentRoot());
        builder.UseSetting("Logging:LogLevel:Default", "None");
        builder.UseSetting("Logging:EventLog:LogLevel:Default", "None");
        // Журнал Windows из тестового хоста не нужен, а в ограниченном окружении его запись падает (см. комментарий класса).
        builder.ConfigureLogging(logging => logging.ClearProviders());
    }

    private void SetEnvironmentVariable(string name, string value)
    {
        _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }
}
