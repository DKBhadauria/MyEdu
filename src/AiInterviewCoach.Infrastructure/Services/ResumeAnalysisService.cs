using System.Text.Json;
using System.Text.RegularExpressions;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Application.Common.Models;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.Extensions.Logging;

namespace AiInterviewCoach.Infrastructure.Services;

public class ResumeAnalysisService : IResumeAnalysisService
{
    private readonly IChatModelService _chatModelService;
    private readonly ILogger<ResumeAnalysisService> _logger;

    public ResumeAnalysisService(
        IChatModelService chatModelService,
        ILogger<ResumeAnalysisService> logger)
    {
        _chatModelService = chatModelService;
        _logger = logger;
    }

    public async Task<ResumeAnalysisResult> AnalyzeResumeTextAsync(
        string resumeText,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(resumeText))
        {
            return new ResumeAnalysisResult(null, null, null, null, Array.Empty<SkillInputDto>());
        }

        var systemPrompt = """
        You are an expert technical recruiter and resume analyzer.
        Analyze the candidate's resume text and extract structured profile data.
        You MUST respond ONLY with a valid, clean JSON object with no additional text or formatting.
        
        Required JSON Schema:
        {
            "fullName": "Full Name of Candidate or null",
            "resumeEmail": "Contact Email address found in resume or null",
            "totalExperienceYears": 5, // integer or null
            "summary": "Brief 2-3 sentence professional summary based on the resume or null",
            "skills": [
                {
                    "name": "Skill or Technology name",
                    "years": 4, // integer or null
                    "level": "Beginner" | "Intermediate" | "Advanced" | "Expert"
                }
            ]
        }
        """;

        var userPrompt = $"""
        Please extract the candidate profile from the following resume text:
        
        ---
        {resumeText}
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
            _logger.LogWarning("LLM completion was unsuccessful: {Error}. Falling back to heuristic text extraction.", response.ErrorMessage);
            return FallbackHeuristicExtraction(resumeText);
        }

        try
        {
            var cleanJson = CleanJsonOutput(response.Content);
            using var doc = JsonDocument.Parse(cleanJson);
            var root = doc.RootElement;

            var fullName = root.TryGetProperty("fullName", out var fn) && fn.ValueKind == JsonValueKind.String ? fn.GetString() : null;
            var resumeEmail = root.TryGetProperty("resumeEmail", out var re) && re.ValueKind == JsonValueKind.String ? re.GetString() : null;
            
            int? totalExperienceYears = null;
            if (root.TryGetProperty("totalExperienceYears", out var te))
            {
                if (te.ValueKind == JsonValueKind.Number && te.TryGetInt32(out var yrs)) totalExperienceYears = yrs;
                else if (te.ValueKind == JsonValueKind.String && int.TryParse(te.GetString(), out var yrsStr)) totalExperienceYears = yrsStr;
            }

            var summary = root.TryGetProperty("summary", out var sm) && sm.ValueKind == JsonValueKind.String ? sm.GetString() : null;

            var skillsList = new List<SkillInputDto>();
            if (root.TryGetProperty("skills", out var sk) && sk.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in sk.EnumerateArray())
                {
                    var name = item.TryGetProperty("name", out var sName) ? sName.GetString() : null;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    int? years = null;
                    if (item.TryGetProperty("years", out var sYears))
                    {
                        if (sYears.ValueKind == JsonValueKind.Number && sYears.TryGetInt32(out var y)) years = y;
                        else if (sYears.ValueKind == JsonValueKind.String && int.TryParse(sYears.GetString(), out var yStr)) years = yStr;
                    }

                    var level = item.TryGetProperty("level", out var sLevel) ? sLevel.GetString() : "Intermediate";

                    skillsList.Add(new SkillInputDto(name.Trim(), years, level));
                }
            }

            // Fallback for email if LLM missed it
            if (string.IsNullOrWhiteSpace(resumeEmail))
            {
                var emailMatch = Regex.Match(resumeText, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}");
                if (emailMatch.Success) resumeEmail = emailMatch.Value;
            }

            return new ResumeAnalysisResult(fullName, resumeEmail, totalExperienceYears, summary, skillsList);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse JSON from LLM response: {Content}. Using fallback extraction.", response.Content);
            return FallbackHeuristicExtraction(resumeText);
        }
    }

    private static string CleanJsonOutput(string raw)
    {
        var trimmed = raw.Trim();

        // Handle ```json ... ``` blocks
        if (trimmed.StartsWith("```"))
        {
            var firstLineEnd = trimmed.IndexOf('\n');
            if (firstLineEnd != -1)
            {
                trimmed = trimmed.Substring(firstLineEnd + 1);
            }

            if (trimmed.EndsWith("```"))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 3).Trim();
            }
        }

        return trimmed.Trim();
    }

    private static ResumeAnalysisResult FallbackHeuristicExtraction(string text)
    {
        // Extract email via regex
        var emailMatch = Regex.Match(text, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}");
        var email = emailMatch.Success ? emailMatch.Value : null;

        // Basic skills detection from common tech keywords
        var commonKeywords = new[] { "C#", ".NET", "ASP.NET", "SQL", "Azure", "Docker", "Kubernetes", "React", "TypeScript", "Python", "Java" };
        var detectedSkills = new List<SkillInputDto>();

        foreach (var kw in commonKeywords)
        {
            if (Regex.IsMatch(text, $@"(?<![\w#]){Regex.Escape(kw)}(?![\w#])", RegexOptions.IgnoreCase))
            {
                detectedSkills.Add(new SkillInputDto(kw, null, "Intermediate"));
            }
        }

        return new ResumeAnalysisResult(
            FullName: null,
            ResumeEmail: email,
            TotalExperienceYears: null,
            Summary: null,
            Skills: detectedSkills);
    }
}
