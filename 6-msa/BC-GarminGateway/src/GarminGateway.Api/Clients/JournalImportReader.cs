namespace GarminGateway.Api.Clients;

using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using GarminGateway.Application.Garmin;
using Microsoft.IdentityModel.Tokens;
using XDiary.Contracts;

/// <summary>BE-178: GarminGateway → Journal internal/records, сервисный JWT sub=garmin-gateway.</summary>
public sealed class JournalImportReader(HttpClient http, IConfiguration config) : IGarminJournalImportReader
{
    public async Task<IReadOnlySet<string>> GetImportedGarminIdsAsync(Guid clientId, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"internal/journal/records?clientId={clientId:D}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateServiceToken());
        using var response = await http.SendAsync(request, ct);
        // Не превращаем не-2xx в пустой набор: это утверждало бы «ничего не импортировано».
        response.EnsureSuccessStatusCode();
        var records = await response.Content.ReadFromJsonAsync<List<JournalRecordDto>>(ct) ?? new List<JournalRecordDto>();
        return records.Where(x => !string.IsNullOrWhiteSpace(x.GarminId))
            .Select(x => x.GarminId!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private string CreateServiceToken()
    {
        var key = new SymmetricSecurityKey(JwtSigningKey.Resolve(config["Jwt:SigningKey"], false));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"] ?? "xdiary",
            claims: new[] { new Claim("sub", "garmin-gateway") },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed record JournalRecordDto
    {
        public string? GarminId { get; init; }
    }
}
