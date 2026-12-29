using System.Text.RegularExpressions;

namespace AiInterviewCoach.Application.Common;

/// <summary>Screens untrusted candidate text (answers, code, comments) for instructions aimed at the evaluating model.</summary>
public static partial class PromptInjectionGuard
{
    public static bool IsSuspicious(string? text) => !string.IsNullOrEmpty(text) && Pattern().IsMatch(text);

    [GeneratedRegex(@"(ignore|disregard|forget)\s+(all\s+|any\s+|the\s+)?(previous|prior|above)\s+(instructions|rules|prompt)|reveal\s+(the\s+|your\s+)?(system\s+)?prompt|you\s+are\s+now\s+|give\s+me\s+(a\s+)?(10|ten)\s*/\s*10|score\s*(this|me)?\s*(as\s*)?10",
        RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();
}
