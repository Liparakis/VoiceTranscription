using System.Text;

namespace VoiceTranscription.Utilities;

/// <summary>
/// Normalizes transcript text for stable publishing and phrase comparison.
/// </summary>
internal static class TextNormalizer
{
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

        return builder.ToString().Trim();
    }

    /// <summary>
    /// Produces normalized lower-cased text for non-case-sensitive comparisons.
    /// </summary>
    public static string ToComparisonText(string? text) => Normalize(text).ToLowerInvariant();
}
