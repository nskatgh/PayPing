using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class GmailAccount
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string GoogleSubject { get; set; } = string.Empty;

    public string GmailAddress { get; set; } = string.Empty;

    public byte[]? EncryptedRefreshToken { get; set; }

    public string? TokenKeyVersion { get; set; }

    public string[] GrantedScopes { get; set; } = [];

    public GmailConnectionStatus ConnectionStatus { get; set; }

    public DateTimeOffset? WatchExpirationAt { get; set; }

    public string? LastHistoryId { get; set; }

    public DateTimeOffset? LastSuccessfulSyncAt { get; set; }

    public string? LastSyncStatus { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;

    public ICollection<IngestedMessage> IngestedMessages { get; set; } = new List<IngestedMessage>();

    public SyncJob? SyncJob { get; set; }
}
