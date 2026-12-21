using WinFM.Core.Windows;

namespace WinFM.Core.Overview;

public static class WindowQuery
{
    public static bool Matches(WindowInfo window, string query) => Score(window, query) is not null;

    // Sum of typos over all tokens; 0 = every token found exactly, null = no match.
    public static int? Score(WindowInfo window, string query)
    {
        int total = 0;
        foreach (var token in query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            int? cost = TokenCost(window, token);
            if (cost is null) return null;
            total += cost.Value;
        }
        return total;
    }

    private static int? TokenCost(WindowInfo window, string token)
    {
        if (window.Title.Contains(token, StringComparison.OrdinalIgnoreCase)
            || window.ProcessName.Contains(token, StringComparison.OrdinalIgnoreCase))
            return 0;

        int allowed = token.Length >= 8 ? 2 : token.Length >= 4 ? 1 : 0;
        if (allowed == 0) return null;

        string t = token.ToLowerInvariant();
        int best = int.MaxValue;
        foreach (var word in Words(window.Title).Concat(Words(window.ProcessName)))
        {
            // Compare against word prefixes so a typo in a half-typed word still matches.
            int from = Math.Max(1, t.Length - allowed);
            int to = Math.Min(word.Length, t.Length + allowed);
            for (int len = from; len <= to; len++)
                best = Math.Min(best, Distance(t, word.AsSpan(0, len)));
        }
        return best <= allowed ? best : null;
    }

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

public static class GridLayout
{
    public static int Columns(int count, double width, double height, double tileAspect)
    {
        if (count <= 1) return 1;
        int best = 1;
        double bestTileWidth = 0;
        for (int cols = 1; cols <= count; cols++)
        {
            int rows = (count + cols - 1) / cols;
            double tileWidth = Math.Min(width / cols, height / rows * tileAspect);
            if (tileWidth > bestTileWidth)
            {
                bestTileWidth = tileWidth;
                best = cols;
            }
        }
        return best;
    }
}

public enum NavDirection { Left, Right, Up, Down }

public static class GridNavigation
{
    public static int Move(int index, NavDirection direction, int count, int columns)
    {
        if (count <= 0) return -1;
        index = Math.Clamp(index, 0, count - 1);
        int lastRow = (count - 1) / columns;
        return direction switch
        {
            NavDirection.Left => Math.Max(0, index - 1),
            NavDirection.Right => Math.Min(count - 1, index + 1),
            NavDirection.Up => index - columns >= 0 ? index - columns : index,
            NavDirection.Down => index + columns < count ? index + columns
                : index / columns < lastRow ? count - 1 : index,
            _ => index,
        };
    }
}
