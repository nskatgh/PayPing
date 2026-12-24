using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class SyncJobConfiguration : IEntityTypeConfiguration<SyncJob>
{
    public void Configure(EntityTypeBuilder<SyncJob> builder)
    {
        builder.ToTable("sync_jobs");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.GmailAccountId).HasColumnName("gmail_account_id").IsRequired();
        builder.Property(entity => entity.Status)
            .HasColumnName("status")
            .HasConversion(EnumTextConverter.Create<SyncJobStatus>())
            .IsRequired();
        builder.Property(entity => entity.LeaseOwner).HasColumnName("lease_owner");
        builder.Property(entity => entity.LeaseExpiresAt).HasColumnName("lease_expires_at");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasOne(entity => entity.GmailAccount)
            .WithOne(account => account.SyncJob)
            .HasForeignKey<SyncJob>(entity => entity.GmailAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => entity.GmailAccountId).IsUnique();
    }
}
