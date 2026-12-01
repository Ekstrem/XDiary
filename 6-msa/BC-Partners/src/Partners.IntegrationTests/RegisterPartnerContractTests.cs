using System.Net.Http.Json;
using System.Text.Json;
using Partners.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// BE-128: уровень 3 — контрактный. Полный HTTP через WebApplicationFactory:
/// JWT(sub=GUID) → POST /partners {name} → GET /partners содержит созданного с ClientId==sub.
/// Красный при BE-128 (партнёр без clientId), зелёный после фикса.
/// BE-158 (часть B): хост и база — в <see cref="PartnersApiFixture"/> (одноразовая БД на коллекцию, конфигурация через
/// переменные окружения — почему не AddInMemoryCollection, написано в <see cref="PartnersWebApplicationFactory"/>);
/// вместо фиксированного Task.Delay(2000) — поллинг с условием.
/// </summary>
[Collection(PartnersApiCollectionDefinition.Name)]
public class RegisterPartnerContractTests
{
    private readonly PartnersApiFixture _fixture;
    private readonly ITestOutputHelper _output;

    public RegisterPartnerContractTests(PartnersApiFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [Fact]
    public async Task Register_ThenList_ContainsCreatedPartner_WithSubAsClientId()
    {
        // BE-128: контрактный тест требует Postgres. Без XDIARY_TEST_POSTGRES — пропускаем, а не падаем
        // (иначе красный build-and-test на прогоне без БД).
        if (!_fixture.Available)
        {
            _output.WriteLine("SKIP: XDIARY_TEST_POSTGRES не задан");
            return;
        }

        var clientId = Guid.NewGuid();
        using var client = _fixture.CreateClient(clientId);

        var reg = await client.PostAsJsonAsync("/api/v1/partners", new { name = "actor-test-partner" });
        var body = await reg.Content.ReadAsStringAsync();
        _output.WriteLine($"POST status={reg.StatusCode} body={body}");

        Assert.True(reg.IsSuccessStatusCode, body);

        using var regDoc = JsonDocument.Parse(body);
        var partnerId = regDoc.RootElement.GetProperty("id").GetGuid();

        // BE-158: проекция асинхронная (fire-and-forget) — ждём условие, а не фиксированные 2 секунды.
        var appeared = await _fixture.WaitForAsync(async () =>
            (await PartnersApiFixture.ListPartnersAsync(client)).Any(x => x.Id == partnerId));
        var list = await PartnersApiFixture.ListPartnersAsync(client);
        _output.WriteLine($"GET count={list.Count} partnerId={partnerId} appeared={appeared}");
        Assert.True(appeared, "созданный партнёр не появился в read-модели за отведённое время");

        var created = list.FirstOrDefault(x => x.Id == partnerId);
        _output.WriteLine(created is null ? "created=NULL" : $"created.ClientId={created.ClientId}");
        Assert.NotNull(created);
        Assert.Equal(clientId, created!.ClientId);
    }
}
