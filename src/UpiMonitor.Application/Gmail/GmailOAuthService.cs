using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Gmail;

public sealed class GmailOAuthService : IGmailOAuthService
{
    private readonly IOAuthStateRepository _oauthStates;
    private readonly IGmailAccountRepository _gmailAccounts;
    private readonly IGoogleOAuthClient _googleOAuthClient;
    private readonly IGmailWatchService _gmailWatchService;
    private readonly ISyncJobService _syncJobs;
    private readonly IEnvelopeEncryptor _encryptor;
    private readonly IClock _clock;
    private readonly GoogleOAuthOptions _oauthOptions;

    public const string WebClientHint = "web";
    public const string WebStateSuffix = ".web";

    public GmailOAuthService(
        IOAuthStateRepository oauthStates,
        IGmailAccountRepository gmailAccounts,
        IGoogleOAuthClient googleOAuthClient,
        IGmailWatchService gmailWatchService,
        ISyncJobService syncJobs,
        IEnvelopeEncryptor encryptor,
        IClock clock,
        IOptions<GoogleOAuthOptions> oauthOptions)
    {
        _oauthStates = oauthStates;
        _gmailAccounts = gmailAccounts;
        _googleOAuthClient = googleOAuthClient;
        _gmailWatchService = gmailWatchService;
        _syncJobs = syncJobs;
        _encryptor = encryptor;
        _clock = clock;
        _oauthOptions = oauthOptions.Value;
    }

    public static bool IsWebClientState(string? state) =>
        !string.IsNullOrWhiteSpace(state) && state.EndsWith(WebStateSuffix, StringComparison.Ordinal);

    public async Task<GmailConnectSession> CreateConnectSessionAsync(
        Guid userId,
        CancellationToken cancellationToken,
        string? client = null)
    {
        EnsureOAuthConfigured();

        var now = _clock.UtcNow;
        var lifetimeMinutes = _oauthOptions.StateLifetimeMinutes <= 0 ? 10 : _oauthOptions.StateLifetimeMinutes;
        var expiresAt = now.AddMinutes(lifetimeMinutes);
        var state = CreateUrlSafeToken(32);
        if (string.Equals(client, WebClientHint, StringComparison.OrdinalIgnoreCase))
        {
            state += WebStateSuffix;
        }
        var codeVerifier = CreateUrlSafeToken(64);
        var codeChallenge = CreateCodeChallenge(codeVerifier);

        var oauthState = new OAuthState
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            StateHash = HashState(state),
            CodeVerifierEncrypted = _encryptor.Encrypt(codeVerifier),
            CodeVerifierKeyVersion = _encryptor.KeyVersion,
            ExpiresAt = expiresAt,
            CreatedAt = now
        };

