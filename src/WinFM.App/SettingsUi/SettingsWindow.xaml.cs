using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using WinFM.Core.Hotkeys;
using WinFM.Core.Logging;
using WinFM.Core.Settings;

namespace WinFM.App.SettingsUi;

internal partial class SettingsWindow : Window
{
    private readonly Autostart _autostart;
    private readonly string _exePath;
    private HotkeyGesture _gesture;
    private KeyboardHook? _recording;

    public SettingsWindow(AppSettings settings, Autostart autostart, string exePath)
    {
        InitializeComponent();
        _autostart = autostart;
        _exePath = exePath;
        _gesture = HotkeyGesture.TryParse(settings.Hotkey, out var g) ? g : HotkeyGesture.Default;
        HotkeyBox.Text = _gesture.Display;
        LauncherKeyBox.SelectedItem = LauncherKeyBox.Items.Cast<ComboBoxItem>()
            .FirstOrDefault(i => string.Equals((string)i.Tag, settings.LauncherKey, StringComparison.OrdinalIgnoreCase))
            ?? LauncherKeyBox.Items[0];
        OpenSingleHitBox.IsChecked = settings.OpenSingleHit;
        VirtualDesktopsBox.IsChecked = settings.VirtualDesktops;
        AutostartBox.IsChecked = autostart.IsEnabled(exePath);
        Loaded += (_, _) => HotkeyBox.Focus();
    }

    public AppSettings? Result { get; private set; }

    // Recording uses the hook because the shell takes Win combinations and the Copilot key before the window sees them.
    private void HotkeyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        StopRecording();
        var recorder = new HotkeyRecorder();
        nint window = new WindowInteropHelper(this).Handle;
        // WPF reports keyboard focus even while another program is in the foreground; its keys must not be swallowed.
        KeyAction OnKey(uint vk, bool down, HotkeyModifiers held) =>
            KeyboardHook.IsForeground(window) ? recorder.OnKey(vk, down, held) : KeyAction.Pass;
        _recording = new KeyboardHook(OnKey, () => Dispatcher.BeginInvoke(() =>
        {
            _gesture = recorder.Gesture!;
            HotkeyBox.Text = _gesture.Display;
        }));
        if (!_recording.Install()) Log.Error("Tastatur-Hook für die Hotkey-Aufnahme konnte nicht installiert werden.");
    }

    private void HotkeyBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => StopRecording();

    private void StopRecording()
    {
        _recording?.Dispose();
        _recording = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        StopRecording();
        base.OnClosed(e);
    }

    // IsCancel alone only closes windows opened with ShowDialog.
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (AutostartBox.IsChecked == true) _autostart.Enable(_exePath);
        else _autostart.Disable();

        Result = new AppSettings
        {
            Hotkey = _gesture.ToString(),
            LauncherKey = (string)((ComboBoxItem)LauncherKeyBox.SelectedItem).Tag,
            OpenSingleHit = OpenSingleHitBox.IsChecked == true,
            VirtualDesktops = VirtualDesktopsBox.IsChecked == true,
        };
        Close();
    }
}
