using System.Text;

namespace VoiceTranscription.Utilities;

/// <summary>
/// Normalizes transcript text for stable publishing and phrase comparison.
/// </summary>
internal static class TextNormalizer
{
    private static readonly string[] RejectedStandaloneAnnotations =
    [
        "[BLANK_AUDIO]",
        "[MUSIC]",
        "[NOISE]",
        "[SILENCE]",
        "[LAUGHTER]",
        "[LAUGHS]"
    ];

    /// <summary>
    /// Normalizes whitespace and trims transcript text.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var wroteWhitespace = false;

        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                if (builder.Length == 0 || wroteWhitespace)
                {
                    continue;
                }

                builder.Append(' ');
                wroteWhitespace = true;
                continue;
            }

            builder.Append(character);
            wroteWhitespace = false;
        }

        var normalized = builder.ToString().Trim();
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        foreach (var annotation in RejectedStandaloneAnnotations)
        {
            if (string.Equals(normalized, annotation, System.StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }
        }

        if (IsBracketedAnnotation(normalized))
        {
            return string.Empty;
        }

        return normalized;
    }

    /// <summary>
    /// Produces normalized lower-cased text for non-case-sensitive comparisons.
    /// </summary>
    public static string ToComparisonText(string? text) => Normalize(text).ToLowerInvariant();

    private static bool IsBracketedAnnotation(string text)
    {
        if (text.Length < 3 || text[0] != '[' || text[^1] != ']')
        {
            return false;
        }

        for (var index = 1; index < text.Length - 1; index++)
        {
            var character = text[index];
            if (char.IsLetter(character) || char.IsWhiteSpace(character) || character == '-' || character == '_')
            {
                continue;
            }

            return false;
        }

        return true;
    }
}
