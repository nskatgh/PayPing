using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Infrastructure.GoogleOAuth;

internal sealed class GoogleOAuthHttpClient : IGoogleOAuthClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly GoogleOAuthOptions _options;
    private readonly ILogger<GoogleOAuthHttpClient> _logger;

    public GoogleOAuthHttpClient(
        HttpClient httpClient,
        IOptions<GoogleOAuthOptions> options,
        ILogger<GoogleOAuthHttpClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GoogleTokenExchangeResult> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        string redirectUri,
        CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["redirect_uri"] = redirectUri,
            ["grant_type"] = "authorization_code",
            ["code_verifier"] = codeVerifier
        });

        try
        {
            using var response = await _httpClient
                .PostAsync("https://oauth2.googleapis.com/token", content, cancellationToken)
                .ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var googleError = ReadGoogleError(body);
                _logger.LogWarning(
                    "Google token exchange failed with status {StatusCode} and error {GoogleError}.",
                    (int)response.StatusCode,
                    googleError);
                throw new GoogleOAuthException($"Google token exchange failed ({googleError}).");
            }

            var payload = JsonSerializer.Deserialize<GoogleTokenResponse>(body, SerializerOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken))
            {
                throw new GoogleOAuthException("Google token exchange returned no access token.");
            }

            return new GoogleTokenExchangeResult(
                payload.AccessToken,
                payload.RefreshToken,
                payload.Scope ?? string.Empty,
                payload.TokenType ?? "Bearer");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "Google token exchange request failed.");
            throw new GoogleOAuthException("Google token exchange request failed.");
        }
    }

    public async Task<GoogleAccountIdentity> GetAccountIdentityAsync(
        string accessToken,
        CancellationToken cancellationToken)
    {
        var subject = await GetSubjectAsync(accessToken, cancellationToken).ConfigureAwait(false);
        var email = await GetGmailAddressAsync(accessToken, cancellationToken).ConfigureAwait(false);
        return new GoogleAccountIdentity(subject, email);
    }

    public async Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["refresh_token"] = refreshToken,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["grant_type"] = "refresh_token"
        });

        try
        {
            using var response = await _httpClient
                .PostAsync("https://oauth2.googleapis.com/token", content, cancellationToken)
                .ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google token refresh failed with status {StatusCode}.", (int)response.StatusCode);
                if (body.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase))
                {
                    throw new GmailCredentialRevokedException();
                }

                throw new GoogleOAuthException($"Google token refresh failed ({ReadGoogleError(body)}).");
            }

            var payload = JsonSerializer.Deserialize<GoogleTokenResponse>(body, SerializerOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken))
            {
                throw new GoogleOAuthException("Google token refresh returned no access token.");
            }

            return payload.AccessToken;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "Google token refresh request failed.");
            throw new GoogleOAuthException("Google token refresh request failed.");
        }
    }

    public async Task RevokeTokenAsync(string token, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["token"] = token
        });

        using var response = await _httpClient
            .PostAsync("https://oauth2.googleapis.com/revoke", content, cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Google token revocation failed with status {StatusCode}.", (int)response.StatusCode);
            throw new GoogleOAuthException($"Google token revocation failed ({(int)response.StatusCode}).");
        }
    }

    private async Task<string> GetSubjectAsync(string accessToken, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://openidconnect.googleapis.com/v1/userinfo");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google token identity lookup failed with status {StatusCode}.", (int)response.StatusCode);
                throw new GoogleOAuthException($"Google account lookup failed ({(int)response.StatusCode}).");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var payload = await JsonSerializer.DeserializeAsync<GoogleTokenInfoResponse>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);
            var subject = payload?.Sub ?? payload?.UserId;
            if (string.IsNullOrWhiteSpace(subject))
            {
                throw new GoogleOAuthException("Google account lookup returned no subject.");
            }

            return subject;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            _logger.LogWarning("Google token identity lookup request failed.");
            throw new GoogleOAuthException("Google account lookup request failed.");
        }
    }

    private async Task<string> GetGmailAddressAsync(string accessToken, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://gmail.googleapis.com/gmail/v1/users/me/profile");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Gmail profile lookup failed with status {StatusCode}.", (int)response.StatusCode);
                throw new GoogleOAuthException($"Gmail profile lookup failed ({(int)response.StatusCode}).");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var payload = await JsonSerializer.DeserializeAsync<GmailProfileResponse>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(payload?.EmailAddress))
            {
                throw new GoogleOAuthException("Gmail profile lookup returned no email address.");
            }

            return payload.EmailAddress;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            _logger.LogWarning("Gmail profile lookup request failed.");
            throw new GoogleOAuthException("Gmail profile lookup request failed.");
        }
    }

    private static string ReadGoogleError(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "unknown";
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(error.GetString())
                && IsSafeGoogleError(error.GetString()!))
            {
                return error.GetString()!;
            }
        }
        catch (JsonException)
        {
            // Fall through to the generic label when Google does not return JSON.
        }

        return "unknown";
    }

    private static bool IsSafeGoogleError(string value)
    {
        return value.Length <= 64 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');
    }

    private sealed class GoogleTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }

        [JsonPropertyName("scope")]
        public string? Scope { get; set; }

        [JsonPropertyName("token_type")]
        public string? TokenType { get; set; }
    }

    private sealed class GoogleTokenInfoResponse
    {
        [JsonPropertyName("sub")]
        public string? Sub { get; set; }

        [JsonPropertyName("user_id")]
        public string? UserId { get; set; }
    }

    private sealed class GmailProfileResponse
    {
        [JsonPropertyName("emailAddress")]
        public string? EmailAddress { get; set; }
    }
}
