using System.Text;
using Google.Apis.Gmail.v1.Data;

namespace GmailRagAssistant.Core.Email;

/// <summary>Small helpers for decoding Gmail's base64url message bodies and building a raw RFC 2822 reply.</summary>
internal static class GmailMimeHelper
{
    public static string? GetHeader(MessagePart? payload, string name)
        => payload?.Headers?.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;

    public static string ExtractPlainTextBody(MessagePart? payload)
    {
        if (payload is null) return string.Empty;

        if (string.Equals(payload.MimeType, "text/plain", StringComparison.OrdinalIgnoreCase) && payload.Body?.Data is not null)
        {
            return DecodeBase64Url(payload.Body.Data);
        }

        if (payload.Parts is not null)
        {
            foreach (var part in payload.Parts)
            {
                var text = ExtractPlainTextBody(part);
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
        }

        if (string.Equals(payload.MimeType, "text/html", StringComparison.OrdinalIgnoreCase) && payload.Body?.Data is not null)
        {
            return System.Text.RegularExpressions.Regex.Replace(DecodeBase64Url(payload.Body.Data), "<[^>]+>", " ");
        }

        return string.Empty;
    }

    public static string DecodeBase64Url(string data)
    {
        var normalized = data.Replace('-', '+').Replace('_', '/');
        var padded = normalized.PadRight(normalized.Length + (4 - normalized.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(padded));
    }

    public static string EncodeBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    public static string BuildRawReply(string to, string subject, string? inReplyToMessageId, string bodyText)
    {
        var replySubject = subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? subject : $"Re: {subject}";
        var sb = new StringBuilder();
        sb.Append("To: ").Append(to).Append("\r\n");
        sb.Append("Subject: ").Append(replySubject).Append("\r\n");
        if (!string.IsNullOrWhiteSpace(inReplyToMessageId))
        {
            sb.Append("In-Reply-To: ").Append(inReplyToMessageId).Append("\r\n");
            sb.Append("References: ").Append(inReplyToMessageId).Append("\r\n");
        }
        sb.Append("Content-Type: text/plain; charset=UTF-8\r\n");
        sb.Append("\r\n");
        sb.Append(bodyText);

        return EncodeBase64Url(Encoding.UTF8.GetBytes(sb.ToString()));
    }
}
