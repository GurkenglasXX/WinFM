using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinFM.Core.Capture;
using WinFM.Core.Desktops;
using WinFM.Core.Windows;

namespace WinFM.Probe;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0) return Usage();
        string[] rest = args[1..];
        return args[0] switch
        {
            "windows" => Windows(rest),
            "capture" => Capture(rest),
            "sendkeys" => SendKeys(rest),
            "type" => TypeText(rest),
            "screenshot" => Screenshot(rest),
            "activate" => Activate(rest),
            "apps" => Apps(rest),
            "desktops" => Desktops(rest),
            "click" => rest.Length == 2 && Keys.Click(int.Parse(rest[0]), int.Parse(rest[1])) ? 0 : 1,
            "hover" => rest.Length == 2 && Keys.Hover(int.Parse(rest[0]), int.Parse(rest[1])) ? 0 : 1,
            "drag" => rest.Length == 4 && Keys.Drag(int.Parse(rest[0]), int.Parse(rest[1]), int.Parse(rest[2]), int.Parse(rest[3])) ? 0 : 1,
            _ => Usage(),
        };
    }

    private static int Usage()
    {
        Console.Error.WriteLine("probe windows [--all]");
        Console.Error.WriteLine("probe capture <outdir>");
        Console.Error.WriteLine("probe sendkeys <combo> [combo ...]   z. B. ctrl+alt+space down enter");
        Console.Error.WriteLine("probe type <text>");
        Console.Error.WriteLine("probe screenshot <file.png>   (Monitor unter dem Mauszeiger, halbe Größe)");
        Console.Error.WriteLine("probe activate <0xHWND|titelteil>");
        Console.Error.WriteLine("probe apps [suche]   (ohne Suche: alle Apps)");
        Console.Error.WriteLine("probe desktops [create | switch <nr> | remove <nr> | move <0xHWND|titelteil> <nr>]   (nr ab 1)");
        Console.Error.WriteLine("probe click <x> <y>   (physische Bildschirmkoordinaten)");
        Console.Error.WriteLine("probe hover <x> <y>");
        Console.Error.WriteLine("probe drag <x1> <y1> <x2> <y2>");
        return 2;
    }

    private static int Windows(string[] args)
    {
        bool all = args.Contains("--all");
        var enumerator = new WindowEnumerator();
        foreach (var d in enumerator.EnumerateWithDecisions())
        {
            if (!all && d.Decision.Reason == FilterReason.Invisible) continue;
            var i = d.Info;
            string title = i.Title.Length > 40 ? i.Title[..40] : i.Title;
            Console.WriteLine(
                $"{(d.Decision.Include ? "+" : "-")} 0x{i.Handle:X8} {d.Decision.Reason,-12} cloak={d.Candidate.CloakFlags} cur={Fmt(d.Candidate.OnCurrentDesktop),-5} " +
                $"min={(i.IsMinimized ? 1 : 0)} {i.ProcessName,-20} {i.ClassName,-30} \"{title}\"");
        }
        return 0;
    }

    private static int Capture(string[] args)
    {
        if (args.Length < 1) return Usage();
        string dir = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(dir);
        var capture = new WindowCapture(new GdiCaptureBackend(), new CaptureCache());
        foreach (var w in new WindowEnumerator().GetSwitchableWindows())
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = capture.Capture(w.Handle);
            sw.Stop();
            string file = "-";
            if (r.Image is { } img)
            {
                file = Path.Combine(dir, $"{w.Handle:X8}_{Sanitize(w.ProcessName)}.png");
                SavePng(img, file);
            }
            Console.WriteLine($"0x{w.Handle:X8} {r.Source,-5} {r.Image?.Width,5}x{r.Image?.Height,-5} {sw.ElapsedMilliseconds,4} ms {w.ProcessName,-20} {file}");
        }
        return 0;
    }

    private static void SavePng(CapturedImage img, string file)
    {
        var bmp = BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Pbgra32, null, img.Pixels, img.Stride);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }

    private static int Activate(string[] args)
    {
        if (args.Length == 0) return Usage();
        if (FindWindow(string.Join(' ', args)) is not { } match) return 1;

        var method = new WindowActivator(new NativeActivationBackend()).Activate(match.Handle);
        var fg = new NativeActivationBackend().GetForeground();
        Console.WriteLine($"0x{match.Handle:X8} \"{match.Title}\" -> {method}, Vordergrund 0x{fg:X8}");
        return method == ActivationMethod.Failed ? 1 : 0;
    }

    private static WindowInfo? FindWindow(string target)
    {
        var windows = new WindowEnumerator { IncludeOtherDesktops = true }.GetSwitchableWindows();
        var match = target.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? windows.FirstOrDefault(w => w.Handle == nint.Parse(target[2..], System.Globalization.NumberStyles.HexNumber))
            : windows.FirstOrDefault(w => w.Title.Contains(target, StringComparison.OrdinalIgnoreCase));
        if (match is null) Console.Error.WriteLine($"Kein Fenster: {target}");
        return match;
    }

    private static int Desktops(string[] args)
    {
        using var service = ShellVirtualDesktopService.TryCreate(out var problem);
        if (service is null) { Console.Error.WriteLine(problem); return 1; }

        Guid Id(string number) => service.GetDesktops()[int.Parse(number) - 1].Id;
        switch (args)
        {
            case []: break;
            case ["create"]: service.Create(); break;
            case ["switch", var nr]: service.Switch(Id(nr)); break;
            case ["remove", var nr]: service.Remove(Id(nr)); break;
            case ["move", var target, var nr]:
                if (FindWindow(target) is not { } window) return 1;
                service.MoveWindow(window.Handle, Id(nr));
                break;
            default: return Usage();
        }
        foreach (var d in service.GetDesktops())
            Console.WriteLine($"{(d.IsCurrent ? "*" : " ")} {d.Id} {d.Name}");
        return 0;
    }

    private static int Apps(string[] args)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var source = new WinFM.Core.Launcher.ShellAppsFolderSource();
        var all = source.GetApps();
        Console.WriteLine($"{all.Count} Apps in {sw.ElapsedMilliseconds} ms");
        var shown = args.Length == 0 ? all : new WinFM.Core.Launcher.AppIndex(source).Search(string.Join(' ', args));
        foreach (var a in shown)
            Console.WriteLine($"{a.Name,-45} {a.AppId}");
        return 0;
    }

    private static string Sanitize(string s) => string.Concat(s.Where(char.IsLetterOrDigit));

    private static int SendKeys(string[] args)
    {
        if (args.Length == 0) return Usage();
        foreach (var combo in args)
        {
            if (!Keys.SendCombo(combo)) { Console.Error.WriteLine($"SendInput fehlgeschlagen: {combo}"); return 1; }
            Thread.Sleep(150);
        }
        return 0;
    }

    private static int TypeText(string[] args)
    {
        if (args.Length == 0) return Usage();
        return Keys.SendText(string.Join(' ', args)) ? 0 : 1;
    }

    private static int Screenshot(string[] args)
    {
        if (args.Length < 1) return Usage();
        var img = GdiCaptureBackend.CaptureScreen(Monitors.UnderCursor());
        if (img is null) { Console.Error.WriteLine("Screenshot fehlgeschlagen"); return 1; }
        var bmp = BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Pbgra32, null, img.Pixels, img.Stride);
        var scaled = new TransformedBitmap(bmp, new ScaleTransform(0.5, 0.5));
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(scaled));
        using var fs = File.Create(Path.GetFullPath(args[0]));
        enc.Save(fs);
        Console.WriteLine($"{img.Width}x{img.Height} → {Path.GetFullPath(args[0])}");
        return 0;
    }

    private static string Fmt(bool? b) => b is null ? "?" : b.Value ? "ja" : "nein";
}
