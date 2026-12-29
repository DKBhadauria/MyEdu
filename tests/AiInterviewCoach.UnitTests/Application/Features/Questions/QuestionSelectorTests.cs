using AiInterviewCoach.Application.Features.Questions.Services;
using AiInterviewCoach.Domain.Questions;
using Xunit;

namespace AiInterviewCoach.UnitTests.Application.Features.Questions;

public class QuestionSelectorTests
{
    private readonly QuestionSelector _selector = new(new QuestionBank());

    private static SkillEvidence S(string n, int? y = null, string? l = null) => new(n, y, l);

    private QuestionSelectionResult Run(InterviewMode mode, int? total, SkillEvidence[] skills,
        string[]? jd = null, string? focus = null, int? count = null, HashSet<string>? exclude = null)
        => _selector.Select(new QuestionSelectionRequest(mode, total, skills, jd ?? [], focus, count, exclude));

    // Test Resume A: senior .NET developer
    private static readonly SkillEvidence[] SeniorDotNet =
        [S("C#", 10), S(".NET", 10), S("ASP.NET Core", 8), S("SQL Server", 7), S("Azure", 6), S("Microservices", 6), S("Blazor", 3), S("RabbitMQ", 5)];
    // Test Resume B: Java developer
    private static readonly SkillEvidence[] JavaDev = [S("Java", 6), S("Spring Boot", 5), S("MySQL", 4), S("Docker", 3)];
    // Test Resume C: Python developer
    private static readonly SkillEvidence[] PythonDev = [S("Python", 5), S("Django", 4), S("PostgreSQL", 3), S("React", 2)];
    // Test Resume D: junior C# developer
    private static readonly SkillEvidence[] JuniorCs = [S("C#", 1), S(".NET", 1), S("SQL Server", 1)];
    // Test Resume E: architect with Azure + AI
    private static readonly SkillEvidence[] Architect =
        [S("C#", 15), S("Azure", 12), S("Microservices", 10), S("System Design", 12), S("AI", 2), S("RAG", 2), S("LLM", 2)];

    [Theory]
    [InlineData("C#", "C#")]
    [InlineData("csharp", "C#")]
    [InlineData("ASP.NET Core", "ASP.NET Core")]
    [InlineData(".NET 8", ".NET")]
    [InlineData("SQL Server", "SQL")]
    [InlineData("Entity Framework Core", "EF Core")]
    [InlineData("Azure Service Bus", "Microservices")]
    [InlineData("Azure DevOps", "Azure")]
    [InlineData("Blob Storage", null)]
    [InlineData("RAG", "RAG")]
    [InlineData("JavaScript", "JavaScript")]
    [InlineData("Java", "Java")]
    [InlineData("Cobol", null)]
    public void TechnologyNormalizer_MapsSkills(string input, string? expected)
        => Assert.Equal(expected, TechnologyNormalizer.Normalize(input));

    [Theory]
    [InlineData(0.5, QuestionDifficulty.Easy)]
    [InlineData(3, QuestionDifficulty.Medium)]
    [InlineData(6, QuestionDifficulty.Senior)]
    [InlineData(10, QuestionDifficulty.Lead)]
    [InlineData(15, QuestionDifficulty.Architect)]
    public void ExperienceDifficulty_MapsYears(double years, QuestionDifficulty expected)
        => Assert.Equal(expected, ExperienceDifficulty.FromYears(years));

    [Fact]
    public void QuestionBank_HasUniqueIds_AndSeedQuestions()
    {
        var all = new QuestionBank().All;
        Assert.Equal(all.Count, all.Select(q => q.QuestionId).Distinct().Count());
        Assert.Contains(all, q => q.Coding?.ExpectedOutput == "\"a3b2c1a2d1e2\"");
        Assert.All(all, q => Assert.NotEmpty(q.ExpectedTopics));
    }

