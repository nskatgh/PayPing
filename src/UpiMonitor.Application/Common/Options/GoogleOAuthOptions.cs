namespace UpiMonitor.Application.Common.Options;

public sealed class GoogleOAuthOptions
{
    public const string SectionName = "GoogleOAuth";

    public const string OpenIdScope = "openid";

    public const string EmailScope = "email";

    public const string GmailReadonlyScope = "https://www.googleapis.com/auth/gmail.readonly";

    public const string ConnectScopes = OpenIdScope + " " + EmailScope + " " + GmailReadonlyScope;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string RedirectUri { get; set; } = string.Empty;

    public int StateLifetimeMinutes { get; set; } = 10;
}
