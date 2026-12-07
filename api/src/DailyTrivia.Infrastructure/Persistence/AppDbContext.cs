using DailyTrivia.Domain.Configuration;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;
using DailyTrivia.Domain.Players;
using DailyTrivia.Domain.Topics;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();

    public DbSet<DailyTrio> DailyTrios => Set<DailyTrio>();

    public DbSet<ContentBatch> ContentBatches => Set<ContentBatch>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<DailyAttempt> DailyAttempts => Set<DailyAttempt>();

    public DbSet<DailyAttemptSlot> DailyAttemptSlots => Set<DailyAttemptSlot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // pg_trgm powers near-duplicate detection when importing questions (PRD §11.4).
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
