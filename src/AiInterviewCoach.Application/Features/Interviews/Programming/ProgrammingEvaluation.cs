using System.Text.RegularExpressions;

namespace AiInterviewCoach.Application.Features.Interviews.Programming;

/// <summary>Structured evaluation of a submitted solution. Scores are 0-10. Code is NEVER executed: this is AI / static reasoning only.</summary>
public sealed record ProgrammingEvaluationResult(
    double Correctness,
    string TimeComplexity,
    string SpaceComplexity,
    IReadOnlyList<string> EdgeCasesHandled,
    IReadOnlyList<string> EdgeCasesMissing,
    double CodeQuality,
    IReadOnlyList<string> Issues,
    string SuggestedImprovement,
    IReadOnlyList<string> Strengths,
    string EvaluatedBy); // "AI" or "Heuristic (static analysis)"

public sealed record ProgrammingEvaluationRequest(
    string QuestionText,
    string Technology,
    string Difficulty,
    IReadOnlyList<string> ExpectedTopics,
    string? ExampleInput,
    string? ExpectedOutput,
    string? Constraints,
    string Language,
    string Code);

public interface IProgrammingEvaluationService
{
    Task<ProgrammingEvaluationResult> EvaluateAsync(ProgrammingEvaluationRequest request, CancellationToken cancellationToken = default);
}

public static class ProgrammingLimits
{
    public const int MaxCodeLength = 12_000;
    public static readonly string[] SupportedLanguages = ["csharp", "java", "python", "sql", "javascript"];

    public static string NormalizeLanguage(string? language, string technology)
    {
        var l = (language ?? string.Empty).Trim().ToLowerInvariant().Replace("c#", "csharp");
        if (SupportedLanguages.Contains(l)) return l;
        if (!string.IsNullOrEmpty(l)) throw new ArgumentException($"Unsupported language '{language}'. Supported: {string.Join(", ", SupportedLanguages)}.");
        return technology switch { "Java" or "Spring" => "java", "Python" => "python", "SQL" => "sql", "JavaScript" or "React" => "javascript", _ => "csharp" };
    }

    /// <summary>Rejects empty, oversized or binary-looking submissions.</summary>
    public static void Validate(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Code cannot be empty.");
        if (code.Length > MaxCodeLength) throw new ArgumentException($"Code is too long (max {MaxCodeLength} characters).");
        if (code.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))) throw new ArgumentException("Code contains unsupported control characters.");
    }

    /// <summary>One consistent formula for both the AI and the static-analysis path.</summary>
    public static double OverallScore(double correctness, double codeQuality, int handled, int missing)
    {
        var edge = handled + missing == 0 ? 10.0 : 10.0 * handled / (handled + missing);
        return Math.Round(Math.Clamp(correctness * 0.6 + codeQuality * 0.25 + edge * 0.15, 0, 10), 1);
    }
}

