using System.Text.RegularExpressions;

public static class TextNormalizer
{
    // Static, built once: creating a Regex per call is expensive on big documents.
    // Safe to use from a background thread.
    private static readonly Regex SingleNewline =
        new Regex(@"(?<!\n)\n(?!\n)", RegexOptions.Compiled);

    // "EUR 1.234.567" -> "EUR 1234567" (removes thousands separators after a currency)
    private static readonly Regex EuroThousands =
        new Regex(@"(?<=(?:€|Euro|EUR)\s?)(\d{1,3}(?:\.\d{3})+)\b", RegexOptions.Compiled);

    // Collapses line-wrap newlines into spaces, so SentenceSplitter
    // (which treats \n as a sentence delimiter) doesn't break sentences
    // mid-way just because the PDF wrapped a line at that point.
    public static string NormalizeForChunking(string text)
    {
        // Unify line endings so stray \r don't trigger SentenceSplitter.
        string unified = text.Replace("\r\n", "\n").Replace("\r", "\n");

        // Single newlines (line wraps) -> space; double newlines (paragraphs) are kept.
        string normalized = SingleNewline.Replace(unified, " ");

        // Remove thousands separators in euro amounts.
        normalized = EuroThousands.Replace(normalized, m => m.Value.Replace(".", ""));

        return normalized.Trim();
    }
}