using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("devices");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(entity => entity.Platform)
            .HasColumnName("platform")
            .HasConversion(EnumTextConverter.Create<DevicePlatform>())
            .IsRequired();
        builder.Property(entity => entity.FcmToken).HasColumnName("fcm_token").IsRequired();
        builder.Property(entity => entity.TokenHash).HasColumnName("token_hash").IsRequired();
        builder.Property(entity => entity.AppVersion).HasColumnName("app_version");
        builder.Property(entity => entity.LastSeenAt).HasColumnName("last_seen_at").IsRequired();
        builder.Property(entity => entity.Status)
            .HasColumnName("status")
            .HasConversion(EnumTextConverter.Create<DeviceStatus>())
            .IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.Devices)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => entity.TokenHash).IsUnique();
        builder.HasIndex(entity => entity.UserId);
    }
}