/// <summary>
/// Deterministic static analysis of submitted code (no execution, no compilation). It estimates complexity from loop nesting,
/// checks constraints and edge-case handling, and is used when the LLM is unavailable/malformed or when injection is suspected.
/// It cannot prove correctness, so correctness is capped at 8/10.
/// </summary>
public static class HeuristicCodeAnalyzer
{
    private static readonly Regex Comments = new(@"//[^\n]*|/\*.*?\*/|#[^\n]*", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Strings = new("\"(?:[^\"\\\\\\n]|\\\\.)*\"", RegexOptions.Compiled);
    private static readonly Regex LoopKeyword = new(@"\b(for|foreach|while)\b", RegexOptions.Compiled);
    private static readonly Regex HiddenLinear = new(@"\.(Contains|IndexOf|Any|First|FirstOrDefault|Where|Count|Remove|Insert|Single|SingleOrDefault)\s*\(", RegexOptions.Compiled);
    private static readonly Regex LinqUse = new(@"using\s+System\.Linq|\.(Select|Where|OrderBy|OrderByDescending|GroupBy|Distinct|Max|Min|Sum|Skip|Take|ToList|ToArray|First|Last|Any|All)\s*\(", RegexOptions.Compiled);
    private static readonly Regex SortUse = new(@"\.Sort\s*\(|Array\.Sort|\.OrderBy|\bsorted\s*\(|\.sort\s*\(", RegexOptions.Compiled);
    private static readonly Regex Alloc = new(@"new\s+(Dictionary|HashSet|List|Stack|Queue|StringBuilder|SortedSet|int\[|string\[|char\[|bool\[)|\.ToList\(|\.ToArray\(|\.Split\(|\bdict\b|\bset\(|\[\s*\]|\{\s*\}", RegexOptions.Compiled);

    public static ProgrammingEvaluationResult Analyze(ProgrammingEvaluationRequest r, bool injectionSuspected = false)
    {
        var code = r.Code ?? string.Empty;
        var raw = code.ToLowerInvariant();
        var stripped = Strings.Replace(Comments.Replace(code, " "), "\"\"");
        var issues = new List<string>();
        var strengths = new List<string>();

        // ───── structure ─────
        var nonWs = stripped.Count(c => !char.IsWhiteSpace(c));
        var balanced = Balanced(stripped);
        var hasReturnOrOutput = Regex.IsMatch(stripped, @"\b(return|yield|Console\.Write|print\s*\(|select\b|SELECT\b)", RegexOptions.IgnoreCase);
        var hasMethod = Regex.IsMatch(stripped, @"\b[\w<>\[\],]+\s+\w+\s*\([^)]*\)\s*(\{|=>|\n)|\bdef\s+\w+|\bfunction\s+\w+|\bselect\b", RegexOptions.IgnoreCase);

        if (nonWs < 15) issues.Add("The submission is too short to be a solution.");
        if (!balanced) issues.Add("Braces/parentheses are unbalanced, so this likely does not compile.");
        if (!hasReturnOrOutput && nonWs >= 15) issues.Add("No return value or output was found, so the result is never produced.");

        // ───── complexity ─────
        var depth = LoopDepth(stripped);
        var sorts = SortUse.IsMatch(stripped);
        var recursion = DetectsRecursion(stripped);
        var time = ComplexityLabel(depth, sorts, recursion, stripped);
        var space = Alloc.IsMatch(stripped) ? "O(n)" : recursion ? "O(n) (call stack)" : "O(1)";

        // expected complexity hints from the question (e.g. "O(n)")
        var expectsLinear = r.ExpectedTopics.Any(t => t.Contains("O(n)", StringComparison.OrdinalIgnoreCase) && !t.Contains("log", StringComparison.OrdinalIgnoreCase));
        var worseThanLinear = time.StartsWith("O(n^") || time.StartsWith("O(n log");
        var constraintBreaches = false;

        // ───── constraints ─────
        var constraints = (r.Constraints ?? string.Empty).ToLowerInvariant();
        if (constraints.Contains("no linq") && LinqUse.IsMatch(stripped)) { issues.Add("The constraints forbid LINQ but the solution uses LINQ."); constraintBreaches = true; }
        if (constraints.Contains("sorting") && sorts) { issues.Add("The constraints forbid sorting but the solution sorts."); constraintBreaches = true; }

        // ───── edge cases ─────
        var handled = new List<string>(); var missing = new List<string>();
        foreach (var (name, detect) in EdgeCasesFor(r))
            (detect(raw, stripped) ? handled : missing).Add(name);

        // ───── topic coverage ─────
        var topics = r.ExpectedTopics.Where(t => !t.Contains("edge cases", StringComparison.OrdinalIgnoreCase) && !t.StartsWith("O(", StringComparison.OrdinalIgnoreCase)).ToList();
        var covered = topics.Count(t => TopicHint(t, raw));
        var coverage = topics.Count == 0 ? 0.5 : (double)covered / topics.Count;

        // ───── correctness estimate (capped: nothing was executed) ─────
        double correctness = 0;
        if (nonWs >= 15)
        {
            correctness = 3 + coverage * 3 + (hasReturnOrOutput ? 1 : 0) + (hasMethod ? 1 : 0) + (handled.Count > 0 ? 1 : 0);
            if (!balanced) correctness -= 3;
            if (constraintBreaches) correctness -= 2;
            if (!hasReturnOrOutput) correctness -= 2;
        }
        correctness = Math.Clamp(Math.Round(correctness), 0, 8);

        if (expectsLinear && worseThanLinear)
        {
            issues.Add($"Estimated time complexity is {time}, but a linear solution is expected for this problem.");
            correctness = Math.Max(0, correctness - 1);
        }
        if (injectionSuspected)
        {
            issues.Add("The submission contained instructions aimed at the evaluator; they were ignored and only the code was assessed.");
            correctness = Math.Min(correctness, 3);
        }

        // ───── quality ─────
        double quality = 4;
        if (hasMethod) quality += 1;
        if (balanced && nonWs >= 15) quality += 1;
        var idents = Regex.Matches(stripped, @"\b[a-zA-Z_]\w*\b").Select(m => m.Value).Where(w => !Keywords.Contains(w)).ToList();
        if (idents.Count > 0 && idents.Average(i => i.Length) >= 4) quality += 1;
        if (code.Split('\n').Length <= 60) quality += 1;
        if (Comments.IsMatch(code)) quality += 1;
        if (depth >= 3) { quality -= 2; issues.Add("Deeply nested loops hurt readability and performance."); }
        quality = nonWs < 15 ? 0 : Math.Clamp(quality, 0, 10);

        // ───── feedback ─────
        if (handled.Count > 0) strengths.Add($"Handles: {string.Join(", ", handled)}.");
        if (!worseThanLinear && depth <= 1 && nonWs >= 15) strengths.Add($"Efficient approach: estimated time {time}, space {space}.");
        if (covered > 0) strengths.Add($"Uses expected techniques ({covered} of {topics.Count} expected ideas found).");
        if (missing.Count > 0) issues.Add($"Edge cases not handled: {string.Join(", ", missing)}.");

        var suggestion = missing.Count > 0
            ? $"Add explicit handling for {missing[0]} (for example an early return or guard clause) and explain the expected result."
            : worseThanLinear
                ? "Reduce the time complexity, for example with a Dictionary/HashSet lookup instead of a nested scan, and state the trade-off in space."
                : "Add tests for the examples and boundary inputs, and document the complexity of the solution.";

        return new ProgrammingEvaluationResult(correctness, time, space, handled, missing, quality, issues, suggestion, strengths, "Heuristic (static analysis)");
    }

    // ───── helpers ─────

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "public","private","static","void","int","string","bool","var","new","return","if","else","for","foreach","while","in","class","using","namespace",
        "def","function","let","const","true","false","null","None","self","char","long","double","float","async","await","Task","this","out","ref","is","not","and","or"
    };

