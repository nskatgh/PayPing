using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("transactions");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(entity => entity.Direction)
            .HasColumnName("direction")
            .HasConversion(EnumTextConverter.Create<TransactionDirection>())
            .IsRequired();
        builder.Property(entity => entity.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(entity => entity.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsFixedLength()
            .HasDefaultValue("INR")
            .IsRequired();
        builder.Property(entity => entity.CurrentStatus)
            .HasColumnName("current_status")
            .HasConversion(EnumTextConverter.Create<TransactionStatus>())
            .IsRequired();
        builder.Property(entity => entity.CounterpartyName).HasColumnName("counterparty_name");
        builder.Property(entity => entity.CounterpartyUpiIdEncrypted).HasColumnName("counterparty_upi_id_encrypted");
        builder.Property(entity => entity.MaskedAccountIdentifier).HasColumnName("masked_account_identifier");
        builder.Property(entity => entity.BankName).HasColumnName("bank_name");
        builder.Property(entity => entity.UtrReference).HasColumnName("utr_reference");
        builder.Property(entity => entity.TransactionAt).HasColumnName("transaction_at");
        builder.Property(entity => entity.FirstDetectedAt).HasColumnName("first_detected_at").IsRequired();
        builder.Property(entity => entity.LastUpdatedAt).HasColumnName("last_updated_at").IsRequired();
        builder.Property(entity => entity.Confidence).HasColumnName("confidence").HasPrecision(4, 3);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.Transactions)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => new { entity.UserId, entity.TransactionAt });
        builder.HasIndex(entity => new { entity.UserId, entity.UtrReference });
    }
}
