using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using DailyTrivia.Infrastructure.Seed;

namespace DailyTrivia.Api.Tests.Domain;

public class DevSeedTests
{
    [Fact]
    public void Dev_seed_covers_every_topic_and_difficulty_with_valid_questions()
    {
        var seed = DevQuestionSeeder.Load();

        foreach (var topic in TopicCatalog.LaunchTopics)
        {
            foreach (var difficulty in Enum.GetValues<Difficulty>())
            {
                Assert.True(
                    seed.Count(q => q.Topic == topic.Slug && q.Difficulty == difficulty) >= 2,
                    $"{topic.Slug}/{difficulty} needs at least two questions.");
            }
        }

        Assert.All(seed, q =>
        {
            Assert.Equal(q.Type == QuestionType.TrueFalse ? 2 : 4, q.Options.Count);
            Assert.InRange(q.Answer, 0, q.Options.Count - 1);
            Assert.InRange(q.Prompt.Length, 1, Question.MaxPromptLength);
            Assert.InRange(q.Explanation.Length, 1, Question.MaxExplanationLength);
            Assert.Equal(q.Options.Count, q.Options.Distinct().Count());
        });
        Assert.Equal(seed.Count, seed.Select(q => q.Prompt).Distinct().Count());
    }
}
