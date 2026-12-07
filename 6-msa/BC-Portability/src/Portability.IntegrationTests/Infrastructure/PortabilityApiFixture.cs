using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Portability.Domain;
using Portability.InternalContracts;
using Portability.Storage;
using Xunit;

namespace Portability.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class PortabilityApiCollectionDefinition : ICollectionFixture<PortabilityApiFixture>
{
    public const string Name = "portability-api";
}

/// <summary>Один реальный хост и одноразовая Postgres БД на последовательную API/projection коллекцию.</summary>
public sealed class PortabilityApiFixture : IAsyncLifetime, IDisposable
{
    private PortabilityWebApplicationFactory? _factory;
    private HttpClient? _http;

    public bool Available { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public PortabilityWebApplicationFactory Factory => _factory ?? throw new InvalidOperationException("Host is not initialized");
    public HttpClient Http => _http ?? throw new InvalidOperationException("Host is not initialized");

    public async Task InitializeAsync()
    {
        if (!PortabilityTestDatabase.Available) return;
        DatabaseName = PortabilityTestDatabase.NewDatabaseName();
        await PortabilityTestDatabase.CreateAsync(DatabaseName);
        _factory = new PortabilityWebApplicationFactory(DatabaseName);
        _http = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        _ = _factory.Services;
        Available = true;
    }

    public HttpClient CreateClient(Guid clientId)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MakeJwt(clientId));
        return client;
    }

    public async Task DisposeAsync()
    {
        _http?.Dispose();
        if (_factory is not null) await _factory.ShutdownAsync();
        if (Available)
        {
            NpgsqlConnection.ClearAllPools();
            await PortabilityTestDatabase.DropAsync(DatabaseName);
        }
    }

    public void Dispose() => _http?.Dispose();

    public async Task<CsvDocumentReadModel?> ReadAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<IPortability, CsvDocumentReadModel>>().GetByIdAsync(id);
    }

    public async Task<IReadOnlyList<CsvDocumentReadModel>> AllAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<IPortability, CsvDocumentReadModel>>()
            .GetAllAsync(new Paging(1, int.MaxValue));
    }

    public async Task ClearReadStoreAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReadDbContext>().Set<CsvDocumentReadModel>().ExecuteDeleteAsync();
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

    private string MakeJwt(Guid clientId)
    {
        JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
        var key = new SymmetricSecurityKey(Convert.FromBase64String(Factory.SigningKey));
        var token = new JwtSecurityToken(
            issuer: PortabilityWebApplicationFactory.Issuer,
            claims: new[] { new Claim("sub", clientId.ToString("D")) },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
