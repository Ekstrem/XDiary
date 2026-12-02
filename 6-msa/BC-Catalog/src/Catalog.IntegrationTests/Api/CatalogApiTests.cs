using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Catalog.IntegrationTests.Infrastructure;
using Xunit;

namespace Catalog.IntegrationTests.Api;

/// <summary>Service-owned QG706: реальный Catalog host, owner из JWT sub, happy и negatives.</summary>
[Collection(CatalogApiCollectionDefinition.Name)]
public sealed class CatalogApiTests
{
    private readonly CatalogApiFixture _fixture;

    public CatalogApiTests(CatalogApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task AddAndQuery_WhenOwnerTokenUsed_Should_PersistTokenSubjectAndReturnItem()
    {
        if (!_fixture.Available) return;
        var clientId = Guid.NewGuid();
        using var client = _fixture.CreateClient(clientId);
        var id = await AddItemAsync(client, "API Ball");

        Assert.True(await _fixture.WaitForAsync(async () =>
        {
            var stored = await _fixture.ReadItemAsync(id);
            return stored?.ClientId == clientId && stored.Name == "API Ball";
        }), "Catalog projection не сошлась");

        var list = await client.GetAsync("/api/v1/catalog");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listDoc = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Contains(listDoc.RootElement.EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/catalog/{id}")).StatusCode);
    }

    [Fact]
    public async Task CommandsAndQueries_WhenTokenMissing_Should_ReturnUnauthorized()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/catalog")).StatusCode);
        using var content = JsonContent.Create(new { id = (Guid?)null, kind = "toy", name = "Ball" });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/v1/catalog", content)).StatusCode);
    }

    [Fact]
    public async Task ForeignItem_WhenQueriedByAnotherOwner_Should_ReturnNotFound()
    {
        if (!_fixture.Available) return;
        using var owner = _fixture.CreateClient(Guid.NewGuid());
        var id = await AddItemAsync(owner, "Owner only");
        Assert.True(await _fixture.WaitForAsync(async () => await _fixture.ReadItemAsync(id) is not null));
        using var foreign = _fixture.CreateClient(Guid.NewGuid());

        var response = await foreign.GetAsync($"/api/v1/catalog/{id}");

        // Канон BE-084/085: чужой id скрывается как 404, а не 403.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CatalogResource_WhenMethodIsDelete_Should_ReturnMethodNotAllowed()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());

        var response = await client.DeleteAsync($"/api/v1/catalog/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Add_WhenJsonMalformed_Should_ReturnBadRequest()
    {
        if (!_fixture.Available) return;
        using var client = _fixture.CreateClient(Guid.NewGuid());
        using var content = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/v1/catalog", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<Guid> AddItemAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/catalog", new { id = (Guid?)null, kind = "toy", name });
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("id").GetGuid();
    }
}
