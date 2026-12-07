using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DailyTrivia.Infrastructure.Persistence.Configurations;

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("questions");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(10);
        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.Origin).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.Prompt).HasMaxLength(Question.MaxPromptLength);
        builder.Property(q => q.Explanation).HasMaxLength(500);
        builder.Property(q => q.SourceUrl).HasMaxLength(500);
        builder.Property(q => q.Attribution).HasMaxLength(200);
        builder.Property(q => q.ExternalId).HasMaxLength(100);
        builder.Property(q => q.Language).HasMaxLength(10);

        builder.HasOne<Topic>().WithMany().HasForeignKey(q => q.TopicId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(q => q.Options).WithOne().HasForeignKey(o => o.QuestionId).OnDelete(DeleteBehavior.Cascade);

        // Claude's enrichment notes, kept as one jsonb document (PRD §11.4 step 2).
        builder.OwnsOne(q => q.AiReview, review =>
        {
            review.ToJson("ai_review");
            review.Property(r => r.Verdict).HasConversion<string>();
            review.Property(r => r.EstimatedDifficulty).HasConversion<string>();
            review.PrimitiveCollection(r => r.Issues).ElementType().HasConversion<string>();
            review.OwnsMany(r => r.WeakDistractors);
        });

        builder.HasIndex(q => new { q.TopicId, q.Difficulty, q.Status });
        builder.HasIndex(q => new { q.Origin, q.ExternalId }).IsUnique().HasFilter("external_id IS NOT NULL");
    }
}

internal sealed class QuestionOptionConfiguration : IEntityTypeConfiguration<QuestionOption>
{
    public void Configure(EntityTypeBuilder<QuestionOption> builder)
    {
        builder.ToTable("question_options");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Text).HasMaxLength(QuestionOption.MaxTextLength);
    }
}

internal sealed class DailyTrioConfiguration : IEntityTypeConfiguration<DailyTrio>
{
    public void Configure(EntityTypeBuilder<DailyTrio> builder)
    {
        builder.ToTable("daily_trios");
        builder.HasKey(t => new { t.Date, t.TopicId });

        builder.HasOne<Topic>().WithMany().HasForeignKey(t => t.TopicId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Question>().WithMany().HasForeignKey(t => t.EasyQuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Question>().WithMany().HasForeignKey(t => t.MediumQuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Question>().WithMany().HasForeignKey(t => t.HardQuestionId).OnDelete(DeleteBehavior.Restrict);

        // A question is used as a daily at most once (PRD §11.2).
        builder.HasIndex(t => t.EasyQuestionId).IsUnique();
        builder.HasIndex(t => t.MediumQuestionId).IsUnique();
        builder.HasIndex(t => t.HardQuestionId).IsUnique();
    }
}

internal sealed class ContentBatchConfiguration : IEntityTypeConfiguration<ContentBatch>
{
    public void Configure(EntityTypeBuilder<ContentBatch> builder)
    {
        builder.ToTable("content_batches");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.ProviderBatchId).HasMaxLength(100);
        builder.Property(b => b.Model).HasMaxLength(100);
        builder.Property(b => b.Effort).HasMaxLength(20);
        builder.HasIndex(b => b.ProviderBatchId).IsUnique();
        builder.HasIndex(b => b.Status);
    }
}
