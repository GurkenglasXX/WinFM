using WinFM.Core.Overview;
using WinFM.Core.Windows;

namespace WinFM.Tests;

public class WindowQueryTests
{
    private static WindowInfo W(string title, string process) =>
        new(1, title, 1, process, "C", false, new WindowBounds(0, 0, 10, 10), null);

    [Fact]
    public void EmptyQuery_MatchesEverything()
    {
        Assert.True(WindowQuery.Matches(W("Editor", "notepad"), ""));
        Assert.True(WindowQuery.Matches(W("Editor", "notepad"), "   "));
    }

    [Fact]
    public void Query_MatchesTitleCaseInsensitive()
    {
        Assert.True(WindowQuery.Matches(W("Rechnung.pdf – Acrobat", "acrobat"), "RECHNUNG"));
    }

    [Fact]
    public void Query_MatchesProcessName()
    {
        Assert.True(WindowQuery.Matches(W("Unbenannt", "notepad"), "note"));
    }

    [Fact]
    public void AllTokensMustMatch_AcrossTitleAndProcess()
    {
        Assert.True(WindowQuery.Matches(W("WinFM – Visual Studio", "devenv"), "winfm devenv"));
        Assert.False(WindowQuery.Matches(W("WinFM – Visual Studio", "devenv"), "winfm notepad"));
    }

    [Fact]
    public void NonMatchingQuery_IsRejected()
    {
        Assert.False(WindowQuery.Matches(W("Editor", "notepad"), "explorer"));
    }

    [Theory]
    [InlineData("nootion")]
    [InlineData("notoin")]
    [InlineData("notin")]
    [InlineData("NOOTION")]
    public void OneTypo_StillMatches(string query)
    {
        Assert.True(WindowQuery.Matches(W("Meine Seite", "Notion"), query));
    }

    [Fact]
    public void TwoTypos_InMediumWord_AreRejected()
    {
        Assert.False(WindowQuery.Matches(W("Meine Seite", "Notion"), "nootoin"));
    }

    [Fact]
    public void TwoTypos_InLongWord_StillMatch()
    {
        Assert.True(WindowQuery.Matches(W("Konfiguration – Einstellungen", "app"), "konfigrationn"));
    }

    [Fact]
    public void ShortQuery_RequiresExactMatch()
    {
        Assert.False(WindowQuery.Matches(W("Editor", "notepad"), "edx"));
    }

    [Fact]
    public void TypoTolerance_AppliesPerToken()
    {
        Assert.True(WindowQuery.Matches(W("WinFM – Visual Studio", "devenv"), "visul stduio"));
        Assert.False(WindowQuery.Matches(W("WinFM – Visual Studio", "devenv"), "visul notepad"));
    }

    [Fact]
    public void ExactMatch_ScoresBetterThanTypoMatch()
    {
        int? exact = WindowQuery.Score(W("Notes", "cmd"), "note");
        int? fuzzy = WindowQuery.Score(W("Meine Seite", "Notion"), "note");

        Assert.Equal(0, exact);
        Assert.NotNull(fuzzy);
        Assert.True(fuzzy > exact);
    }

    [Fact]
    public void NoMatch_HasNoScore()
    {
        Assert.Null(WindowQuery.Score(W("Editor", "notepad"), "explorer"));
    }
}

public class WindowRankTests
{
    private static WindowInfo W(string title, bool otherDesktop = false) =>
        new(1, title, 1, "app", "C", false, new WindowBounds(0, 0, 10, 10), null, otherDesktop);

    private static string[] Titles(string query, params WindowInfo[] windows) =>
        WindowQuery.Rank(windows, query).Select(w => w.Title).ToArray();

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankQuery_KeepsOrderAndHidesOtherDesktops(string query) =>
        Assert.Equal(["Beta", "Alpha"], Titles(query, W("Beta"), W("Gamma", otherDesktop: true), W("Alpha")));

    [Fact]
    public void Query_FindsWindowsOnOtherDesktops() =>
        Assert.Equal(["Gamma"], Titles("gamma", W("Beta"), W("Gamma", otherDesktop: true)));

    [Fact]
    public void EqualHits_CurrentDesktopComesFirst() =>
        Assert.Equal(["Notes hier", "Notes dort"], Titles("notes", W("Notes dort", otherDesktop: true), W("Notes hier")));

    [Fact]
    public void ExactHitOnOtherDesktop_ComesBeforeTypoHit() =>
        Assert.Equal(["Notes", "Notiz"], Titles("note", W("Notiz"), W("Notes", otherDesktop: true)));
}

public class GridLayoutTests
{
    [Fact]
    public void SingleWindow_UsesOneColumn()
    {
        Assert.Equal(1, GridLayout.Columns(1, 1920, 1080, 1.6));
    }

    [Fact]
    public void FourWindowsOnWideScreen_UseTwoColumns()
    {
        Assert.Equal(2, GridLayout.Columns(4, 1920, 1080, 1.6));
    }

    [Fact]
    public void ManyWindows_UseMoreColumnsThanRows()
    {
        int cols = GridLayout.Columns(12, 1920, 1080, 1.6);
        int rows = (int)Math.Ceiling(12 / (double)cols);
        Assert.True(cols >= rows);
    }

    [Fact]
    public void ZeroWindows_ReturnsOneColumn()
    {
        Assert.Equal(1, GridLayout.Columns(0, 1920, 1080, 1.6));
    }
}

public class GridNavigationTests
{
    // Raster mit 3 Spalten, 8 Einträgen:
    // 0 1 2
    // 3 4 5
    // 6 7
    [Theory]
    [InlineData(4, NavDirection.Left, 3)]
    [InlineData(3, NavDirection.Left, 2)]
    [InlineData(0, NavDirection.Left, 0)]
    [InlineData(2, NavDirection.Right, 3)]
    [InlineData(7, NavDirection.Right, 7)]
    [InlineData(4, NavDirection.Up, 1)]
    [InlineData(1, NavDirection.Up, 1)]
    [InlineData(1, NavDirection.Down, 4)]
    [InlineData(5, NavDirection.Down, 7)]
    [InlineData(7, NavDirection.Down, 7)]
    public void Move_FollowsGrid(int from, NavDirection dir, int expected)
    {
        Assert.Equal(expected, GridNavigation.Move(from, dir, count: 8, columns: 3));
    }

    [Fact]
    public void Move_InEmptyGrid_ReturnsMinusOne()
    {
        Assert.Equal(-1, GridNavigation.Move(0, NavDirection.Right, count: 0, columns: 3));
    }
}
