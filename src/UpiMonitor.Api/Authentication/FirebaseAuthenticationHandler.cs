using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Abstractions;

namespace UpiMonitor.Api.Authentication;

public sealed class FirebaseAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IFirebaseIdTokenVerifier _tokenVerifier;

    public FirebaseAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IFirebaseIdTokenVerifier tokenVerifier)
        : base(options, logger, encoder)
    {
        _tokenVerifier = tokenVerifier;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
        {
            return AuthenticateResult.NoResult();
        }

        var header = headerValues.ToString();
        const string bearerPrefix = "Bearer ";
        if (!header.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.Fail("Authorization header must use the Bearer scheme.");
        }

        var idToken = header[bearerPrefix.Length..].Trim();
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return AuthenticateResult.Fail("Bearer token is missing.");
        }

        var identity = await _tokenVerifier.VerifyAsync(idToken, Context.RequestAborted).ConfigureAwait(false);
        if (identity is null || string.IsNullOrWhiteSpace(identity.Uid))
        {
            return AuthenticateResult.Fail("Firebase ID token is invalid.");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, identity.Uid),
            new(FirebaseAuthenticationDefaults.FirebaseUidClaim, identity.Uid)
        };

        if (!string.IsNullOrWhiteSpace(identity.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, identity.Email));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
