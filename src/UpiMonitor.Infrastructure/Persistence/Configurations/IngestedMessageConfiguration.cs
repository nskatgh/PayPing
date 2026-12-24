using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Infrastructure.Persistence.Configurations;

internal sealed class IngestedMessageConfiguration : IEntityTypeConfiguration<IngestedMessage>
{
    public void Configure(EntityTypeBuilder<IngestedMessage> builder)
    {
        builder.ToTable("ingested_messages");
        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.GmailAccountId).HasColumnName("gmail_account_id").IsRequired();
        builder.Property(entity => entity.GmailMessageId).HasColumnName("gmail_message_id").IsRequired();
        builder.Property(entity => entity.GmailThreadId).HasColumnName("gmail_thread_id");
        builder.Property(entity => entity.InternalDate).HasColumnName("internal_date");
        builder.Property(entity => entity.SenderDomain).HasColumnName("sender_domain");
        builder.Property(entity => entity.SubjectFingerprint).HasColumnName("subject_fingerprint");
        builder.Property(entity => entity.Classification)
            .HasColumnName("classification")
            .HasConversion(EnumTextConverter.Create<MessageClassification>())
            .IsRequired();
        builder.Property(entity => entity.ParserName).HasColumnName("parser_name");
        builder.Property(entity => entity.ParserVersion).HasColumnName("parser_version");
        builder.Property(entity => entity.ProcessingStatus)
            .HasColumnName("processing_status")
            .HasConversion(EnumTextConverter.Create<MessageProcessingStatus>())
            .IsRequired();
        builder.Property(entity => entity.FailureCode).HasColumnName("failure_code");
        builder.Property(entity => entity.ProcessedAt).HasColumnName("processed_at");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasOne(entity => entity.GmailAccount)
            .WithMany(account => account.IngestedMessages)
            .HasForeignKey(entity => entity.GmailAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(entity => new { entity.GmailAccountId, entity.GmailMessageId }).IsUnique();
    }
}