    [Fact]
    public void Selection_IsDeterministic()
    {
        var a = Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet).Questions.Select(q => q.Question.QuestionId);
        var b = Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet).Questions.Select(q => q.Question.QuestionId);
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData(InterviewMode.QuickPractice, 5)]
    [InlineData(InterviewMode.TechnicalInterview, 15)]
    public void Mode_DeterminesQuestionCount(InterviewMode mode, int expected)
        => Assert.Equal(expected, Run(mode, 11, SeniorDotNet).Questions.Count);

    [Fact]
    public void QuestionCount_IsCapped_AndNeverDuplicates()
    {
        var r = Run(InterviewMode.FullMockInterview, 11, SeniorDotNet, count: 1000);
        Assert.True(r.Questions.Count <= ExperienceDifficulty.MaxQuestions);
        Assert.Equal(r.Questions.Count, r.Questions.Select(q => q.Question.QuestionId).Distinct().Count());
    }

    [Fact]
    public void JavaResume_DoesNotGetBlazorOrDotNetQuestions()
    {
        var r = Run(InterviewMode.TechnicalInterview, 6, JavaDev);
        Assert.DoesNotContain(r.Questions, q => q.Question.Technology is "Blazor" or "C#" or ".NET" or "EF Core" or "ASP.NET Core");
        Assert.Contains(r.Questions, q => q.Question.Technology == "Java");
    }

    [Fact]
    public void PythonResume_DoesNotGetEfCoreQuestions()
    {
        var r = Run(InterviewMode.TechnicalInterview, 5, PythonDev);
        Assert.DoesNotContain(r.Questions, q => q.Question.Technology is "EF Core" or "Blazor" or "C#");
        Assert.Contains(r.Questions, q => q.Question.Technology == "Python");
    }

    [Fact]
    public void ResumeWithoutKubernetes_NeverGetsKubernetes_UnlessInJd()
    {
        Assert.DoesNotContain(Run(InterviewMode.FullMockInterview, 11, SeniorDotNet).Questions, q => q.Question.Technology == "Kubernetes");

        var withJd = Run(InterviewMode.FullMockInterview, 11, SeniorDotNet, jd: ["Kubernetes"]);
        var k8s = withJd.Questions.Where(q => q.Question.Technology == "Kubernetes").ToList();
        Assert.NotEmpty(k8s);
        Assert.All(k8s, q => Assert.True(q.Question.Difficulty <= QuestionDifficulty.Medium));
        Assert.All(k8s, q => Assert.Contains("don't see evidence", q.Reason));
    }

    [Fact]
    public void JuniorCSharp_DoesNotGetArchitectLevelQuestions()
    {
        var r = Run(InterviewMode.FullMockInterview, 1, JuniorCs);
        Assert.All(r.Questions, q => Assert.True(q.Question.Difficulty <= QuestionDifficulty.Medium));
        Assert.DoesNotContain(r.Questions, q => q.Question.IsArchitecture);
    }

    [Fact]
    public void SeniorDotNet_GetsAdvancedAndArchitectureQuestions()
    {
        var r = Run(InterviewMode.FullMockInterview, 11, SeniorDotNet);
        Assert.Contains(r.Questions, q => q.Question.Difficulty >= QuestionDifficulty.Senior);
        Assert.Contains(r.Questions, q => q.Question.IsArchitecture);
    }

    [Fact]
    public void TechnologySpecificYears_DriveDifficulty_NotTotalExperience()
    {
        // 11 years total, but only 3 years of Blazor -> Medium, while C# at 10 years -> Lead.
        var r = Run(InterviewMode.FullMockInterview, 11, SeniorDotNet);
        Assert.Equal(QuestionDifficulty.Medium, r.Profile.Single(p => p.Technology == "Blazor").TargetDifficulty);
        Assert.Equal(QuestionDifficulty.Lead, r.Profile.Single(p => p.Technology == "C#").TargetDifficulty);
        Assert.All(r.Questions.Where(q => q.Question.Technology == "Blazor"), q => Assert.True(q.Question.Difficulty <= QuestionDifficulty.Medium));
    }

    [Fact]
    public void DifferentResumes_ProduceDifferentQuestionSets()
    {
        var ids = new[]
        {
            Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet), Run(InterviewMode.TechnicalInterview, 6, JavaDev),
            Run(InterviewMode.TechnicalInterview, 5, PythonDev), Run(InterviewMode.TechnicalInterview, 1, JuniorCs),
            Run(InterviewMode.TechnicalInterview, 15, Architect)
        }.Select(r => string.Join(",", r.Questions.Select(q => q.Question.QuestionId))).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void ArchitectWithAi_GetsAdvancedAiQuestions()
    {
        var r = Run(InterviewMode.FullMockInterview, 15, Architect);
        Assert.Contains(r.Questions, q => q.Question.Technology == "RAG");
        Assert.Contains(r.Questions, q => q.Question.Technology == "AI/LLM");
        // AI is only 2 years -> must not be asked at Lead/Architect level
        Assert.All(r.Questions.Where(q => q.Question.Technology is "RAG" or "AI/LLM"), q => Assert.True(q.Question.Difficulty <= QuestionDifficulty.Medium));
    }

    [Fact]
    public void ProgrammingRound_OnlyCodingQuestions()
    {
        var r = Run(InterviewMode.ProgrammingRound, 11, SeniorDotNet);
        Assert.NotEmpty(r.Questions);
        Assert.All(r.Questions, q => Assert.True(q.Question.IsCoding));
    }

    [Fact]
    public void SystemDesignRound_OnlyArchitectureQuestions()
    {
        var r = Run(InterviewMode.SystemDesignRound, 11, SeniorDotNet);
        Assert.NotEmpty(r.Questions);
        Assert.All(r.Questions, q => Assert.True(q.Question.IsArchitecture));
    }

    [Fact]
    public void TechnologyFocus_RestrictsToThatTechnology()
    {
        var r = Run(InterviewMode.TechnologyFocus, 11, SeniorDotNet, focus: "azure service bus");
        Assert.NotEmpty(r.Questions);
        Assert.All(r.Questions, q => Assert.Equal("Microservices", q.Question.Technology));
    }

    [Fact]
    public void TechnologyFocus_UnknownTechnology_ReturnsNoQuestions()
        => Assert.Empty(Run(InterviewMode.TechnologyFocus, 5, JavaDev, focus: "Cobol").Questions);

    [Fact]
    public void ExcludedQuestions_AreNeverReselected()
    {
        var first = Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet);
        var exclude = first.Questions.Select(q => q.Question.QuestionId).ToHashSet();
        var second = Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet, exclude: exclude);
        Assert.DoesNotContain(second.Questions, q => exclude.Contains(q.Question.QuestionId));
    }

    [Fact]
    public void JdRequirement_IncreasesCoverageOfThatTechnology()
    {
        var without = Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet);
        var with = Run(InterviewMode.TechnicalInterview, 11, SeniorDotNet, jd: ["Azure"]);
        Assert.True(with.Questions.Count(q => q.Question.Technology == "Azure") >= without.Questions.Count(q => q.Question.Technology == "Azure"));
        Assert.Equal("Resume+JD", with.Profile.Single(p => p.Technology == "Azure").Origin);
    }

    [Fact]
    public void EmptyResume_NoJd_ReturnsNoQuestions_NotRandomOnes()
        => Assert.Empty(Run(InterviewMode.TechnicalInterview, null, []).Questions);

    [Fact]
    public void Reasons_NeverClaimUnsupportedExperience()
    {
        var r = Run(InterviewMode.FullMockInterview, 11, SeniorDotNet, jd: ["Kubernetes"]);
        Assert.All(r.Questions, q => Assert.DoesNotContain("you implemented", q.Reason, StringComparison.OrdinalIgnoreCase));
    }
}
