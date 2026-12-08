using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using GarminGateway.Api.Clients;
using GarminGateway.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GarminGateway.IntegrationTests.Garmin;

/// <summary>BE-178 шаг 4: реальный HTTP-адаптер Journal, без сети.</summary>
public sealed class JournalImportReaderTests
{
    [Fact]
    public async Task GetImportedGarminIdsAsync_WhenJournalReturnsRecords_ShouldReadIdsAndServiceToken()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeHandler(request =>
        {
            captured = request;
            return Json("""[{"garminId":"act-1"},{"garminId":""},{"garminId":null}]""");
        });
        var reader = Create(handler);

        var ids = await reader.GetImportedGarminIdsAsync(Guid.NewGuid());

        Assert.Equal(new[] { "act-1" }, ids);
        Assert.NotNull(captured);
        Assert.Equal("garmin-gateway", new JwtSecurityTokenHandler().ReadJwtToken(captured!.Headers.Authorization!.Parameter).Subject);
        Assert.Equal("Bearer", captured.Headers.Authorization!.Scheme);
        Assert.Equal("/internal/journal/records", captured.RequestUri!.AbsolutePath);
        Assert.Contains("clientId=", captured.RequestUri.Query);
    }

    [Fact]
    public async Task GetImportedGarminIdsAsync_WhenJournalReturnsNon2xx_ShouldThrow()
    {
        var reader = Create(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        await Assert.ThrowsAsync<HttpRequestException>(() => reader.GetImportedGarminIdsAsync(Guid.NewGuid()));
    }

    private static JournalImportReader Create(FakeHandler handler)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = GarminGatewayWebApplicationFactory.SigningKeyBase64,
            ["Jwt:Issuer"] = "xdiary",
        }).Build();
        return new JournalImportReader(new HttpClient(handler) { BaseAddress = new Uri("http://journal:8080") }, config);
    }

    private static HttpResponseMessage Json(string body)
        => new(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