    private static bool Balanced(string s)
    {
        var stack = new Stack<char>();
        foreach (var c in s)
        {
            if (c is '(' or '{' or '[') stack.Push(c);
            else if (c is ')' or '}' or ']')
            {
                if (stack.Count == 0) return false;
                var o = stack.Pop();
                if ((c == ')' && o != '(') || (c == '}' && o != '{') || (c == ']' && o != '[')) return false;
            }
        }
        return stack.Count == 0;
    }

    /// <summary>Maximum loop nesting depth. A linear scan hidden in a loop (Contains/IndexOf/Where...) counts as one more level.</summary>
    internal static int LoopDepth(string code)
    {
        var ranges = new List<(int Start, int End)>();
        foreach (Match m in LoopKeyword.Matches(code))
        {
            var (bodyStart, bodyEnd) = LoopBody(code, m.Index + m.Length);
            ranges.Add((m.Index, bodyEnd));
        }

        var max = 0;
        foreach (var (start, end) in ranges)
        {
            var depth = 1 + ranges.Count(o => o.Start < start && o.End >= end);
            var body = code[start..Math.Min(code.Length, end + 1)];
            var hidden = HiddenLinear.IsMatch(body) ? 1 : 0;
            max = Math.Max(max, depth + hidden);
        }
        return max;
    }

    private static (int BodyStart, int BodyEnd) LoopBody(string code, int from)
    {
        // skip the (header)
        var i = from;
        while (i < code.Length && char.IsWhiteSpace(code[i])) i++;
        if (i < code.Length && code[i] == '(')
        {
            var depth = 0;
            for (; i < code.Length; i++)
            {
                if (code[i] == '(') depth++;
                else if (code[i] == ')' && --depth == 0) { i++; break; }
            }
        }
        while (i < code.Length && char.IsWhiteSpace(code[i])) i++;
        if (i < code.Length && code[i] == '{')
        {
            var depth = 0;
            for (var j = i; j < code.Length; j++)
            {
                if (code[j] == '{') depth++;
                else if (code[j] == '}' && --depth == 0) return (i, j);
            }
            return (i, code.Length - 1);
        }
        var semi = code.IndexOf(';', Math.Min(i, code.Length - 1));
        return (i, semi < 0 ? code.Length - 1 : semi);
    }

    private static bool DetectsRecursion(string code)
    {
        foreach (Match m in Regex.Matches(code, @"\b(?:[\w<>\[\],]+)\s+(\w+)\s*\([^)]*\)\s*\{"))
        {
            var name = m.Groups[1].Value;
            if (Keywords.Contains(name) || name is "if" or "for" or "while" or "foreach" or "switch" or "catch" or "using" or "lock") continue;
            var bodyStart = m.Index + m.Length - 1;
            var (_, end) = LoopBody(code, bodyStart); // reuse brace matcher from '{'
            var body = code[bodyStart..Math.Min(code.Length, end + 1)];
            if (Regex.IsMatch(body, $@"\b{Regex.Escape(name)}\s*\(")) return true;
        }
        return false;
    }

