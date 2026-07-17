using System.Text.Json.Serialization;
using System.Windows.Input;

namespace ClipFlow.Models;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    public HotkeyGesture Hotkey { get; set; } = HotkeyGesture.Default;

    public AppSettings Clone() => new()
    {
        StartWithWindows = StartWithWindows,
        Hotkey = Hotkey.Clone()
    };
}

public sealed class HotkeyGesture
{
    public static HotkeyGesture Default => new()
    {
        Modifiers = (uint)ModifierKeys.Alt,
        VirtualKey = 0x56
    };

    public uint Modifiers { get; set; }
    public uint VirtualKey { get; set; }

    [JsonIgnore]
    public bool IsValid => VirtualKey is > 0 and <= 0xFE;

    [JsonIgnore]
    public string DisplayText
    {
        get
        {
            var parts = new List<string>();
            var modifiers = (ModifierKeys)Modifiers;
            if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            parts.Add(GetKeyDisplayName(KeyInterop.KeyFromVirtualKey((int)VirtualKey)));
            return string.Join(" + ", parts);
        }
    }

    public HotkeyGesture Clone() => new() { Modifiers = Modifiers, VirtualKey = VirtualKey };

    private static string GetKeyDisplayName(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + key - Key.D0)).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num " + (char)('0' + key - Key.NumPad0),
        Key.OemPlus => "+",
        Key.OemMinus => "-",
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemQuestion => "/",
        Key.OemSemicolon => ";",
        Key.OemQuotes => "'",
        Key.OemOpenBrackets => "[",
        Key.OemCloseBrackets => "]",
        Key.OemPipe => "\\",
        Key.Return => "Enter",
        Key.Escape => "Esc",
        Key.Space => "Space",
        Key.Back => "Backspace",
        _ => key.ToString()
    };
}
