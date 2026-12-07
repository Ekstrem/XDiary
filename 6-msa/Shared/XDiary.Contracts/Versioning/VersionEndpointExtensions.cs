using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using XDiary.Contracts.Versioning;

namespace XDiary.Contracts;

/// <summary>
/// ADR-035: <c>GET /version</c> в каждом сервисе — одна регистрация через <see cref="VersionEndpointExtensions.MapXdiaryVersion"/>.
/// Анонимно, как <c>/health</c> (fallback-политика хоста требует пользователя на всех эндпоинтах); периметр —
/// внутренняя сеть (наружу Caddy/APIM не маршрутизируют — @DO/@AR), поэтому в ответе нет ничего секретного:
/// версия и коммит публичного репозитория, digest — идентичность образа.
/// </summary>
public static class VersionEndpointExtensions
{
    public const string Route = "/version";

    /// <summary>
    /// <paramref name="serviceAssembly"/> — сборка сервиса, чью версию отдаём; передаётся явно
    /// (<c>typeof(Program).Assembly</c>), а не <c>Assembly.GetEntryAssembly()</c>: под WebApplicationFactory
    /// (интеграционные тесты) entry-сборка — тестовый хост, и эндпоинт отдал бы версию тестов вместо сервиса.
    /// </summary>
    public static IEndpointRouteBuilder MapXdiaryVersion(this IEndpointRouteBuilder app, Assembly serviceAssembly)
    {
        var info = new Lazy<BuildInfo>(() => BuildInfo.Read(serviceAssembly));
        app.MapGet(Route, () => info.Value).AllowAnonymous();
        return app;
    }
}