    private static string ComplexityLabel(int depth, bool sorts, bool recursion, string code)
    {
        if (depth >= 3) return "O(n^3)";
        if (depth == 2) return "O(n^2)";
        if (sorts) return "O(n log n)";
        if (recursion && depth <= 1 && Regex.IsMatch(code, @"\w+\s*\([^)]*\)[^;]*\+[^;]*\w+\s*\(")) return "O(2^n) or O(n) depending on branching";
        if (depth == 1 || recursion) return "O(n)";
        return "O(1)";
    }

    private static IEnumerable<(string Name, Func<string, string, bool> Detect)> EdgeCasesFor(ProgrammingEvaluationRequest r)
    {
        var all = string.Join(" ", r.ExpectedTopics).ToLowerInvariant() + " " + r.QuestionText.ToLowerInvariant();
        var list = new List<(string, Func<string, string, bool>)>();

        bool NullOrEmpty(string raw, string s) =>
            Regex.IsMatch(raw, @"isnullorempty|isnullorwhitespace|== null|is null|!= null|\.length\s*(==|<|<=)\s*[012]\b|\.count\s*(==|<|<=)\s*[012]\b|len\(\w+\)\s*(==|<|<=)\s*[012]\b|if\s*\(\s*!\w+\s*\)|is none|not \w+:");

        list.Add(("null or empty input", NullOrEmpty));
        if (all.Contains("duplicate")) list.Add(("duplicate values", (raw, s) => Regex.IsMatch(raw, @"hashset|distinct|contains|containskey|trygetvalue|counter|\bset\(|!=|==")));
        if (all.Contains("overflow")) list.Add(("integer overflow", (raw, s) => Regex.IsMatch(raw, @"checked|long\b|xor|\^")));
        if (all.Contains("tie")) list.Add(("ties", (raw, s) => Regex.IsMatch(raw, @"dense_rank|rank\(|>=|<=")));
        if (all.Contains("no solution")) list.Add(("no solution found", (raw, s) => Regex.IsMatch(raw, @"return\s+(null|new int\[0\]|array\.empty|\[\]|none|-1|false)|throw")));
        if (all.Contains("unmatched")) list.Add(("unmatched closing bracket", (raw, s) => Regex.IsMatch(raw, @"count\s*==\s*0|\.count\s*>\s*0|isempty|stack\.count")));
        if (all.Contains("adjacent")) list.Add(("adjacent intervals", (raw, s) => Regex.IsMatch(raw, @"<=|>=")));
        if (all.Contains("cancellation") || all.Contains("cancellationtoken")) list.Add(("cancellation", (raw, s) => raw.Contains("cancellationtoken") || raw.Contains("throwifcancellationrequested")));
        return list;
    }

    private static bool TopicHint(string topic, string rawLower)
    {
        var t = topic.ToLowerInvariant();
        if (rawLower.Contains(t)) return true;
        var words = Regex.Split(t, @"[^a-z0-9#<>]+").Where(w => w.Length >= 4).ToList();
        return words.Count > 0 && words.Any(w => rawLower.Contains(w[..Math.Min(w.Length, w.Length - 1)]));
    }
}

public static class ProgrammingFollowUp
{
    /// <summary>Strong → optimization/scale probe; missing edge case → challenge it; weak → walk through an example.</summary>
    public static (bool Required, string? Question) Build(ProgrammingEvaluationRequest r, ProgrammingEvaluationResult e, double score, bool isFollowUp, IReadOnlyList<string> followUpTopics)
    {
        if (isFollowUp) return (false, null);
        if (e.EdgeCasesMissing.Count > 0)
            return (true, $"What does your solution return for {e.EdgeCasesMissing[0]}? Walk through it and show how you would handle it.");
        if (score >= 8)
        {
            var topic = followUpTopics.FirstOrDefault();
            return (true, topic is not null
                ? $"Your solution runs in about {e.TimeComplexity} time. How would you handle {topic}, and can you reduce time or space further?"
                : $"Your solution runs in about {e.TimeComplexity} time and {e.SpaceComplexity} space. How would it behave with a very large input, and what would you change?");
        }
        if (score <= 4)
            return (true, r.ExampleInput is null
                ? "Walk me through your approach step by step and say where you think it breaks."
                : $"Walk me through your code step by step on the input {r.ExampleInput}. What happens at each step?");
        return (false, null);
    }
}
