namespace Client.Api.Security;

public sealed record ClientTokenResponse(string AccessToken, string RefreshToken, DateTime ExpiresAt);
