namespace WinFM.Core.Windows;

public sealed record WindowCandidate(
    bool IsVisible,
    string Title,
    string ClassName,
    int ExStyle,
    bool HasOwner,
    bool IsOwnProcess,
    int CloakFlags,
    Guid? DesktopId,
    bool? OnCurrentDesktop);

public enum FilterReason { Ok, Invisible, NoTitle, OwnProcess, ToolWindow, NoActivate, Owned, ShellWindow, Cloaked, OtherDesktop }

public readonly record struct FilterDecision(bool Include, FilterReason Reason);

public static class WindowFilter
{
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_APPWINDOW = 0x00040000;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int DWM_CLOAKED_APP = 0x1;
    public const int DWM_CLOAKED_SHELL = 0x2;

    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
    };

    public static FilterDecision Evaluate(WindowCandidate c, bool includeOtherDesktops)
    {
        if (!c.IsVisible) return Exclude(FilterReason.Invisible);
        if (c.IsOwnProcess) return Exclude(FilterReason.OwnProcess);
        if (string.IsNullOrWhiteSpace(c.Title)) return Exclude(FilterReason.NoTitle);
        if (ShellClasses.Contains(c.ClassName)) return Exclude(FilterReason.ShellWindow);

        bool appWindow = (c.ExStyle & WS_EX_APPWINDOW) != 0;
        if (!appWindow)
        {
            if ((c.ExStyle & WS_EX_TOOLWINDOW) != 0) return Exclude(FilterReason.ToolWindow);
            if ((c.ExStyle & WS_EX_NOACTIVATE) != 0) return Exclude(FilterReason.NoActivate);
            if (c.HasOwner) return Exclude(FilterReason.Owned);
        }

        if (c.CloakFlags != 0)
        {
            // Fenster auf anderen virtuellen Desktops sind ebenfalls cloaked; nur die bekannte Desktop-ID trennt sie von Geisterfenstern.
            bool knownDesktop = c.DesktopId is { } id && id != Guid.Empty;
            if (knownDesktop && c.OnCurrentDesktop == false)
                return new FilterDecision(includeOtherDesktops, FilterReason.OtherDesktop);
            return Exclude(FilterReason.Cloaked);
        }

        return new FilterDecision(true, FilterReason.Ok);
    }

    private static FilterDecision Exclude(FilterReason reason) => new(false, reason);
}
