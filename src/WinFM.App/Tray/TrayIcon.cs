using System.Windows.Forms;

namespace WinFM.App.Tray;

internal sealed class TrayIcon : IDisposable
{
    public static readonly string AppName = $"WinFM V{typeof(TrayIcon).Assembly.GetName().Version!.ToString(3)}";

    private readonly NotifyIcon _icon;

    public TrayIcon(Action showOverview, Action showSettings, Action exit)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Übersicht öffnen", null, (_, _) => showOverview());
        menu.Items.Add("Einstellungen …", null, (_, _) => showSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => exit());

        _icon = new NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = AppName,
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) showOverview();
        };
    }

    // The tooltip is limited to 127 characters.
    public void SetStatus(string status)
    {
        string text = $"{AppName} – {status}";
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    public void Notify(string title, string text) => _icon.ShowBalloonTip(5000, title, text, ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
