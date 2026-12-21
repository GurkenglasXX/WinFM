using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WinFM.Core.Hotkeys;
using WinFM.Core.Settings;

namespace WinFM.App.SettingsUi;

internal partial class SettingsWindow : Window
{
    private readonly Autostart _autostart;
    private readonly string _exePath;
    private HotkeyGesture _gesture;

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
        AutostartBox.IsChecked = autostart.IsEnabled(exePath);
        Loaded += (_, _) => HotkeyBox.Focus();
    }

    public AppSettings? Result { get; private set; }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = CurrentModifiers();
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (HotkeyGesture.FromKey(vk, modifiers) is { } gesture)
        {
            _gesture = gesture;
            HotkeyBox.Text = gesture.Display;
            e.Handled = true;
        }
        // Everything else (Tab, Enter, Esc, single modifiers) keeps its normal meaning.
    }

    private static HotkeyModifiers CurrentModifiers()
    {
        var m = HotkeyModifiers.None;
        if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl)) m |= HotkeyModifiers.Ctrl;
        if (Keyboard.IsKeyDown(Key.LeftAlt) || Keyboard.IsKeyDown(Key.RightAlt)) m |= HotkeyModifiers.Alt;
        if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift)) m |= HotkeyModifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) m |= HotkeyModifiers.Win;
        return m;
    }

    private void CopilotButton_Click(object sender, RoutedEventArgs e)
    {
        HotkeyGesture.TryParse("Copilot", out _gesture);
        HotkeyBox.Text = _gesture.Display;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (AutostartBox.IsChecked == true) _autostart.Enable(_exePath);
        else _autostart.Disable();

        Result = new AppSettings
        {
            Hotkey = _gesture.ToString(),
            LauncherKey = (string)((ComboBoxItem)LauncherKeyBox.SelectedItem).Tag,
        };
        Close();
    }
}
