using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;
using DailyTrivia.Domain.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DailyTrivia.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.DisplayName).HasMaxLength(User.MaxDisplayNameLength);
        builder.HasIndex(u => u.DisplayName).IsUnique();
        builder.Property(u => u.TimeZoneId).HasMaxLength(64);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TokenHash).HasMaxLength(64);
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DailyAttemptConfiguration : IEntityTypeConfiguration<DailyAttempt>
{
    public void Configure(EntityTypeBuilder<DailyAttempt> builder)
    {
        builder.ToTable("daily_attempts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(a => a.CurrentSlot);

        // One attempt per player per local date (PRD FR-D3).
        builder.HasIndex(a => new { a.UserId, a.LocalDate }).IsUnique();

        // Leaderboard queries rank completed attempts by date (PRD FR-L1).
        builder.HasIndex(a => new { a.LocalDate, a.Status, a.Score });

        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(a => a.Slots).WithOne().HasForeignKey(s => s.AttemptId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DailyAttemptSlotConfiguration : IEntityTypeConfiguration<DailyAttemptSlot>
{
    public void Configure(EntityTypeBuilder<DailyAttemptSlot> builder)
    {
        builder.ToTable("daily_attempt_slots");
        builder.HasKey(s => new { s.AttemptId, s.SlotIndex });
        builder.Property(s => s.Difficulty).HasConversion<string>().HasMaxLength(10);

        // Concurrency tokens: two racing requests can't both deliver or both answer the same slot.
        builder.Property(s => s.DeliveredAt).IsConcurrencyToken();
        builder.Property(s => s.AnsweredAt).IsConcurrencyToken();
        builder.HasOne<Question>().WithMany().HasForeignKey(s => s.QuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => s.QuestionId);
    }
}
