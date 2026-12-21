using System.Windows.Forms;

namespace WinFM.App.Tray;

internal sealed class TrayIcon : IDisposable
{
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
            Icon = System.Drawing.SystemIcons.Application,
            Text = "WinFM",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) showOverview();
        };
    }

    // The tooltip is limited to 127 characters.
    public void SetStatus(string text) => _icon.Text = text.Length > 127 ? text[..127] : text;

    public void Notify(string title, string text) => _icon.ShowBalloonTip(5000, title, text, ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
