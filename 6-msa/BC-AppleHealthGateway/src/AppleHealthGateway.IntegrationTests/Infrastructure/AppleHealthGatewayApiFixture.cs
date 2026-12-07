using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using AppleHealthGateway.Domain;
using AppleHealthGateway.InternalContracts;
using AppleHealthGateway.Storage;
using DigiTFactory.Libraries.CommandRepository.Postgres;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace AppleHealthGateway.IntegrationTests.Infrastructure;

/// <summary>Общий реальный host/Postgres для API и projection coverage.</summary>
public sealed class AppleHealthGatewayApiFixture : IAsyncLifetime, IDisposable
{
    private AppleHealthGatewayWebApplicationFactory? _factory;
    private HttpClient? _http;

    public bool Available { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public AppleHealthGatewayWebApplicationFactory Factory => _factory ?? throw new InvalidOperationException("Host is not initialized");
    public HttpClient Http => _http ?? throw new InvalidOperationException("Host is not initialized");

    public async Task InitializeAsync()
    {
        if (!AppleHealthGatewayTestDatabase.Available) return;
        DatabaseName = AppleHealthGatewayTestDatabase.NewDatabaseName();
        await AppleHealthGatewayTestDatabase.CreateAsync(DatabaseName);
        _factory = new AppleHealthGatewayWebApplicationFactory(DatabaseName);
        _http = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        _ = _factory.Services;
        Available = true;
    }

    public HttpClient CreateClient(Guid clientId) => CreateClientForSubject(clientId.ToString("D"));

    public HttpClient CreateClientForSubject(string subject)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MakeJwt(subject));
        return client;
    }

    public async Task<AppleImportReadModel?> ReadAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<IAppleHealthGateway, AppleImportReadModel>>().GetByIdAsync(id);
    }

    public async Task<IReadOnlyList<AppleImportReadModel>> AllAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<IAppleHealthGateway, AppleImportReadModel>>().GetAllAsync(new Paging(1, int.MaxValue));
    }

    public async Task<DomainEventEntry?> EventAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<EventStoreDbContext>().Events
            .Where(e => e.Id == id).OrderByDescending(e => e.Version).FirstOrDefaultAsync();
    }

    public async Task ClearReadStoreAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReadDbContext>().Items.ExecuteDeleteAsync();
    }

    public async Task<bool> WaitForAsync(Func<Task<bool>> condition, int timeoutMs = 10000)
    {
        var started = DateTime.UtcNow;
        while ((DateTime.UtcNow - started).TotalMilliseconds < timeoutMs)
        {
            if (await condition()) return true;
            await Task.Delay(100);
        }
        return false;
    }

    public async Task DisposeAsync()
    {
        _http?.Dispose();
        if (_factory is not null) await _factory.ShutdownAsync();
        if (Available)
        {
            NpgsqlConnection.ClearAllPools();
            await AppleHealthGatewayTestDatabase.DropAsync(DatabaseName);
        }
    }

    public void Dispose() => _http?.Dispose();

    private static string MakeJwt(string subject)
    {
        JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
        var key = new SymmetricSecurityKey(Convert.FromBase64String(AppleHealthGatewayWebApplicationFactory.SigningKeyBase64));
        var token = new JwtSecurityToken(
            issuer: AppleHealthGatewayWebApplicationFactory.Issuer,
            claims: new[] { new Claim("sub", subject) },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
