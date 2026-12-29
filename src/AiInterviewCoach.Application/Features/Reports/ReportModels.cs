namespace AiInterviewCoach.Application.Features.Reports;

public sealed record CategoryScoreItem(string Name, double Score);
public sealed record TechnologyScoreItem(string Technology, double Score, int Questions);

public sealed record QuestionReviewItem(
    int Order,
    string Technology,
    string Category,
    string Difficulty,
    string Question,
    double Score,          // 0-10
    bool IsFollowUp,
    string Feedback,
    IReadOnlyList<string> MissingTopics);

public sealed record LastFiveComparison(
    int EvaluationsInWindow,
    double? PreviousAverage,
    double? DeltaVsPreviousAverage,
    double FiveEvaluationAverage,
    string Direction,                  // Baseline | Improving | Stable | Declining
    string Message,
    IReadOnlyList<double> OverallSeries); // oldest -> newest, includes this interview

public sealed record ReadinessAssessment(double Score, string Label, string Basis);

public sealed record InterviewReport(
    Guid InterviewId,
    DateTime GeneratedAt,
    string Mode,
    DateTime? CompletedAt,
    int? DurationSeconds,
    double OverallScore,               // 0-100
    int QuestionsAnswered,
    int QuestionsPassed,
    IReadOnlyList<CategoryScoreItem> CategoryScores,
    IReadOnlyList<TechnologyScoreItem> TechnologyScores,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    IReadOnlyList<string> Recommendations,
    IReadOnlyList<QuestionReviewItem> QuestionReviews,
    LastFiveComparison Comparison,
    ReadinessAssessment Readiness,
    string Summary);

public sealed record ReportSummaryDto(Guid InterviewId, DateTime GeneratedAt, double OverallScore, double ReadinessScore);
