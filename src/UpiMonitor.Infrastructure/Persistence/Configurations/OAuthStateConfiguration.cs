using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class OAuthStateConfiguration : IEntityTypeConfiguration<OAuthState>
{
    public void Configure(EntityTypeBuilder<OAuthState> builder)
    {
        builder.ToTable("oauth_states");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(entity => entity.StateHash).HasColumnName("state_hash").IsRequired();
        builder.Property(entity => entity.CodeVerifierEncrypted).HasColumnName("code_verifier_encrypted");
        builder.Property(entity => entity.CodeVerifierKeyVersion).HasColumnName("code_verifier_key_version");
        builder.Property(entity => entity.ExpiresAt).HasColumnName("expires_at").IsRequired();
        builder.Property(entity => entity.ConsumedAt).HasColumnName("consumed_at");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.OAuthStates)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => entity.StateHash).IsUnique();
        builder.HasIndex(entity => entity.ExpiresAt);
    }
}
