namespace DailyTrivia.Domain.Players;

/// <summary>Generates friendly guest names such as "Curious Otter 4821" (PRD FR-L3).</summary>
public static class DisplayNameGenerator
{
    private static readonly string[] Adjectives =
    [
        "Bold", "Brave", "Bright", "Calm", "Clever", "Curious", "Eager", "Jolly", "Keen", "Lucky",
        "Merry", "Nimble", "Plucky", "Quick", "Sharp", "Sunny", "Swift", "Wise", "Witty", "Zesty",
    ];

    private static readonly string[] Animals =
    [
        "Badger", "Bison", "Dolphin", "Falcon", "Fox", "Gecko", "Heron", "Ibis", "Koala", "Lemur",
        "Lynx", "Marten", "Otter", "Owl", "Panda", "Puffin", "Raven", "Tiger", "Wombat", "Yak",
    ];

    public static string Generate(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var adjective = Adjectives[random.Next(Adjectives.Length)];
        var animal = Animals[random.Next(Animals.Length)];
        return $"{adjective} {animal} {random.Next(1000, 10000)}";
    }
}
