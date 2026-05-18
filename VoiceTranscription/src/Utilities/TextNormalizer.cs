using System.Text;

namespace VoiceTranscription.Utilities;

/// <summary>
/// Normalizes transcript text for stable publishing and phrase comparison.
/// </summary>
internal static class TextNormalizer {
    /// <summary>
    /// Produces normalized lower-cased text for non-case-sensitive comparisons.
    /// </summary>
    public static string ToComparisonText(string? text) => Normalize(text).ToLowerInvariant();

    /// <summary>
    /// Normalizes whitespace and trims transcript text.
    /// Returns <see cref="string.Empty"/> for blank input or annotation-only text.
    /// </summary>
    public static string Normalize(string? text) {
        if (string.IsNullOrWhiteSpace(text)) {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var wroteWhitespace = false;

        foreach (var character in text) {
            if (char.IsWhiteSpace(character)) {
                if (builder.Length > 0 && !wroteWhitespace) {
                    builder.Append(' ');
                    wroteWhitespace = true;
                }

                continue;
            }

            builder.Append(character);
            wroteWhitespace = false;
        }

        // Remove a possible trailing space without a string allocation
        if (builder.Length > 0 && builder[^1] == ' ') {
            builder.Length--;
        }

        if (builder.Length == 0 || IsBracketedAnnotation(builder)) {
            return string.Empty;
        }

        return builder.ToString();
    }

    // Checks the StringBuilder directly to avoid an intermediate ToString() allocation.
    private static bool IsBracketedAnnotation(StringBuilder text) {
        if (text.Length < 3 || text[0] != '[' || text[^1] != ']') {
            return false;
        }

        for (var i = 1; i < text.Length - 1; i++) {
            var ch = text[i];
            if (char.IsLetter(ch) || char.IsWhiteSpace(ch) || ch == '-' || ch == '_') {
                continue;
            }

            return false;
        }

        return true;
    }
}
