using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class NotificationOutboxItemConfiguration : IEntityTypeConfiguration<NotificationOutboxItem>
{
    public void Configure(EntityTypeBuilder<NotificationOutboxItem> builder)
    {
        builder.ToTable("notification_outbox");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(entity => entity.DeviceId).HasColumnName("device_id");
        builder.Property(entity => entity.TransactionId).HasColumnName("transaction_id");
        builder.Property(entity => entity.TransactionEventId).HasColumnName("transaction_event_id");
        builder.Property(entity => entity.NotificationType).HasColumnName("notification_type").IsRequired();
        builder.Property(entity => entity.DedupeKey).HasColumnName("dedupe_key").IsRequired();
        builder.Property(entity => entity.PayloadVersion).HasColumnName("payload_version").IsRequired();
        builder.Property(entity => entity.Status)
            .HasColumnName("status")
            .HasConversion(EnumTextConverter.Create<OutboxStatus>())
            .IsRequired();
        builder.Property(entity => entity.AttemptCount).HasColumnName("attempt_count").IsRequired();
        builder.Property(entity => entity.NextAttemptAt).HasColumnName("next_attempt_at").IsRequired();
        builder.Property(entity => entity.LastErrorCode).HasColumnName("last_error_code");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.SentAt).HasColumnName("sent_at");

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.NotificationOutboxItems)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.Device)
            .WithMany()
            .HasForeignKey(entity => entity.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.Transaction)
            .WithMany()
            .HasForeignKey(entity => entity.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.TransactionEvent)
            .WithMany()
            .HasForeignKey(entity => entity.TransactionEventId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => entity.DedupeKey).IsUnique();
        builder.HasIndex(entity => new { entity.Status, entity.NextAttemptAt });
    }
}
