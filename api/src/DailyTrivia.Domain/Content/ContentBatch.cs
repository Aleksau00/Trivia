namespace DailyTrivia.Domain.Content;

public enum ContentBatchKind
{
    /// <summary>Explanations, answer checks and quality flags for existing questions (PRD §11.4 step 2).</summary>
    Enrichment,
}

public enum ContentBatchStatus
{
    /// <summary>Sent to the Message Batches API; results not collected yet.</summary>
    Submitted,

    /// <summary>Results applied to the questions.</summary>
    Collected,
}

/// <summary>One Message Batches job run by the content tool (PRD §11.6 "import and pipeline runs").</summary>
public sealed class ContentBatch
{
    public int Id { get; set; }

    public ContentBatchKind Kind { get; set; }

    public ContentBatchStatus Status { get; set; }

    /// <summary>The batch id at the Claude API (msgbatch_...).</summary>
    public required string ProviderBatchId { get; set; }

    public required string Model { get; set; }

    public required string Effort { get; set; }

    public List<int> QuestionIds { get; set; } = [];

    public int Succeeded { get; set; }

    public int Failed { get; set; }

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? CollectedAt { get; set; }
}
