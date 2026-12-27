using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Domain.Entities;

public sealed class User
{
    public Guid Id { get; set; }

    public string FirebaseUid { get; set; } = string.Empty;

    public string? Email { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public UserStatus Status { get; set; }

    public ICollection<GmailAccount> GmailAccounts { get; set; } = new List<GmailAccount>();

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();

    public ICollection<Device> Devices { get; set; } = new List<Device>();

    public ICollection<NotificationOutboxItem> NotificationOutboxItems { get; set; } = new List<NotificationOutboxItem>();

    public ICollection<OAuthState> OAuthStates { get; set; } = new List<OAuthState>();

    public ICollection<ConsentRecord> ConsentRecords { get; set; } = new List<ConsentRecord>();

    public ICollection<AuditEvent> AuditEvents { get; set; } = new List<AuditEvent>();

    public NotificationPreference? NotificationPreference { get; set; }
}
