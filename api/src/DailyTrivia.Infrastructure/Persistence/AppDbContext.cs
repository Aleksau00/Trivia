using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();

    public DbSet<ContentBatch> ContentBatches => Set<ContentBatch>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // pg_trgm powers near-duplicate detection when importing questions (PRD §11.4).
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
