using WinFM.Core.Windows;

namespace WinFM.Tests;

public class WindowFilterTests
{
    private static readonly Guid CurrentDesktop = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherDesktop = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static WindowCandidate Normal() => new(
        IsVisible: true,
        Title: "Editor",
        ClassName: "Notepad",
        ExStyle: 0,
        HasOwner: false,
        IsOwnProcess: false,
        CloakFlags: 0,
        DesktopId: CurrentDesktop,
        OnCurrentDesktop: true);

    private static FilterDecision Evaluate(WindowCandidate c, bool includeOtherDesktops = false) =>
        WindowFilter.Evaluate(c, includeOtherDesktops);

    [Fact]
    public void NormalWindow_IsIncluded()
    {
        Assert.True(Evaluate(Normal()).Include);
    }

    [Fact]
    public void InvisibleWindow_IsExcluded()
    {
        var d = Evaluate(Normal() with { IsVisible = false });
        Assert.False(d.Include);
        Assert.Equal(FilterReason.Invisible, d.Reason);
    }

    [Fact]
    public void EmptyTitle_IsExcluded()
    {
        Assert.Equal(FilterReason.NoTitle, Evaluate(Normal() with { Title = "  " }).Reason);
    }

    [Fact]
    public void OwnProcess_IsExcluded()
    {
        Assert.Equal(FilterReason.OwnProcess, Evaluate(Normal() with { IsOwnProcess = true }).Reason);
    }

    [Fact]
    public void ToolWindow_IsExcluded()
    {
        Assert.Equal(FilterReason.ToolWindow, Evaluate(Normal() with { ExStyle = WindowFilter.WS_EX_TOOLWINDOW }).Reason);
    }

    [Fact]
    public void ToolWindowWithAppWindowStyle_IsIncluded()
    {
        var c = Normal() with { ExStyle = WindowFilter.WS_EX_TOOLWINDOW | WindowFilter.WS_EX_APPWINDOW };
        Assert.True(Evaluate(c).Include);
    }

    [Fact]
    public void NoActivateWindow_IsExcluded()
    {
        Assert.Equal(FilterReason.NoActivate, Evaluate(Normal() with { ExStyle = WindowFilter.WS_EX_NOACTIVATE }).Reason);
    }

    [Fact]
    public void OwnedWindow_IsExcluded()
    {
        Assert.Equal(FilterReason.Owned, Evaluate(Normal() with { HasOwner = true }).Reason);
    }

    [Fact]
    public void OwnedWindowWithAppWindowStyle_IsIncluded()
    {
        Assert.True(Evaluate(Normal() with { HasOwner = true, ExStyle = WindowFilter.WS_EX_APPWINDOW }).Include);
    }

    [Theory]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    public void ShellWindows_AreExcluded(string className)
    {
        Assert.Equal(FilterReason.ShellWindow, Evaluate(Normal() with { ClassName = className }).Reason);
    }

    [Fact]
    public void CloakedOnCurrentDesktop_IsExcluded()
    {
        var d = Evaluate(Normal() with { CloakFlags = WindowFilter.DWM_CLOAKED_APP });
        Assert.Equal(FilterReason.Cloaked, d.Reason);
    }

    [Fact]
    public void CloakedWithoutDesktopId_IsExcluded()
    {
        var d = Evaluate(Normal() with { CloakFlags = WindowFilter.DWM_CLOAKED_SHELL, DesktopId = null, OnCurrentDesktop = null });
        Assert.Equal(FilterReason.Cloaked, d.Reason);
    }

    [Fact]
    public void CloakedOnOtherDesktop_IsExcludedAsOtherDesktop_WhenNotRequested()
    {
        var d = Evaluate(Normal() with { CloakFlags = WindowFilter.DWM_CLOAKED_SHELL, DesktopId = OtherDesktop, OnCurrentDesktop = false });
        Assert.False(d.Include);
        Assert.Equal(FilterReason.OtherDesktop, d.Reason);
    }

    [Fact]
    public void CloakedOnOtherDesktop_IsIncluded_WhenRequested()
    {
        var d = Evaluate(Normal() with { CloakFlags = WindowFilter.DWM_CLOAKED_SHELL, DesktopId = OtherDesktop, OnCurrentDesktop = false }, includeOtherDesktops: true);
        Assert.True(d.Include);
        Assert.Equal(FilterReason.OtherDesktop, d.Reason);
    }

    [Fact]
    public void UncloakedWindowNotOnCurrentDesktop_IsIncluded()
    {
        Assert.True(Evaluate(Normal() with { OnCurrentDesktop = false }).Include);
    }

    [Fact]
    public void EmptyGuidDesktop_IsTreatedAsUnknown()
    {
        var d = Evaluate(Normal() with { CloakFlags = WindowFilter.DWM_CLOAKED_SHELL, DesktopId = Guid.Empty, OnCurrentDesktop = false }, includeOtherDesktops: true);
        Assert.Equal(FilterReason.Cloaked, d.Reason);
    }
}
