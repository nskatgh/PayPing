using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class GmailAccountConfiguration : IEntityTypeConfiguration<GmailAccount>
{
    public void Configure(EntityTypeBuilder<GmailAccount> builder)
    {
        builder.ToTable("gmail_accounts");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(entity => entity.GoogleSubject).HasColumnName("google_subject").IsRequired();
        builder.Property(entity => entity.GmailAddress).HasColumnName("gmail_address").IsRequired();
        builder.Property(entity => entity.EncryptedRefreshToken).HasColumnName("encrypted_refresh_token");
        builder.Property(entity => entity.TokenKeyVersion).HasColumnName("token_key_version");
        builder.Property(entity => entity.GrantedScopes).HasColumnName("granted_scopes").IsRequired();
        builder.Property(entity => entity.ConnectionStatus)
            .HasColumnName("connection_status")
            .HasConversion(EnumTextConverter.Create<GmailConnectionStatus>())
            .IsRequired();
        builder.Property(entity => entity.WatchExpirationAt).HasColumnName("watch_expiration_at");
        builder.Property(entity => entity.LastHistoryId).HasColumnName("last_history_id");
        builder.Property(entity => entity.LastSuccessfulSyncAt).HasColumnName("last_successful_sync_at");
        builder.Property(entity => entity.LastSyncStatus).HasColumnName("last_sync_status");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.GmailAccounts)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => new { entity.UserId, entity.ConnectionStatus })
            .HasDatabaseName("ix_gmail_accounts_user_id_connection_status");
        builder.HasIndex(entity => entity.UserId)
            .IsUnique()
            .HasFilter("connection_status = 'connected'")
            .HasDatabaseName("ix_gmail_accounts_user_id_connected");
    }
}
