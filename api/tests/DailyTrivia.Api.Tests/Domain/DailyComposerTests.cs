using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;

namespace DailyTrivia.Api.Tests.Domain;

/// <summary>PRD FR-D1 and FR-D2: composition rules for every possible set of interests.</summary>
public class DailyComposerTests
{
    private static readonly Difficulty[] ExpectedDifficulties =
        [Difficulty.Easy, Difficulty.Easy, Difficulty.Medium, Difficulty.Medium, Difficulty.Hard];

    private static readonly Guid[] Players =
        [Guid.Parse("0195f0b2-1111-7000-8000-000000000001"), Guid.Parse("0195f0b2-2222-7000-8000-000000000002")];

    private static readonly DateOnly[] Dates = [new(2026, 12, 7), new(2027, 1, 1), new(2027, 2, 28)];

    public static TheoryData<int[]> AllInterestSets()
    {
        var data = new TheoryData<int[]>();
        for (var mask = 1; mask < 256; mask++)
        {
            data.Add([.. Enumerable.Range(1, 8).Where(topic => (mask & (1 << (topic - 1))) != 0)]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllInterestSets))]
    public void Plan_follows_the_composition_rules(int[] interests)
    {
        foreach (var player in Players)
        {
            foreach (var date in Dates)
            {
                var plan = DailyComposer.Plan(interests, player, date);

                Assert.Equal(5, plan.Count);
                Assert.Equal(ExpectedDifficulties, plan.Select(s => s.Difficulty));
                Assert.Equal([0, 1, 2, 3, 4], plan.Select(s => s.SlotIndex));
                Assert.All(plan, s => Assert.Contains(s.TopicId, interests));

                if (interests.Length == 1)
                {
                    Assert.Equal([false, true, false, true, false], plan.Select(s => s.IsExtra));
                    continue;
                }

                Assert.All(plan, s => Assert.False(s.IsExtra));

                // No topic gets two slots of the same difficulty, so every slot maps to a distinct trio question.
                Assert.Equal(5, plan.Select(s => (s.TopicId, s.Difficulty)).Distinct().Count());

                var counts = plan.GroupBy(s => s.TopicId).Select(g => g.Count()).OrderDescending().ToList();
                var expected = interests.Length switch
                {
                    2 => [3, 2],
                    3 => [2, 2, 1],
                    4 => [2, 1, 1, 1],
                    _ => new List<int> { 1, 1, 1, 1, 1 },
                };
                Assert.Equal(expected, counts);
            }
        }
    }

    [Fact]
    public void Plan_is_deterministic_for_a_player_and_date()
    {
        int[] interests = [1, 2, 3, 4, 5, 6, 7, 8];

        var first = DailyComposer.Plan(interests, Players[0], Dates[0]);
        var again = DailyComposer.Plan([.. interests.Reverse()], Players[0], Dates[0]);

        Assert.Equal(first, again);
    }

    [Fact]
    public void Plan_varies_across_dates()
    {
        int[] interests = [1, 2, 3, 4, 5, 6, 7, 8];

        var topicSets = Enumerable.Range(0, 30)
            .Select(day => string.Join(',', DailyComposer.Plan(interests, Players[0], Dates[0].AddDays(day)).Select(s => s.TopicId)))
            .Distinct()
            .Count();

        Assert.True(topicSets > 1);
    }

    [Fact]
    public void Plan_rejects_empty_interests() =>
        Assert.Throws<ArgumentException>(() => DailyComposer.Plan([], Players[0], Dates[0]));
}