        await _oauthStates.AddAsync(oauthState, cancellationToken).ConfigureAwait(false);
        await _gmailAccounts.AddConsentAsync(
            new ConsentRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Purpose = "gmail_readonly",
                PolicyVersion = "1",
                GrantedAt = now
            },
            cancellationToken).ConfigureAwait(false);

        return new GmailConnectSession(BuildAuthorizationUrl(state, codeChallenge), expiresAt);
    }

    public async Task<GmailOAuthCallbackResult> CompleteCallbackAsync(
        string? code,
        string? state,
        string? error,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(error))
        {
            return GmailOAuthCallbackResult.Failure("Gmail connection was cancelled or denied.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
        {
            return GmailOAuthCallbackResult.Failure("The Gmail connection response was incomplete.");
        }

        EnsureOAuthConfigured();

        var consumed = await _oauthStates
            .ConsumeAsync(HashState(state), _clock.UtcNow, cancellationToken)
            .ConfigureAwait(false);
        if (consumed is null
            || consumed.CodeVerifierEncrypted is null
            || string.IsNullOrWhiteSpace(consumed.CodeVerifierKeyVersion))
        {
            return GmailOAuthCallbackResult.Failure("The Gmail connection session is invalid or expired.");
        }

        var codeVerifier = _encryptor.Decrypt(consumed.CodeVerifierEncrypted, consumed.CodeVerifierKeyVersion);
        GoogleTokenExchangeResult tokens;
        GoogleAccountIdentity identity;
        try
        {
            tokens = await _googleOAuthClient
                .ExchangeCodeAsync(code, codeVerifier, _oauthOptions.RedirectUri, cancellationToken)
                .ConfigureAwait(false);
            identity = await _googleOAuthClient
                .GetAccountIdentityAsync(tokens.AccessToken, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (GoogleOAuthException exception)
        {
            return GmailOAuthCallbackResult.Failure(exception.Reason);
        }

        if (!HasGmailReadonlyScope(tokens.Scope))
        {
            return GmailOAuthCallbackResult.Failure("Gmail read-only access was not granted.");
        }

        if (string.IsNullOrWhiteSpace(tokens.RefreshToken))
        {
            return GmailOAuthCallbackResult.Failure("Google did not return a refresh token. Reconnect Gmail and grant consent again.");
        }

        var now = _clock.UtcNow;
        var existing = await _gmailAccounts.FindLatestByUserIdAsync(consumed.UserId, cancellationToken).ConfigureAwait(false);
        var account = existing ?? new GmailAccount
        {
            Id = Guid.NewGuid(),
            UserId = consumed.UserId,
            CreatedAt = now
        };

        account.GoogleSubject = identity.Subject;
        account.GmailAddress = identity.Email;
        account.EncryptedRefreshToken = _encryptor.Encrypt(tokens.RefreshToken);
        account.TokenKeyVersion = _encryptor.KeyVersion;
        account.GrantedScopes = SplitScopes(tokens.Scope);
        account.ConnectionStatus = GmailConnectionStatus.Connected;
        account.UpdatedAt = now;

        await _gmailAccounts.SaveConnectedAccountAsync(account, existing is null, cancellationToken).ConfigureAwait(false);
        await _gmailWatchService.TryStartWatchAsync(account, cancellationToken).ConfigureAwait(false);
        await _syncJobs.EnqueueForAccountAsync(account.Id, cancellationToken).ConfigureAwait(false);
        return GmailOAuthCallbackResult.Success();
    }

    public async Task<GmailConnectionStatusResult> GetConnectionAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await _gmailAccounts.FindLatestByUserIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return new GmailConnectionStatusResult("disconnected", null, []);
        }

        return new GmailConnectionStatusResult(
            ToStatusText(account.ConnectionStatus),
            account.GmailAddress,
            account.GrantedScopes);
    }

    private string BuildAuthorizationUrl(string state, string codeChallenge)
    {
        var query = new Dictionary<string, string>
        {
            ["client_id"] = _oauthOptions.ClientId,
            ["redirect_uri"] = _oauthOptions.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = GoogleOAuthOptions.ConnectScopes,
            ["access_type"] = "offline",
            ["prompt"] = "consent select_account",
            ["include_granted_scopes"] = "false",
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        };

        var encoded = string.Join(
            "&",
            query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        return $"https://accounts.google.com/o/oauth2/v2/auth?{encoded}";
    }

    private void EnsureOAuthConfigured()
    {
        if (string.IsNullOrWhiteSpace(_oauthOptions.ClientId)
            || string.IsNullOrWhiteSpace(_oauthOptions.ClientSecret)
            || string.IsNullOrWhiteSpace(_oauthOptions.RedirectUri))
        {
            throw new InvalidOperationException("Google OAuth is not configured.");
        }
    }

    private static bool HasGmailReadonlyScope(string scope)
    {
        return SplitScopes(scope).Contains(GoogleOAuthOptions.GmailReadonlyScope, StringComparer.Ordinal);
    }

    private static string[] SplitScopes(string scope)
    {
        return scope.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string ToStatusText(GmailConnectionStatus status)
    {
        return status switch
        {
            GmailConnectionStatus.Connected => "connected",
            GmailConnectionStatus.ReconnectRequired => "reconnect_required",
            GmailConnectionStatus.Disconnected => "disconnected",
            _ => "disconnected"
        };
    }

    internal static string HashState(string state)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(state));
        return Convert.ToHexString(hash);
    }

    private static string CreateUrlSafeToken(int byteCount)
    {
        return Base64UrlEncode(RandomNumberGenerator.GetBytes(byteCount));
    }

    private static string CreateCodeChallenge(string verifier)
    {
        return Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
