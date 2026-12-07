using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;
using DailyTrivia.Domain.Players;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DailyTrivia.Api.Features.Daily;

/// <summary>Thrown when there are not enough approved questions to build a daily.</summary>
public sealed class ContentUnavailableException(string message) : Exception(message);

/// <summary>
/// Turns a player's composition plan into concrete questions (PRD FR-D1, FR-D2): shared topic trios,
/// created the first time any player needs them, plus unshared extras for single-topic players.
/// </summary>
public sealed class DailyComposition(AppDbContext db, TimeProvider time)
{
    private static readonly Difficulty[] TrioDifficulties = [Difficulty.Easy, Difficulty.Medium, Difficulty.Hard];

    /// <summary>Builds (but does not save) a new attempt for the player and local date.</summary>
    public async Task<DailyAttempt> ComposeAsync(User user, DateOnly date, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        var plan = DailyComposer.Plan(user.InterestTopicIds, user.Id, date);

        var trios = new Dictionary<int, DailyTrio>();
        foreach (var topicId in plan.Where(p => !p.IsExtra).Select(p => p.TopicId).Distinct())
        {
            trios[topicId] = await GetOrCreateTrioAsync(topicId, date, ct);
        }

        var questionIds = new List<int>(plan.Count);
        foreach (var slot in plan)
        {
            questionIds.Add(slot.IsExtra
                ? await PickExtraAsync(user.Id, slot, questionIds, ct)
                : trios[slot.TopicId].QuestionIdFor(slot.Difficulty));
        }

        var questions = await db.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => questionIds.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, ct);

        var now = time.GetUtcNow();
        var attemptId = Guid.CreateVersion7(now);
        var random = new Random(DailyComposer.Seed(user.Id, date));
        return new DailyAttempt
        {
            Id = attemptId,
            UserId = user.Id,
            LocalDate = date,
            StartedAt = now,
            Slots =
            [
                .. plan.Select((slot, i) => new DailyAttemptSlot
                {
                    AttemptId = attemptId,
                    SlotIndex = slot.SlotIndex,
                    QuestionId = questionIds[i],
                    TopicId = slot.TopicId,
                    Difficulty = slot.Difficulty,
                    IsExtra = slot.IsExtra,
                    OptionOrder = OptionOrder(questions[questionIds[i]], random),
                }),
            ],
        };
    }

    /// <summary>Returns the topic's trio for the date, creating it from never-scheduled questions if needed.</summary>
    public async Task<DailyTrio> GetOrCreateTrioAsync(int topicId, DateOnly date, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var existing = await db.DailyTrios.AsNoTracking()
                .SingleOrDefaultAsync(t => t.Date == date && t.TopicId == topicId, ct);
            if (existing is not null)
            {
                return existing;
            }

            var scheduled = ScheduledQuestionIds(db.DailyTrios);
            var picks = new Dictionary<Difficulty, int>();
            foreach (var difficulty in TrioDifficulties)
            {
                var id = await db.Questions
                    .Where(q => q.TopicId == topicId && q.Difficulty == difficulty && q.Status == QuestionStatus.Approved)
                    .Where(q => !scheduled.Contains(q.Id))
                    .OrderBy(_ => EF.Functions.Random())
                    .Select(q => q.Id)
                    .FirstOrDefaultAsync(ct);
                picks[difficulty] = id != 0
                    ? id
                    : throw new ContentUnavailableException(
                        $"Topic {topicId} has no unscheduled approved {difficulty} question for {date:yyyy-MM-dd}.");
            }

            var trio = new DailyTrio
            {
                Date = date,
                TopicId = topicId,
                EasyQuestionId = picks[Difficulty.Easy],
                MediumQuestionId = picks[Difficulty.Medium],
                HardQuestionId = picks[Difficulty.Hard],
            };
            db.DailyTrios.Add(trio);
            try
            {
                await db.SaveChangesAsync(ct);
                db.Entry(trio).State = EntityState.Detached;
                return trio;
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // Another request created this trio, or took one of the picked questions, first. Try again.
                db.Entry(trio).State = EntityState.Detached;
            }
        }

        throw new ContentUnavailableException($"Could not create the trio for topic {topicId} on {date:yyyy-MM-dd}.");
    }

    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>
    /// An unshared extra for a single-topic player (PRD FR-D1, k = 1): an approved question of the slot's topic and
    /// difficulty that the player has never had and that no trio holds, unless that trio's date is practice-eligible (FR-P4).
    /// </summary>
    private async Task<int> PickExtraAsync(Guid userId, DailySlotPlan slot, List<int> alreadyPicked, CancellationToken ct)
    {
        var eligibleUpTo = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime.AddHours(-36));
        var reserved = ScheduledQuestionIds(db.DailyTrios.Where(t => t.Date > eligibleUpTo));
        var seen = from s in db.DailyAttemptSlots
                   join a in db.DailyAttempts on s.AttemptId equals a.Id
                   where a.UserId == userId
                   select s.QuestionId;
        var picked = alreadyPicked.ToArray();

        var id = await db.Questions
            .Where(q => q.TopicId == slot.TopicId && q.Difficulty == slot.Difficulty && q.Status == QuestionStatus.Approved)
            .Where(q => !reserved.Contains(q.Id) && !seen.Contains(q.Id) && !picked.Contains(q.Id))
            .OrderBy(_ => EF.Functions.Random())
            .Select(q => q.Id)
            .FirstOrDefaultAsync(ct);

        return id != 0
            ? id
            : throw new ContentUnavailableException(
                $"Topic {slot.TopicId} has no unseen approved {slot.Difficulty} question to use as an extra.");
    }

    /// <summary>Ids of the questions held by the given trios (any difficulty).</summary>
    public static IQueryable<int> ScheduledQuestionIds(IQueryable<DailyTrio> trios) =>
        trios.Select(t => t.EasyQuestionId)
            .Concat(trios.Select(t => t.MediumQuestionId))
            .Concat(trios.Select(t => t.HardQuestionId));

    /// <summary>Multiple-choice options are shuffled per player (PRD FR-D4); True/False keeps its natural order.</summary>
    private static List<int> OptionOrder(Question question, Random random)
    {
        var ids = question.Options.OrderBy(o => o.SortOrder).Select(o => o.Id).ToList();
        if (question.Type == QuestionType.MultipleChoice)
        {
            for (var i = ids.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (ids[i], ids[j]) = (ids[j], ids[i]);
            }
        }

        return ids;
    }
}
