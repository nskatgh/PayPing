using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class TransactionEventConfiguration : IEntityTypeConfiguration<TransactionEvent>
{
    public void Configure(EntityTypeBuilder<TransactionEvent> builder)
    {
        builder.ToTable("transaction_events");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.TransactionId).HasColumnName("transaction_id").IsRequired();
        builder.Property(entity => entity.SourceMessageId).HasColumnName("source_message_id").IsRequired();
        builder.Property(entity => entity.EventType)
            .HasColumnName("event_type")
            .HasConversion(EnumTextConverter.Create<TransactionEventType>())
            .IsRequired();
        builder.Property(entity => entity.EventStatus)
            .HasColumnName("event_status")
            .HasConversion(EnumTextConverter.Create<TransactionStatus>())
            .IsRequired();
        builder.Property(entity => entity.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(entity => entity.EventAt).HasColumnName("event_at");
        builder.Property(entity => entity.ParserName).HasColumnName("parser_name").IsRequired();
        builder.Property(entity => entity.ParserVersion).HasColumnName("parser_version").IsRequired();
        builder.Property(entity => entity.Confidence).HasColumnName("confidence").HasPrecision(4, 3);
        builder.Property(entity => entity.EventFingerprint).HasColumnName("event_fingerprint").IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasOne(entity => entity.Transaction)
            .WithMany(transaction => transaction.Events)
            .HasForeignKey(entity => entity.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.SourceMessage)
            .WithMany(message => message.TransactionEvents)
            .HasForeignKey(entity => entity.SourceMessageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => new { entity.SourceMessageId, entity.EventFingerprint }).IsUnique();
        builder.HasIndex(entity => entity.TransactionId);
    }
}
