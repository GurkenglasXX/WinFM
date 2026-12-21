using WinFM.Core.Text;

namespace WinFM.Core.Launcher;

public sealed record AppEntry(string Name, string AppId);

public interface IAppSource
{
    IReadOnlyList<AppEntry> GetApps();
}

public sealed class AppIndex(IAppSource source)
{
    private volatile IReadOnlyList<AppEntry>? _apps;

    // Safe to call from a background thread; searches keep using the old list until the new one is ready.
    public void Reload() => _apps = source.GetApps();

    public IReadOnlyList<AppEntry> Search(string query, int max = 8)
    {
        var tokens = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return [];

        _apps ??= source.GetApps();
        return _apps
            .Select(a => (App: a, Score: FuzzyMatcher.Score(query, a.Name)))
            .Where(x => x.Score is not null)
            .OrderBy(x => x.Score)
            .ThenBy(x => FuzzyMatcher.StartsWord(x.App.Name, tokens[0]) ? 0 : 1)
            .ThenBy(x => x.App.Name.Length)
            .Take(max)
            .Select(x => x.App)
            .ToList();
    }
}
