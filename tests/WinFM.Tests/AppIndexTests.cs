using WinFM.Core.Launcher;

namespace WinFM.Tests;

public class AppIndexTests
{
    private sealed class FakeSource(params string[] names) : IAppSource
    {
        public int Calls;
        public string[] Names = names;

        public IReadOnlyList<AppEntry> GetApps()
        {
            Calls++;
            return Names.Select(n => new AppEntry(n, "id:" + n)).ToList();
        }
    }

    [Fact]
    public void Reload_PicksUpNewlyInstalledApps()
    {
        var source = new FakeSource("Notion");
        var index = new AppIndex(source);
        index.Search("spotify");

        source.Names = ["Notion", "Spotify"];
        index.Reload();

        Assert.Equal(["Spotify"], Names(index.Search("spotify")));
    }

    private static List<string> Names(IReadOnlyList<AppEntry> apps) => apps.Select(a => a.Name).ToList();

    [Fact]
    public void Typo_FindsApp()
    {
        var index = new AppIndex(new FakeSource("Notion", "Rechner", "Spotify"));

        Assert.Equal(["Notion"], Names(index.Search("nootion")));
    }

    [Fact]
    public void EmptyQuery_ReturnsNothing()
    {
        var index = new AppIndex(new FakeSource("Notion"));

        Assert.Empty(index.Search("  "));
    }

    [Fact]
    public void ExactMatch_RanksBeforeTypoMatch()
    {
        var index = new AppIndex(new FakeSource("Notion", "Notepad"));

        Assert.Equal(["Notepad", "Notion"], Names(index.Search("note")));
    }

    [Fact]
    public void MatchAtWordStart_RanksBeforeMatchInsideWord()
    {
        var index = new AppIndex(new FakeSource("Password Manager", "Microsoft Word"));

        Assert.Equal(["Microsoft Word", "Password Manager"], Names(index.Search("word")));
    }

    [Fact]
    public void Results_AreLimited()
    {
        var index = new AppIndex(new FakeSource("App 1", "App 2", "App 3", "App 4"));

        Assert.Equal(2, index.Search("app", max: 2).Count);
    }

    [Fact]
    public void Apps_AreLoadedOnce()
    {
        var source = new FakeSource("Notion");
        var index = new AppIndex(source);

        index.Search("notion");
        index.Search("note");

        Assert.Equal(1, source.Calls);
    }
}
