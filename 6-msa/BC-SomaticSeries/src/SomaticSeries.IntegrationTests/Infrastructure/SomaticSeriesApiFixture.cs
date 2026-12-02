using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using SomaticSeries.Domain;
using SomaticSeries.InternalContracts;
using SomaticSeries.Storage;
using Xunit;

namespace SomaticSeries.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class SomaticSeriesApiCollectionDefinition : ICollectionFixture<SomaticSeriesApiFixture>
{
    public const string Name = "somatic-series-api";
}

/// <summary>Один реальный хост и одноразовая Postgres БД на последовательную API/projection коллекцию.</summary>
public sealed class SomaticSeriesApiFixture : IAsyncLifetime, IDisposable
{
    private SomaticSeriesWebApplicationFactory? _factory;
    private HttpClient? _http;

    public bool Available { get; private set; }
    public string DatabaseName { get; private set; } = string.Empty;
    public SomaticSeriesWebApplicationFactory Factory => _factory ?? throw new InvalidOperationException("Host is not initialized");
    public HttpClient Http => _http ?? throw new InvalidOperationException("Host is not initialized");

    public async Task InitializeAsync()
    {
        if (!SomaticSeriesTestDatabase.Available) return;
        DatabaseName = SomaticSeriesTestDatabase.NewDatabaseName();
        await SomaticSeriesTestDatabase.CreateAsync(DatabaseName);
        _factory = new SomaticSeriesWebApplicationFactory(DatabaseName);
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
            await SomaticSeriesTestDatabase.DropAsync(DatabaseName);
        }
    }

    public void Dispose() => _http?.Dispose();

    public async Task<SomaticSeriesReadModel?> ReadAsync(Guid id)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<ISomaticSeries, SomaticSeriesReadModel>>().GetByIdAsync(id);
    }

    public async Task<IReadOnlyList<SomaticSeriesReadModel>> AllAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<ISomaticSeries, SomaticSeriesReadModel>>()
            .GetAllAsync(new Paging(1, int.MaxValue));
    }

    public async Task ClearReadStoreAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReadDbContext>().Set<SomaticSeriesReadModel>().ExecuteDeleteAsync();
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
            issuer: SomaticSeriesWebApplicationFactory.Issuer,
            claims: new[] { new Claim("sub", clientId.ToString("D")) },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
