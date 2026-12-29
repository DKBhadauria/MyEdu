using AiInterviewCoach.Domain.Common;

namespace AiInterviewCoach.Domain.Entities;

/// <summary>One completed-interview evaluation kept in the rolling last-five memory window. Scores are 0-100; null = category not covered.</summary>
public sealed class CandidateEvaluationMemory : Entity
{
    public Guid CandidateId { get; private set; }
    public Guid InterviewId { get; private set; }
    public DateTime EvaluationDate { get; private set; }
    public double OverallScore { get; private set; }
    public double? TechnicalScore { get; private set; }
    public double? CodingScore { get; private set; }
    public double? ArchitectureScore { get; private set; }
    public double? SystemDesignScore { get; private set; }
    public double? CloudScore { get; private set; }
    public double? AiScore { get; private set; }
    public double? CommunicationScore { get; private set; }
    public double? ConfidenceScore { get; private set; }
    public int QuestionsAttempted { get; private set; }
    public int QuestionsAnsweredCorrectly { get; private set; }
    public int WeakTopicCount { get; private set; }
    public int StrongTopicCount { get; private set; }
    public int? DurationSeconds { get; private set; }

    private CandidateEvaluationMemory() { } // EF Core

    public CandidateEvaluationMemory(
        Guid candidateId, Guid interviewId, DateTime evaluationDate, double overallScore,
        double? technical, double? coding, double? architecture, double? systemDesign, double? cloud, double? ai,
        double? communication, double? confidence,
        int questionsAttempted, int questionsAnsweredCorrectly, int weakTopicCount, int strongTopicCount, int? durationSeconds)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));
        if (interviewId == Guid.Empty) throw new ArgumentException("InterviewId cannot be empty.", nameof(interviewId));
        if (double.IsNaN(overallScore) || overallScore is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(overallScore), "Overall score must be within 0-100.");

        CandidateId = candidateId;
        InterviewId = interviewId;
        EvaluationDate = evaluationDate;
        OverallScore = overallScore;
        TechnicalScore = technical;
        CodingScore = coding;
        ArchitectureScore = architecture;
        SystemDesignScore = systemDesign;
        CloudScore = cloud;
        AiScore = ai;
        CommunicationScore = communication;
        ConfidenceScore = confidence;
        QuestionsAttempted = questionsAttempted;
        QuestionsAnsweredCorrectly = questionsAnsweredCorrectly;
        WeakTopicCount = weakTopicCount;
        StrongTopicCount = strongTopicCount;
        DurationSeconds = durationSeconds;
    }
}

/// <summary>Rolling per-technology performance (score 0-100 = mean of the last five observations).</summary>
public sealed class CandidateTopicMemory : Entity
{
    public const int WindowSize = 5;
    public const double WeakThreshold = 65;
    public const double StrongThreshold = 80;

    public Guid CandidateId { get; private set; }
    public string Technology { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public double Score { get; private set; }
    public string Trend { get; private set; } = "New"; // New | Improving | Declining | Stable
    public int AttemptCount { get; private set; }
    public DateTime LastAttemptedAt { get; private set; }
    public bool IsWeakArea { get; private set; }
    public bool IsStrongArea { get; private set; }
    /// <summary>Last observations (0-100), oldest first, max <see cref="WindowSize"/>.</summary>
    public string RecentScoresJson { get; private set; } = "[]";

    private CandidateTopicMemory() { } // EF Core

    public CandidateTopicMemory(Guid candidateId, string technology)
    {
        if (candidateId == Guid.Empty) throw new ArgumentException("CandidateId cannot be empty.", nameof(candidateId));
        if (string.IsNullOrWhiteSpace(technology)) throw new ArgumentException("Technology cannot be empty.", nameof(technology));
        CandidateId = candidateId;
        Technology = technology.Trim();
    }

    public IReadOnlyList<double> RecentScores =>
        System.Text.Json.JsonSerializer.Deserialize<List<double>>(RecentScoresJson) ?? [];

    /// <summary>Adds one observation (0-100) and recomputes score, trend, weak and strong flags.</summary>
    public void Observe(double observation, string category, int attempts, DateTime at)
    {
        var scores = RecentScores.ToList();
        scores.Add(Math.Clamp(observation, 0, 100));
        if (scores.Count > WindowSize) scores.RemoveRange(0, scores.Count - WindowSize);

        RecentScoresJson = System.Text.Json.JsonSerializer.Serialize(scores);
        Score = Math.Round(scores.Average(), 1);
        Category = category;
        AttemptCount += attempts;
        LastAttemptedAt = at;
        IsWeakArea = Score < WeakThreshold;
        IsStrongArea = Score >= StrongThreshold;

        if (scores.Count < 2) Trend = "New";
        else
        {
            var diff = scores[^1] - scores.Take(scores.Count - 1).Average();
            Trend = diff > 5 ? "Improving" : diff < -5 ? "Declining" : "Stable";
        }
        MarkUpdated();
    }
}

/// <summary>Recently asked question (used for repeat avoidance).</summary>
public sealed class CandidateQuestionMemory : Entity
{
    public Guid CandidateId { get; private set; }
    public string QuestionId { get; private set; } = string.Empty;
    public string Technology { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string Difficulty { get; private set; } = string.Empty;
    /// <summary>0-100</summary>
    public double Score { get; private set; }
    public DateTime AskedAt { get; private set; }

    private CandidateQuestionMemory() { } // EF Core

    public CandidateQuestionMemory(Guid candidateId, string questionId, string technology, string category, string difficulty, double score, DateTime askedAt)
    {
        CandidateId = candidateId;
        QuestionId = questionId;
        Technology = technology;
        Category = category;
        Difficulty = difficulty;
        Score = Math.Clamp(score, 0, 100);
        AskedAt = askedAt;
    }
}

public sealed class CandidateRecommendationMemory : Entity
{
    public Guid CandidateId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public string? Technology { get; private set; }
    public int Priority { get; private set; }

    private CandidateRecommendationMemory() { } // EF Core

    public CandidateRecommendationMemory(Guid candidateId, string text, string? technology, int priority)
    {
        CandidateId = candidateId;
        Text = text;
        Technology = technology;
        Priority = priority;
    }
}
