namespace KopolArt.Mobile.Helpers;

public static class SettingsSearchHelper
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        return text
            .Trim()
            .ToLowerInvariant()
            .Replace('\u064A', '\u06CC') // Arabic Yeh -> Persian Yeh
            .Replace('\u0643', '\u06A9') // Arabic Kaf -> Persian Kaf
            .Replace('\u200C', ' ')      // ZWNJ -> space
            .Replace('\u200E', ' ')      // LRM -> space
            .Replace('\u200F', ' ')      // RLM -> space
            .Replace("آ", "ا");
    }

    public static bool Matches(string? normalizedQuery, params string[] terms)
    {
        if (string.IsNullOrEmpty(normalizedQuery))
            return true;

        var tokens = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return true;

        var haystack = Normalize(string.Join(' ', terms));
        foreach (var token in tokens)
        {
            if (!haystack.Contains(token, StringComparison.Ordinal))
                return false;
        }

        return true;
    }
}
