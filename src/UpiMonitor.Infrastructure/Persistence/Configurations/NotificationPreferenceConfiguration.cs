using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("notification_preferences");
        builder.HasKey(entity => entity.UserId);

        builder.Property(entity => entity.UserId).HasColumnName("user_id");
        builder.Property(entity => entity.NotifyCredits).HasColumnName("notify_credits").IsRequired();
        builder.Property(entity => entity.NotifyDebits).HasColumnName("notify_debits").IsRequired();
        builder.Property(entity => entity.NotifyStatusUpdates).HasColumnName("notify_status_updates").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasOne(entity => entity.User)
            .WithOne(user => user.NotificationPreference)
            .HasForeignKey<NotificationPreference>(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
