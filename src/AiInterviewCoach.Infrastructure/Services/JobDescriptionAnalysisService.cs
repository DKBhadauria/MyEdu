using System.Text.Json;
using System.Text.RegularExpressions;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Infrastructure.Services;

public class JobDescriptionAnalysisService : IJobDescriptionAnalysisService
{
    private readonly IChatModelService _chatModelService;
    private readonly ILogger<JobDescriptionAnalysisService> _logger;

    public JobDescriptionAnalysisService(
        IChatModelService chatModelService,
        ILogger<JobDescriptionAnalysisService> logger)
    {
        _chatModelService = chatModelService;
        _logger = logger;
    }

    public async Task<JobDescriptionAnalysisResult> AnalyzeJobDescriptionTextAsync(
        string jdText,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jdText))
        {
            return new JobDescriptionAnalysisResult(null, null, Array.Empty<string>(), Array.Empty<string>());
        }

        var systemPrompt = """
        You are an expert technical recruiter and job specification analyzer.
        Analyze the Job Description (JD) text and extract structured technical requirements.
        You MUST respond ONLY with a valid, clean JSON object with no additional markdown fences or commentary.

        Required JSON Schema:
        {
            "role": "Target technical job title or role name (e.g. Senior Backend Engineer)",
            "minExperienceYears": 5, // integer minimum required years of experience, or null
            "responsibilities": [
                "Key responsibility 1",
                "Key responsibility 2"
            ],
            "requiredSkills": [
                "C#",
                ".NET",
                "ASP.NET Core",
                "SQL Server",
                "Microservices"
            ]
        }
        """;

        var userPrompt = $"""
        Analyze the following Job Description text and extract the required role, minimum experience, key responsibilities, and required technical skills:

        ---
        {jdText}
        ---
        """;

        var request = new ChatRequest(
            SystemPrompt: systemPrompt,
            Messages: new[] { new ChatMessage(ChatRole.User, userPrompt) },
            Temperature: 0.1,
            MaxTokens: 2048);

        var response = await _chatModelService.CompleteAsync(request, cancellationToken);

        if (!response.Success || string.IsNullOrWhiteSpace(response.Content))
        {
            _logger.LogWarning("LLM completion for JD analysis unsuccessful: {Error}. Falling back to heuristic extraction.", response.ErrorMessage);
            return FallbackHeuristicExtraction(jdText);
        }

        try
        {
            var cleanJson = CleanJsonOutput(response.Content);
            using var doc = JsonDocument.Parse(cleanJson);
            var root = doc.RootElement;

            string? role = root.TryGetProperty("role", out var roleEl) && roleEl.ValueKind == JsonValueKind.String
                ? roleEl.GetString()
                : null;

            int? minExp = null;
            if (root.TryGetProperty("minExperienceYears", out var minExpEl) && minExpEl.ValueKind == JsonValueKind.Number)
            {
                minExp = minExpEl.GetInt32();
            }

            var responsibilities = new List<string>();
            if (root.TryGetProperty("responsibilities", out var respEl) && respEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in respEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    {
                        responsibilities.Add(item.GetString()!.Trim());
                    }
                }
            }

            var skills = new List<string>();
            if (root.TryGetProperty("requiredSkills", out var skillsEl) && skillsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in skillsEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    {
                        skills.Add(item.GetString()!.Trim());
                    }
                }
            }

            if (skills.Count == 0)
            {
                var fallback = FallbackHeuristicExtraction(jdText);
                skills.AddRange(fallback.RequiredSkills);
                if (string.IsNullOrWhiteSpace(role)) role = fallback.Role;
                if (!minExp.HasValue) minExp = fallback.MinExperienceYears;
            }

            return new JobDescriptionAnalysisResult(role, minExp, responsibilities, skills.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse structured JSON from LLM for JD analysis. Using heuristics.");
            return FallbackHeuristicExtraction(jdText);
        }
    }

    public SkillGapAnalysisDto PerformSkillGapAnalysis(
        Guid jobDescriptionId,
        string jobTitle,
        string? role,
        int? minExperienceYears,
        IReadOnlyList<string> requiredSkills,
        int? candidateExperienceYears,
        IReadOnlyList<CandidateSkillDto> candidateSkills)
    {
        var matched = new List<SkillMatchItemDto>();
        var missing = new List<SkillMatchItemDto>();
        var matchedCandidateSkillNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var reqSkill in requiredSkills)
        {
            var match = candidateSkills.FirstOrDefault(cs =>
                cs.Name.Equals(reqSkill, StringComparison.OrdinalIgnoreCase) ||
                cs.Name.Contains(reqSkill, StringComparison.OrdinalIgnoreCase) ||
                reqSkill.Contains(cs.Name, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                matchedCandidateSkillNames.Add(match.Name);
                var status = match.Years.GetValueOrDefault() >= 3 || match.Level?.Equals("Senior", StringComparison.OrdinalIgnoreCase) == true
                    ? "Strong Match"
                    : "Partial Match";

                matched.Add(new SkillMatchItemDto(reqSkill, true, match.Level ?? "Proficient", match.Years, status));
            }
            else
            {
                missing.Add(new SkillMatchItemDto(reqSkill, false, null, null, "Missing Gap"));
            }
        }

        var extraSkills = candidateSkills
            .Where(cs => !matchedCandidateSkillNames.Contains(cs.Name))
            .Select(cs => cs.Name)
            .ToList();

        double matchPct = 0;
        if (requiredSkills.Count > 0)
        {
            matchPct = Math.Round(((double)matched.Count / requiredSkills.Count) * 100, 1);
        }

        bool meetsExp = true;
        if (minExperienceYears.HasValue)
        {
            meetsExp = candidateExperienceYears.GetValueOrDefault() >= minExperienceYears.Value;
        }

        var recommendations = new List<string>();
        if (!meetsExp && minExperienceYears.HasValue)
        {
            recommendations.Add($"Job requires at least {minExperienceYears} years of experience (Candidate has {candidateExperienceYears.GetValueOrDefault()} years). Highlight relevant high-impact projects.");
        }

        if (missing.Count > 0)
        {
            var topMissing = string.Join(", ", missing.Take(3).Select(m => m.Skill));
            recommendations.Add($"Prioritize preparation on critical missing requirements: {topMissing}.");
        }
        else
        {
            recommendations.Add("Excellent technical match! Focus on system design, architecture depth, and behavioral alignment.");
        }

        if (matched.Count > 0)
        {
            recommendations.Add($"Demonstrate deep architectural hands-on competence in matched core technologies ({string.Join(", ", matched.Take(3).Select(m => m.Skill))}).");
        }

        return new SkillGapAnalysisDto(
            jobDescriptionId,
            jobTitle,
            role,
            minExperienceYears,
            candidateExperienceYears,
            meetsExp,
            matchPct,
            matched,
            missing,
            extraSkills,
            recommendations);
    }

    private static JobDescriptionAnalysisResult FallbackHeuristicExtraction(string text)
    {
        int? expYears = null;
        var expMatch = Regex.Match(text, @"(\d+)\+?\s*(?:to\s*\d+\s*)?(?:years?|yrs?)(?:\s+of)?\s+experience", RegexOptions.IgnoreCase);
        if (expMatch.Success && int.TryParse(expMatch.Groups[1].Value, out var y))
        {
            expYears = y;
        }

        string? detectedRole = null;
        var roleMatch = Regex.Match(text, @"(?:Title|Role|Position)[:\s]+([^\r\n]+)", RegexOptions.IgnoreCase);
        if (roleMatch.Success)
        {
            detectedRole = roleMatch.Groups[1].Value.Trim();
        }

        var commonTech = new[]
        {
            "C#", ".NET", "ASP.NET Core", "SQL Server", "PostgreSQL", "SQLite", "Entity Framework", "EF Core",
            "Azure", "AWS", "Docker", "Kubernetes", "Microservices", "REST API", "GraphQL", "gRPC",
            "React", "Angular", "Vue", "TypeScript", "JavaScript", "Python", "Java", "Go", "Git",
            "Redis", "Kafka", "RabbitMQ", "CI/CD", "System Design", "Blazor"
        };

        var detectedSkills = new List<string>();
        foreach (var tech in commonTech)
        {
            // For languages with symbols like C#, match with non-word character boundary or end of line/punctuation
            string pattern;
            if (tech.Contains("#") || tech.Contains("+"))
            {
                pattern = $@"(?<![\w#]){Regex.Escape(tech)}(?![\w#])";
            }
            else
            {
                pattern = $@"\b{Regex.Escape(tech)}\b";
            }

            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase))
            {
                detectedSkills.Add(tech);
            }
        }

        var responsibilities = new List<string>();
        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if ((trimmed.StartsWith("-") || trimmed.StartsWith("•") || trimmed.StartsWith("*")) && trimmed.Length > 10)
            {
                responsibilities.Add(trimmed.TrimStart('-', '•', '*', ' '));
                if (responsibilities.Count >= 5) break;
            }
        }

        return new JobDescriptionAnalysisResult(
            detectedRole ?? "Software Engineer",
            expYears,
            responsibilities,
            detectedSkills);
    }

    private static string CleanJsonOutput(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed.Substring(7);
        }
        else if (trimmed.StartsWith("```"))
        {
            trimmed = trimmed.Substring(3);
        }

        if (trimmed.EndsWith("```"))
        {
            trimmed = trimmed.Substring(0, trimmed.Length - 3);
        }

        return trimmed.Trim();
    }
}
