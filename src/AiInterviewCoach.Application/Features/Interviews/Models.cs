using AiInterviewCoach.Application.Features.Interviews.Programming;
using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Entities;
using AiInterviewCoach.Domain.Questions;

namespace AiInterviewCoach.Application.Features.Interviews;

/// <summary>Structured evaluation of a (non-coding or coding) interview answer. Scores are 0-10.</summary>
public sealed record AnswerEvaluationResult(
    double Score,
    double TechnicalCorrectness,
    double Depth,
    double Clarity,
    double PracticalExperience,
    double Architecture,
    IReadOnlyList<string> MissingTopics,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Improvements,
    bool FollowUpRequired,
    string? FollowUpQuestion,
    string EvaluatedBy, // "AI" or "Heuristic"
    ProgrammingEvaluationResult? Programming = null,
    IReadOnlyList<AiInterviewCoach.Application.Features.Knowledge.Citation>? StudyReferences = null);

public sealed record AnswerEvaluationRequest(
    string QuestionText,
    string Technology,
    string Category,
    string Difficulty,
    IReadOnlyList<string> ExpectedTopics,
    IReadOnlyList<string> FollowUpTopics,
    string Answer,
    bool IsFollowUp);

public interface IAnswerEvaluationService
{
    Task<AnswerEvaluationResult> EvaluateAsync(AnswerEvaluationRequest request, CancellationToken cancellationToken = default);
}

// ───── Agent tool plumbing ─────

/// <summary>Input passed to an agent tool. Each tool reads only the fields it needs.</summary>
public sealed record AgentToolInput(
    Guid CandidateId,
    Guid? JobDescriptionId = null,
    InterviewMode? Mode = null,
    string? Technology = null,
    int? Count = null,
    int? TotalExperienceYears = null,
    IReadOnlyList<SkillEvidence>? Skills = null,
    IReadOnlyList<string>? JdSkills = null,
    InterviewSession? Session = null,
    InterviewSessionQuestion? Question = null,
    string? AnswerText = null,
    AnswerEvaluationResult? Evaluation = null,
    FollowUpSpec? FollowUp = null,
    AdaptiveContext? Adaptive = null,
    string? Language = null);

public interface IAgentTool
{
    string Name { get; }
    string Description { get; }
    Task<object?> ExecuteAsync(AgentToolInput input, CancellationToken cancellationToken);
}

public sealed record FollowUpSpec(string Text, IReadOnlyList<string> ExpectedTopics);

public sealed record CandidateProfileSummary(Guid CandidateId, string? FullName, int? TotalExperienceYears, bool HasResume);
public sealed record ResumeEvidence(IReadOnlyList<SkillEvidence> Skills);
public sealed record JobDescriptionEvidence(Guid JobDescriptionId, string Title, IReadOnlyList<string> RequiredSkills);

public sealed record TechnologyScore(string Technology, double AverageScore, int Attempts);
public sealed record CandidateProgress(
    int CompletedInterviews,
    double? AverageScore,
    IReadOnlyList<TechnologyScore> TechnologyScores,
    IReadOnlyList<string> WeakTechnologies,
    IReadOnlyList<string> StrongTechnologies,
    AdaptiveContext? Adaptive = null,
    IReadOnlyList<string>? Recommendations = null);

public sealed record EvaluationSummary(Guid InterviewId, DateTime CompletedAt, double OverallScore, int QuestionsAttempted);

public sealed record PerformanceTrend(
    double? Current,
    double? Previous,
    double? Average,
    double? ImprovementPercent,
    string Direction,
    string Message);

public sealed record SaveProgressResult(bool Completed, InterviewSessionQuestion? Next);

// ───── API-facing DTOs ─────

public sealed record InterviewQuestionDto(
    Guid QuestionRowId,
    string Technology,
    string Category,
    string Difficulty,
    string Text,
    bool IsFollowUp,
    string Reason,
    bool IsCoding = false,
    CodingProblem? Coding = null);

public sealed record InterviewStateDto(
    Guid SessionId,
    string Mode,
    string Status,
    int AnsweredQuestions,
    int PlannedQuestions,
    InterviewQuestionDto? CurrentQuestion,
    double? OverallScore,
    IReadOnlyList<string> Insights,
    bool ReportReady = false);

public sealed record SubmitAnswerResultDto(AnswerEvaluationResult Evaluation, InterviewStateDto State);

public sealed record InterviewSummaryDto(Guid SessionId, string Mode, string Status, DateTime StartedAt, DateTime? CompletedAt, double? OverallScore, int AnsweredQuestions, int PlannedQuestions);

public sealed class AgentGuardrailException(string message) : Exception(message);
