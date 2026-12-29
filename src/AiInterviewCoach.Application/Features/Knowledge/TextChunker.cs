using System.Text;
using System.Text.RegularExpressions;

namespace AiInterviewCoach.Application.Features.Knowledge;

public sealed record TextChunk(string Text, int? PageNumber, string? Section);

/// <summary>
/// Splits documents into overlapping chunks that respect headings and paragraphs and keep page/section metadata.
/// Pure and deterministic.
/// </summary>
public static class TextChunker
{
    public const int TargetSize = 900;
    public const int MaxSize = 1400;
    public const int Overlap = 120;

    private static readonly Regex Heading = new(@"^\s{0,3}(#{1,6})\s+(.+?)\s*#*\s*$", RegexOptions.Compiled);
    private static readonly Regex Sentence = new(@"(?<=[.!?])\s+", RegexOptions.Compiled);

    public static IReadOnlyList<TextChunk> Chunk(IReadOnlyList<(int? Page, string Text)> pages)
    {
        var chunks = new List<TextChunk>();
        string? section = null;

        foreach (var (page, rawText) in pages)
        {
            var text = Normalize(rawText);
            if (text.Length == 0) continue;

            var buffer = new StringBuilder();
            string? bufferSection = section;

            void Flush()
            {
                var t = buffer.ToString().Trim();
                if (t.Length > 0) chunks.AddRange(Split(t, page, bufferSection));
                buffer.Clear();
            }

            foreach (var block in Regex.Split(text, @"\n{2,}"))
            {
                var trimmed = block.Trim();
                if (trimmed.Length == 0) continue;

                var firstLine = trimmed.Split('\n')[0];
                var h = Heading.Match(firstLine);
                if (h.Success)
                {
                    Flush();                        // a heading always starts a new chunk
                    section = h.Groups[2].Value.Trim();
                    bufferSection = section;
                    trimmed = trimmed.Length > firstLine.Length ? trimmed[firstLine.Length..].Trim() : string.Empty;
                    if (trimmed.Length == 0) continue;
                }

                if (buffer.Length > 0 && buffer.Length + trimmed.Length + 2 > TargetSize) { Flush(); bufferSection = section; }
                if (buffer.Length > 0) buffer.Append("\n\n");
                buffer.Append(trimmed);
            }
            Flush();
        }
        return AddOverlap(chunks);
    }

    private static string Normalize(string text) =>
        Regex.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ').Replace("\0", string.Empty), @"[  ]{2,}", " ").Trim();

    /// <summary>Hard-splits an oversized block on sentence boundaries (then on length) so no chunk exceeds MaxSize.</summary>
    private static IEnumerable<TextChunk> Split(string text, int? page, string? section)
    {
        if (text.Length <= MaxSize) { yield return new TextChunk(text, page, section); yield break; }

        var current = new StringBuilder();
        foreach (var sentence in Sentence.Split(text))
        {
            var s = sentence;
            while (s.Length > MaxSize) // pathological: no punctuation
            {
                if (current.Length > 0) { yield return new TextChunk(current.ToString().Trim(), page, section); current.Clear(); }
                yield return new TextChunk(s[..TargetSize].Trim(), page, section);
                s = s[TargetSize..];
            }
            if (current.Length + s.Length + 1 > TargetSize && current.Length > 0)
            {
                yield return new TextChunk(current.ToString().Trim(), page, section);
                current.Clear();
            }
            if (current.Length > 0) current.Append(' ');
            current.Append(s);
        }
        if (current.Length > 0) yield return new TextChunk(current.ToString().Trim(), page, section);
    }

    /// <summary>Prefixes each chunk (same section and page) with the tail of the previous one for retrieval continuity.</summary>
    private static List<TextChunk> AddOverlap(List<TextChunk> chunks)
    {
        var result = new List<TextChunk>(chunks.Count);
        for (var i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            if (i > 0 && chunks[i - 1].Section == c.Section && chunks[i - 1].PageNumber == c.PageNumber)
            {
                var prev = chunks[i - 1].Text;
                var tail = prev.Length <= Overlap ? prev : prev[^Overlap..];
                var cut = tail.IndexOf(' ');
                if (cut >= 0 && cut < tail.Length - 1) tail = tail[(cut + 1)..];
                c = c with { Text = tail + " ... " + c.Text };
            }
            result.Add(c);
        }
        return result;
    }
}
