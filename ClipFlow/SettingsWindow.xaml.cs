using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Navigation;
using ClipFlow.Models;

namespace ClipFlow;

public partial class SettingsWindow : Window
{
    private HotkeyGesture _hotkey;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        StartupCheckBox.IsChecked = settings.StartWithWindows;
        _hotkey = settings.Hotkey.Clone();
        HotkeyBox.Text = _hotkey.DisplayText;
    }

    public AppSettings ResultSettings => new()
    {
        StartWithWindows = StartupCheckBox.IsChecked == true,
        Hotkey = _hotkey.Clone()
    };

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!HotkeyBox.IsKeyboardFocusWithin) return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            Keyboard.ClearFocus();
            HotkeyBox.Text = _hotkey.DisplayText;
            ErrorText.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
            Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            HotkeyBox.Text = "继续按一个按键…";
            e.Handled = true;
            return;
        }

        var modifiers = Keyboard.Modifiers;
        var isFunctionKey = key is >= Key.F1 and <= Key.F24;
        if (modifiers == ModifierKeys.None && !isFunctionKey)
        {
            ShowError("普通按键至少需要搭配 Ctrl、Alt、Shift 或 Win。F1-F24 可以单独使用。");
            e.Handled = true;
            return;
        }

        var virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey <= 0)
        {
            ShowError("这个按键不能注册为全局快捷键，请换一个组合。");
            e.Handled = true;
            return;
        }

        _hotkey = new HotkeyGesture
        {
            Modifiers = (uint)modifiers,
            VirtualKey = (uint)virtualKey
        };
        HotkeyBox.Text = _hotkey.DisplayText;
        ErrorText.Visibility = Visibility.Collapsed;
        Keyboard.ClearFocus();
        e.Handled = true;
    }

    private void HotkeyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        HotkeyBox.Text = "请按下快捷键…";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void AuthorLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}
