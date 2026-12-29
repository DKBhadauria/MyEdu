using AiInterviewCoach.Domain.Common;
using AiInterviewCoach.Domain.Questions;

namespace AiInterviewCoach.Domain.Entities;

public enum InterviewStatus { InProgress = 0, Completed = 1 }

/// <summary>
/// A persisted interview. Holds the planned questions, answers and evaluations so that the agent
/// never loses interview context between requests.
/// </summary>
public sealed class InterviewSession : Entity
{
    public const int MaxFollowUpsPerQuestion = 1;
    private const int SortStep = 100;

    private readonly List<InterviewSessionQuestion> _questions = [];

    public Guid CandidateId { get; private set; }
    public Guid? JobDescriptionId { get; private set; }
    public InterviewMode Mode { get; private set; }
    public string? FocusTechnology { get; private set; }
    public InterviewStatus Status { get; private set; } = InterviewStatus.InProgress;
    public DateTime StartedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; private set; }
    /// <summary>Overall score 0-100 (set on completion).</summary>
    public double? OverallScore { get; private set; }

    public IReadOnlyCollection<InterviewSessionQuestion> Questions => _questions.AsReadOnly();

    private InterviewSession() { } // EF Core

    public InterviewSession(Guid candidateId, InterviewMode mode, Guid? jobDescriptionId, string? focusTechnology)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));
        CandidateId = candidateId;
        Mode = mode;
        JobDescriptionId = jobDescriptionId;
        FocusTechnology = focusTechnology?.Trim();
    }

    public int PlannedQuestionCount => _questions.Count(q => !q.IsFollowUp);
    public int AnsweredMainQuestionCount => _questions.Count(q => !q.IsFollowUp && q.AnsweredAt is not null);

    /// <summary>The next unanswered question (follow-ups sort directly after their parent).</summary>
    public InterviewSessionQuestion? CurrentQuestion =>
        Status == InterviewStatus.Completed ? null : _questions.Where(q => q.AnsweredAt is null).OrderBy(q => q.SortKey).FirstOrDefault();

    public InterviewSessionQuestion AddPlannedQuestion(InterviewQuestion q, string reason)
    {
        var row = new InterviewSessionQuestion(
            (PlannedQuestionCount + 1) * SortStep, q.QuestionId, q.Technology, q.Category.ToString(), q.Difficulty.ToString(),
            q.Text, q.ExpectedTopics, q.FollowUpTopics, reason, isFollowUp: false, parentRowId: null,
            q.Coding is null ? null : System.Text.Json.JsonSerializer.Serialize(q.Coding));
        _questions.Add(row);
        return row;
    }

    public void MarkAsked(InterviewSessionQuestion row)
    {
        if (row.AskedAt is null) row.MarkAsked();
    }

    public void RecordAnswer(InterviewSessionQuestion row, string answer, double score, string evaluationJson)
    {
        if (Status == InterviewStatus.Completed) throw new InvalidOperationException("Interview is already completed.");
        if (!_questions.Contains(row)) throw new InvalidOperationException("Question not found in this interview.");
        if (!ReferenceEquals(CurrentQuestion, row)) throw new InvalidOperationException("Only the current question can be answered.");
        row.RecordAnswer(answer, score, evaluationJson);
        MarkUpdated();
    }

    public bool CanAddFollowUp(InterviewSessionQuestion parent) =>
        !parent.IsFollowUp && _questions.Count(q => q.ParentRowId == parent.Id) < MaxFollowUpsPerQuestion;

    public InterviewSessionQuestion AddFollowUp(InterviewSessionQuestion parent, string text, IReadOnlyList<string> expectedTopics)
    {
        if (!CanAddFollowUp(parent)) throw new InvalidOperationException("Follow-up limit reached for this question.");
        var row = new InterviewSessionQuestion(
            parent.SortKey + 1, $"followup-{parent.QuestionId}", parent.Technology, parent.Category, parent.Difficulty,
            text, expectedTopics, [], "Follow-up based on your previous answer.", isFollowUp: true, parentRowId: parent.Id);
        _questions.Add(row);
        return row;
    }

    /// <summary>Completes the interview once every planned question (and any follow-up) is answered.</summary>
    public bool TryComplete()
    {
        if (Status == InterviewStatus.Completed) return true;
        if (_questions.Count == 0 || _questions.Any(q => q.AnsweredAt is null)) return false;

        var scores = _questions.Where(q => q.Score.HasValue).Select(q => q.Score!.Value).ToList();
        OverallScore = scores.Count == 0 ? 0 : Math.Round(scores.Average() * 10, 1);
        Status = InterviewStatus.Completed;
        CompletedAt = DateTime.UtcNow;
        MarkUpdated();
        return true;
    }
}

public sealed class InterviewSessionQuestion : Entity
{
    public Guid InterviewSessionId { get; private set; }
    public int SortKey { get; private set; }
    public string QuestionId { get; private set; } = string.Empty;
    public string Technology { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string Difficulty { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
    public string ExpectedTopicsJson { get; private set; } = "[]";
    public string FollowUpTopicsJson { get; private set; } = "[]";
    public string Reason { get; private set; } = string.Empty;
    public bool IsFollowUp { get; private set; }
    public Guid? ParentRowId { get; private set; }
    public DateTime? AskedAt { get; private set; }
    public string? AnswerText { get; private set; }
    public DateTime? AnsweredAt { get; private set; }
    /// <summary>Score 0-10.</summary>
    public double? Score { get; private set; }
    public string? EvaluationJson { get; private set; }
    public string? CodingProblemJson { get; private set; }

    private InterviewSessionQuestion() { } // EF Core

    internal InterviewSessionQuestion(int sortKey, string questionId, string technology, string category, string difficulty,
        string text, IReadOnlyList<string> expected, IReadOnlyList<string> followUps, string reason, bool isFollowUp, Guid? parentRowId,
        string? codingProblemJson = null)
    {
        Id = Guid.Empty; // let EF Core treat this as a new row when attached to a tracked session
        SortKey = sortKey;
        QuestionId = questionId;
        Technology = technology;
        Category = category;
        Difficulty = difficulty;
        Text = text;
        ExpectedTopicsJson = System.Text.Json.JsonSerializer.Serialize(expected);
        FollowUpTopicsJson = System.Text.Json.JsonSerializer.Serialize(followUps);
        Reason = reason;
        IsFollowUp = isFollowUp;
        ParentRowId = parentRowId;
        CodingProblemJson = codingProblemJson;
    }

    public IReadOnlyList<string> ExpectedTopics => Deserialize(ExpectedTopicsJson);

    /// <summary>True for a planned (non-follow-up) programming-style question whose answer is code.</summary>
    public bool IsCodingQuestion => !IsFollowUp && Category is "Programming" or "Debugging" or "Optimization";

    public AiInterviewCoach.Domain.Questions.CodingProblem? Coding => CodingProblemJson is null ? null
        : System.Text.Json.JsonSerializer.Deserialize<AiInterviewCoach.Domain.Questions.CodingProblem>(CodingProblemJson);
    public IReadOnlyList<string> FollowUpTopics => Deserialize(FollowUpTopicsJson);

    internal void MarkAsked() => AskedAt = DateTime.UtcNow;

    internal void RecordAnswer(string answer, double score, string evaluationJson)
    {
        AskedAt ??= DateTime.UtcNow;
        AnswerText = answer;
        AnsweredAt = DateTime.UtcNow;
        Score = Math.Clamp(score, 0, 10);
        EvaluationJson = evaluationJson;
        MarkUpdated();
    }

    private static IReadOnlyList<string> Deserialize(string json) =>
        System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? [];
}
