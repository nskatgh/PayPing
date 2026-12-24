using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("consent_records");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(entity => entity.Purpose).HasColumnName("purpose").IsRequired();
        builder.Property(entity => entity.PolicyVersion).HasColumnName("policy_version").IsRequired();
        builder.Property(entity => entity.GrantedAt).HasColumnName("granted_at").IsRequired();
        builder.Property(entity => entity.RevokedAt).HasColumnName("revoked_at");

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.ConsentRecords)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => new { entity.UserId, entity.Purpose, entity.PolicyVersion });
    }
}
