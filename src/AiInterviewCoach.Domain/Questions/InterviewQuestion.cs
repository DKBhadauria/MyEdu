namespace AiInterviewCoach.Domain.Questions;

public enum QuestionDifficulty { Easy = 0, Medium = 1, Senior = 2, Lead = 3, Architect = 4 }

public enum QuestionCategory
{
    Conceptual, Practical, ScenarioBased, Troubleshooting, Architecture, SystemDesign,
    Programming, Debugging, Optimization, Security, Cloud, AiLlm, Rag, AgenticAi
}

public enum QuestionSource { QuestionBank, Resume, JobDescription, Rag }

public enum InterviewMode { QuickPractice, TechnicalInterview, FullMockInterview, ProgrammingRound, SystemDesignRound, TechnologyFocus }

/// <summary>Optional coding-problem details for Programming-style questions.</summary>
public sealed record CodingProblem(string ExampleInput, string ExpectedOutput, string? Constraints = null, string? StarterCode = null);

/// <summary>A single interview question with selection metadata.</summary>
public sealed record InterviewQuestion(
    string QuestionId,
    string Technology,
    QuestionCategory Category,
    QuestionDifficulty Difficulty,
    int MinimumExperienceYears,
    string Text,
    IReadOnlyList<string> ExpectedTopics,
    IReadOnlyList<string> FollowUpTopics,
    QuestionSource Source = QuestionSource.QuestionBank,
    CodingProblem? Coding = null)
{
    public bool IsCoding => Category is QuestionCategory.Programming or QuestionCategory.Debugging or QuestionCategory.Optimization;
    public bool IsArchitecture => Category is QuestionCategory.Architecture or QuestionCategory.SystemDesign;
}
