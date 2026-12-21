namespace WinFM.Core.Text;

public static class FuzzyMatcher
{
    // Sum of typos over all query tokens; 0 = every token found exactly, null = no match.
    // Each token may match any of the fields.
    public static int? Score(string query, params string[] fields)
    {
        int total = 0;
        foreach (var token in query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            int? cost = TokenCost(token, fields);
            if (cost is null) return null;
            total += cost.Value;
        }
        return total;
    }

    private static int? TokenCost(string token, string[] fields)
    {
        if (fields.Any(f => f.Contains(token, StringComparison.OrdinalIgnoreCase)))
            return 0;

        int allowed = token.Length >= 8 ? 2 : token.Length >= 4 ? 1 : 0;
        if (allowed == 0) return null;

        string t = token.ToLowerInvariant();
        int best = int.MaxValue;
        foreach (var word in fields.SelectMany(Words))
        {
            // Compare against word prefixes so a typo in a half-typed word still matches.
            int from = Math.Max(1, t.Length - allowed);
            int to = Math.Min(word.Length, t.Length + allowed);
            for (int len = from; len <= to; len++)
                best = Math.Min(best, Distance(t, word.AsSpan(0, len)));
        }
        return best <= allowed ? best : null;
    }

    public static bool StartsWord(string text, string token) =>
        Words(text).Any(w => w.StartsWith(token, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Words(string text)
    {
        text = text.ToLowerInvariant();
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && char.IsLetterOrDigit(text[i])) continue;
            if (i > start) yield return text[start..i];
            start = i + 1;
        }
    }

    // Optimal string alignment distance (Damerau-Levenshtein with adjacent transpositions).
    private static int Distance(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }
}
