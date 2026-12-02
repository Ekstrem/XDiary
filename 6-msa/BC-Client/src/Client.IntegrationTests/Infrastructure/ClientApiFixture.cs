using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using DigiTFactory.Libraries.CommandRepository.Postgres;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Client.Domain;
using Client.InternalContracts;
using Client.Storage;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace Client.IntegrationTests.Infrastructure;

/// <summary>Одна одноразовая БД и один реальный Client host на service-owned API/projection suite.</summary>
public sealed class ClientApiFixture : IAsyncLifetime
{
    private ClientWebApplicationFactory? _factory;

    public bool Available { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public ClientWebApplicationFactory Factory => _factory ?? throw new InvalidOperationException("Host is not initialized");

    public async Task InitializeAsync()
    {
        if (!ClientTestDatabase.Available) return;
        DatabaseName = ClientTestDatabase.NewDatabaseName();
        await ClientTestDatabase.CreateAsync(DatabaseName);
        _factory = new ClientWebApplicationFactory(DatabaseName);
        _ = _factory.Services;
        Available = true;
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null) await _factory.ShutdownAsync();
        if (Available)
        {
            NpgsqlConnection.ClearAllPools();
            await ClientTestDatabase.DropAsync(DatabaseName);
        }
    }

    public HttpClient CreateClient()
        => Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public HttpClient CreateClient(Guid clientId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MakeJwt(clientId));
        return client;
    }

    public HttpClient CreateClientWithToken(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public async Task<ClientReadModel?> ReadClientAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<IClients, ClientReadModel>>().GetByIdAsync(id);
    }

    public async Task<bool> WaitForAsync(Func<Task<bool>> condition, int timeoutMs = 15000)
    {
        var started = DateTime.UtcNow;
        while ((DateTime.UtcNow - started).TotalMilliseconds < timeoutMs)
        {
            if (await condition()) return true;
            await Task.Delay(100);
        }
        return false;
    }

    public async Task ClearReadStoreAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReadDbContext>().Items.ExecuteDeleteAsync();
    }

    public async Task RebuildAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IClients>>().RebuildAsync();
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
        var key = new SymmetricSecurityKey(Convert.FromBase64String(ClientWebApplicationFactory.SigningKeyBase64));
        var token = new JwtSecurityToken(
            issuer: ClientWebApplicationFactory.Issuer,
            claims: new[] { new Claim("sub", clientId.ToString()) },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
