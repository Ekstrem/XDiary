using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DigiTFactory.Libraries.CommandRepository.Postgres;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Partners.Domain;
using Partners.InternalContracts;
using Partners.Storage;
using Xunit;

namespace Partners.IntegrationTests.Infrastructure;

/// <summary>
/// BE-158 (часть B): одна одноразовая БД и один self-hosted Partners на всю коллекцию <c>partners-api</c>
/// (по образцу <c>Journal.IntegrationTests.Infrastructure.JournalApiFixture</c>). Коллекция заодно снимает
/// параллельность своих классов — тесты одного хоста не спорят за одну базу.
/// Хост настраивается через <see cref="PartnersWebApplicationFactory"/>: переменные окружения, реальные JWT.
/// </summary>
public sealed class PartnersApiFixture : IAsyncLifetime, IDisposable
{
    private PartnersWebApplicationFactory? _factory;
    private HttpClient? _http;

    public bool Available { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public PartnersWebApplicationFactory Factory => _factory ?? throw new InvalidOperationException("Host is not initialized");
    public HttpClient Http => _http ?? throw new InvalidOperationException("Host is not initialized");

    public async Task InitializeAsync()
    {
        if (!PartnersTestDatabase.Available) return;
        DatabaseName = PartnersTestDatabase.NewDatabaseName();
        await PartnersTestDatabase.CreateAsync(DatabaseName);
        _factory = new PartnersWebApplicationFactory(DatabaseName);
        _http = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        _ = _factory.Services;
        Available = true;
    }

    public async Task DisposeAsync()
    {
        _http?.Dispose();
        if (_factory is not null) await _factory.ShutdownAsync();
        if (Available)
        {
            Npgsql.NpgsqlConnection.ClearAllPools();
            await PartnersTestDatabase.DropAsync(DatabaseName);
        }
    }

    public void Dispose() => _http?.Dispose();

    /// <summary>Клиент с JWT, подписанным тем же ключом, что видит хост (sub = clientId).</summary>
    public HttpClient CreateClient(Guid clientId)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MakeJwt(clientId));
        return client;
    }

    /// <summary>GET /api/v1/partners тем же аутентифицированным клиентом (fallback-политика хоста требует пользователя).</summary>
    public static async Task<List<PartnersReadModel>> ListPartnersAsync(HttpClient client)
        => await client.GetFromJsonAsync<List<PartnersReadModel>>("/api/v1/partners") ?? new List<PartnersReadModel>();

    /// <summary>Поллинг с условием вместо фиксированной задержки: проекция асинхронная (fire-and-forget).</summary>
    public async Task<bool> WaitForAsync(Func<Task<bool>> condition, int timeoutMs = 5000)
    {
        var started = DateTime.UtcNow;
        while ((DateTime.UtcNow - started).TotalMilliseconds < timeoutMs)
        {
            if (await condition()) return true;
            await Task.Delay(100);
        }
        return false;
    }

    public async Task<PartnersReadModel?> ReadPartnerAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<IPartners, PartnersReadModel>>().GetByIdAsync(id);
    }

    public async Task ClearReadStoreAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReadDbContext>().PartnersRead.ExecuteDeleteAsync();
    }

    public async Task RebuildAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IPartners>>().RebuildAsync();
    }

    public async Task<DomainEventEntry> EventAsync(Guid id, string commandName)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EventStoreDbContext>();
        var entry = await db.Events.SingleOrDefaultAsync(e => e.Id == id && e.CommandName == commandName);
        return entry ?? throw new InvalidOperationException($"Event {commandName} for {id} not found");
    }

    public async Task ProjectAsync(DomainEventEntry entry)
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEventProjector>().ProjectAsync(entry);
    }

    public static string MakeJwt(Guid clientId)
    {
        JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
        var handler = new JwtSecurityTokenHandler();
        var key = new SymmetricSecurityKey(Convert.FromBase64String(PartnersWebApplicationFactory.SigningKeyBase64));
        var token = new JwtSecurityToken(
            issuer: PartnersWebApplicationFactory.Issuer,
            claims: new[] { new Claim("sub", clientId.ToString()) },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return handler.WriteToken(token);
    }
}
