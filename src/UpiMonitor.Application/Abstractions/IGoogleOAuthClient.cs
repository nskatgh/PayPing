using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Application.Abstractions;

public interface IGoogleOAuthClient
{
    Task<GoogleTokenExchangeResult> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        string redirectUri,
        CancellationToken cancellationToken);

    Task<GoogleAccountIdentity> GetAccountIdentityAsync(
        string accessToken,
        CancellationToken cancellationToken);

    Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken);

    Task RevokeTokenAsync(string token, CancellationToken cancellationToken);
}
