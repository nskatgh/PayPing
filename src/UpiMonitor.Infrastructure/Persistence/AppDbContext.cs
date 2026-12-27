using Microsoft.EntityFrameworkCore;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<GmailAccount> GmailAccounts => Set<GmailAccount>();

    public DbSet<IngestedMessage> IngestedMessages => Set<IngestedMessage>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<TransactionEvent> TransactionEvents => Set<TransactionEvent>();

    public DbSet<Device> Devices => Set<Device>();

    public DbSet<NotificationOutboxItem> NotificationOutbox => Set<NotificationOutboxItem>();

    public DbSet<OAuthState> OAuthStates => Set<OAuthState>();

    public DbSet<SyncJob> SyncJobs => Set<SyncJob>();

    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
