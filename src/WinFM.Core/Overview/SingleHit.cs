namespace WinFM.Core.Overview;

public static class SingleHit
{
    // Only a growing query opens: while deleting, the user is still correcting the search.
    public static bool ShouldOpen(string previousQuery, string query, int hits) =>
        hits == 1 && query.Length > previousQuery.Length && !string.IsNullOrWhiteSpace(query);
}
