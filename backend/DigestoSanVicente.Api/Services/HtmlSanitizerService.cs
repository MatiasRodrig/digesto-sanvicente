using System.Text.RegularExpressions;

namespace DigestoSanVicente.Api.Services;

public sealed partial class HtmlSanitizerService
{
    public string Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var cleaned = DangerousBlockRegex().Replace(html, string.Empty);
        cleaned = DangerousVoidTagRegex().Replace(cleaned, string.Empty);
        cleaned = EventHandlerDoubleQuoteRegex().Replace(cleaned, string.Empty);
        cleaned = EventHandlerSingleQuoteRegex().Replace(cleaned, string.Empty);
        cleaned = EventHandlerUnquotedRegex().Replace(cleaned, string.Empty);
        cleaned = DangerousUriRegex().Replace(cleaned, "href=\"#\"");
        cleaned = DangerousSrcUriRegex().Replace(cleaned, "src=\"\"");
        return cleaned.Trim();
    }

    [GeneratedRegex(@"<\s*(script|iframe|object|embed|style|form|noscript|template)\b[^>]*>[\s\S]*?<\s*/\s*\1\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousBlockRegex();

    [GeneratedRegex(@"<\s*(script|iframe|object|embed|style|form|input|button|select|textarea|meta|link|base)\b[^>]*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousVoidTagRegex();

    [GeneratedRegex(@"\s+on[a-z0-9_-]+\s*=\s*""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex EventHandlerDoubleQuoteRegex();

    [GeneratedRegex(@"\s+on[a-z0-9_-]+\s*=\s*'[^']*'", RegexOptions.IgnoreCase)]
    private static partial Regex EventHandlerSingleQuoteRegex();

    [GeneratedRegex(@"\s+on[a-z0-9_-]+\s*=\s*[^\s>]+", RegexOptions.IgnoreCase)]
    private static partial Regex EventHandlerUnquotedRegex();

    [GeneratedRegex(@"\bhref\s*=\s*[""']?\s*(?:javascript|vbscript|data\s*:\s*text/html)\s*:[^""'\s>]*[""']?", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousUriRegex();

    [GeneratedRegex(@"\bsrc\s*=\s*[""']?\s*(?:javascript|vbscript|data\s*:\s*text/html)\s*:[^""'\s>]*[""']?", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousSrcUriRegex();
}
