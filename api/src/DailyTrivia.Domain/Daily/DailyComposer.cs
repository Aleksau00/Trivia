using System.Security.Cryptography;
using System.Text;
using DailyTrivia.Domain.Content;

namespace DailyTrivia.Domain.Daily;

/// <summary>One planned Daily Challenge slot: which topic fills it and whether it is a shared trio question.</summary>
public sealed record DailySlotPlan(int SlotIndex, int TopicId, Difficulty Difficulty, bool IsExtra);

/// <summary>
/// Decides which topic fills each Daily Challenge slot for a player and date (PRD FR-D1, FR-D2).
/// Pure and deterministic: the same player, date and interests always give the same plan.
/// </summary>
public static class DailyComposer
{
    public const int SlotCount = 5;

    /// <summary>Slot difficulties in play order: E, E, M, M, H.</summary>
    public static IReadOnlyList<Difficulty> SlotDifficulties { get; } =
        [Difficulty.Easy, Difficulty.Easy, Difficulty.Medium, Difficulty.Medium, Difficulty.Hard];

    public static IReadOnlyList<DailySlotPlan> Plan(IEnumerable<int> interestTopicIds, Guid userId, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(interestTopicIds);
        var topics = interestTopicIds.Distinct().Order().ToList();
        if (topics.Count == 0)
        {
            throw new ArgumentException("At least one interest topic is required.", nameof(interestTopicIds));
        }

        var random = new Random(Seed(userId, date));
        Shuffle(topics, random);

        // k = 1: S1, S3, S5 come from the topic's trio; S2 and S4 are unshared extras.
        if (topics.Count == 1)
        {
            return
            [
                .. SlotDifficulties.Select((difficulty, slot) =>
                    new DailySlotPlan(slot, topics[0], difficulty, IsExtra: slot is 1 or 3)),
            ];
        }

        // k ≥ 5: five distinct topics, one slot each. k = 2–4: spread as evenly as possible.
        // Round-robin order (e.g. k=2 → A,B,A,B,A) never gives a topic two slots of the same difficulty,
        // because equal-difficulty slots are adjacent and a topic only repeats after every other topic.
        var chosen = topics.Take(SlotCount).ToList();
        var counts = chosen.Select((_, i) => (SlotCount / chosen.Count) + (i < SlotCount % chosen.Count ? 1 : 0)).ToList();
        var order = new List<int>(SlotCount);
        for (var round = 0; order.Count < SlotCount; round++)
        {
            order.AddRange(chosen.Where((_, i) => counts[i] > round));
        }

        return [.. order.Select((topic, slot) => new DailySlotPlan(slot, topic, SlotDifficulties[slot], IsExtra: false))];
    }

    /// <summary>A stable seed for a player and date (stable across processes, unlike string.GetHashCode).</summary>
    public static int Seed(Guid userId, DateOnly date)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{date:yyyy-MM-dd}"));
        return BitConverter.ToInt32(bytes, 0);
    }

    private static void Shuffle<T>(List<T> items, Random random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
