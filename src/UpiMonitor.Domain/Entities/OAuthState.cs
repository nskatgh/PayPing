namespace UpiMonitor.Domain.Entities;

public sealed class OAuthState
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string StateHash { get; set; } = string.Empty;

    public byte[]? CodeVerifierEncrypted { get; set; }

    public string? CodeVerifierKeyVersion { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
