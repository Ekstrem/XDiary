using System.Text.Json;
using GarminGateway.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GarminGateway.IntegrationTests;

/// <summary>
/// BE-182 (45 МБ/ч логов): рутинные SQL-команды EF Core/Npgsql не должны логироваться на Information —
/// каждая команда фоновой загрузки BE-178 (INSERT на занятие, UPDATE на порцию) иначе попадает в лог целиком.
/// Уровень приложения при этом не понижается.
/// </summary>
public sealed class SqlLoggingConfigurationTests
{
    [Fact]
    public void Logging_WhenAppSettingsLoaded_ShouldNotLogRoutineEfCommands()
    {
        var settings = LoadAppSettings();

        Assert.Equal("Warning", settings["Logging:LogLevel:Microsoft.EntityFrameworkCore"]);
        Assert.Equal("Warning", settings["Logging:LogLevel:Npgsql"]);
    }

    [Fact]
    public void Logging_WhenAppSettingsLoaded_ShouldKeepApplicationLevel()
    {
        var settings = LoadAppSettings();

        Assert.Equal("Information", settings["Logging:LogLevel:Default"]);
        Assert.Equal(LogLevel.Information, LoggerPrefixFilter("GarminGateway.Application.Garmin.SyncJobRunner", settings));
        Assert.Equal(LogLevel.Information, LoggerPrefixFilter("Microsoft.Hosting.Lifetime", settings));
    }

    [Fact]
    public void Logging_WhenEfCommandCategory_ShouldResolveAboveInformation()
    {
        var settings = LoadAppSettings();

        var efCommand = LoggerPrefixFilter("Microsoft.EntityFrameworkCore.Database.Command", settings);
        var npgsqlCommand = LoggerPrefixFilter("Npgsql.Command", settings);

        Assert.True(efCommand > LogLevel.Information, $"EF command category resolves to {efCommand}");
        Assert.True(npgsqlCommand > LogLevel.Information, $"Npgsql command category resolves to {npgsqlCommand}");
        Assert.Equal(LogLevel.Warning, efCommand);
    }

    [Fact]
    public void Logging_WhenRealLoggerFactoryBuiltFromAppSettings_ShouldNotLogEfCommands()
    {
        // Сверка с настоящим ILoggerFactory, а не только с моделью префиксов выше: правило должно
        // реально отключать рутинные SQL-команды и оставлять уровень приложения и ошибки EF.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(LoadAppSettings()!)
            .Build();
        using var factory = LoggerFactory.Create(builder =>
        {
            builder.AddConfiguration(configuration.GetSection("Logging"));
            // Встроенный провайдер без новой зависимости: вывод подавлен, проверяем только фильтры.
            builder.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.None);
        });

        Assert.False(factory.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command").IsEnabled(LogLevel.Information));
        Assert.False(factory.CreateLogger("Npgsql.Command").IsEnabled(LogLevel.Information));
        Assert.True(factory.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command").IsEnabled(LogLevel.Warning));
        Assert.True(factory.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command").IsEnabled(LogLevel.Error));
        Assert.True(factory.CreateLogger("GarminGateway.Application.Garmin.SyncJobRunner").IsEnabled(LogLevel.Information));
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.Database.Command")]
    [InlineData("Microsoft.EntityFrameworkCore.Query")]
    [InlineData("Npgsql.Command")]
    [InlineData("Npgsql")]
    [InlineData("GarminGateway.Application.Garmin.SyncJobRunner")]
    [InlineData("Microsoft.Hosting.Lifetime")]
    public void Logging_PrefixModel_WhenComparedWithRealLogger_ShouldAgree(string category)
    {
        // Модель префиксов не должна расходиться с настоящим ILoggerFactory: иначе тест проверял бы сам себя.
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(LoadAppSettings()!).Build();
        using var factory = LoggerFactory.Create(builder =>
        {
            builder.AddConfiguration(configuration.GetSection("Logging"));
            builder.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.None);
        });
        var logger = factory.CreateLogger(category);
        var model = LoggerPrefixFilter(category, LoadAppSettings());

        Assert.Equal(model == LogLevel.Trace, logger.IsEnabled(LogLevel.Trace));
        Assert.Equal(model <= LogLevel.Debug, logger.IsEnabled(LogLevel.Debug));
        Assert.Equal(model <= LogLevel.Information, logger.IsEnabled(LogLevel.Information));
        Assert.Equal(model <= LogLevel.Warning, logger.IsEnabled(LogLevel.Warning));
        Assert.Equal(model <= LogLevel.Error, logger.IsEnabled(LogLevel.Error));
        Assert.Equal(model <= LogLevel.Critical, logger.IsEnabled(LogLevel.Critical));
    }

    /// <summary>
    /// Правило префиксов .NET-логирования (LoggerRuleSet): среди правил, чей префикс совпал с началом
    /// категории, побеждает самый длинный префикс. "Default" — НЕ префикс категории, а fallback, который
    /// применяется только если ни одно префиксное правило не совпало.
    /// </summary>
    private static LogLevel LoggerPrefixFilter(string category, IReadOnlyDictionary<string, string> settings)
    {
        var fallback = LogLevel.Information;
        var best = (LogLevel?)null;
        var bestLength = -1;
        foreach (var (key, value) in settings)
        {
            const string prefix = "Logging:LogLevel:";
            if (!key.StartsWith(prefix, StringComparison.Ordinal) || !Enum.TryParse<LogLevel>(value, out var level)) continue;
            var loggerPrefix = key[prefix.Length..];
            if (loggerPrefix == "Default") { fallback = level; continue; }
            if (!category.StartsWith(loggerPrefix, StringComparison.Ordinal)) continue;
            if (loggerPrefix.Length > bestLength)
            {
                best = level;
                bestLength = loggerPrefix.Length;
            }
        }
        return best ?? fallback;
    }

    private static Dictionary<string, string> LoadAppSettings()
    {
        var directory = new DirectoryInfo(GarminGatewayWebApplicationFactory.ResolveApiContentRoot());
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, "appsettings.json")));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        void Flatten(JsonElement element, string path)
        {
            foreach (var property in element.EnumerateObject())
            {
                var current = path.Length == 0 ? property.Name : path + ":" + property.Name;
                if (property.Value.ValueKind == JsonValueKind.Object) Flatten(property.Value, current);
                else result[current] = property.Value.ToString();
            }
        }
        Flatten(document.RootElement, string.Empty);
        return result;
    }
}
