using System.Globalization;

namespace WinFM.Core;

public sealed record StartupOptions(TimeSpan? ExitAfter, bool ShowOnStart)
{
    public bool SettingsOnStart { get; init; }

    public static StartupOptions Parse(string[] args)
    {
        TimeSpan? exitAfter = null;
        int i = Array.IndexOf(args, "--exit-after");
        if (i >= 0 && i + 1 < args.Length
            && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) && seconds > 0)
            exitAfter = TimeSpan.FromSeconds(seconds);
        return new StartupOptions(exitAfter, args.Contains("--show")) { SettingsOnStart = args.Contains("--settings") };
    }
}
