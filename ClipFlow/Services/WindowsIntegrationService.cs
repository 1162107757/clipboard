using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using ClipFlow.Models;

namespace ClipFlow.Services;

public sealed class WindowsIntegrationService : IDisposable
{
    private const int WmClipboardUpdate = 0x031D;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkV = 0x56;
    private const int HotkeyId = 0x4346;
    private const uint KeyeventfKeyup = 0x0002;
    private const ushort VkControl = 0x11;

    private HwndSource? _source;
    private IntPtr _windowHandle;
    private string? _ignoredHash;
    private HotkeyGesture? _registeredHotkey;

    public event EventHandler<ClipboardTextEventArgs>? ClipboardTextChanged;
    public event EventHandler? HotkeyPressed;

    public void Attach(Window window, HotkeyGesture hotkey)
    {
        _windowHandle = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_windowHandle)
                  ?? throw new InvalidOperationException("无法获取窗口句柄。");
        _source.AddHook(WindowMessageHook);

        if (!AddClipboardFormatListener(_windowHandle))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法监听系统剪贴板。");

        if (!TryUpdateHotkey(hotkey, out var errorMessage))
            throw new Win32Exception(Marshal.GetLastWin32Error(), errorMessage);
    }

    public bool TryUpdateHotkey(HotkeyGesture hotkey, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (_windowHandle == IntPtr.Zero || !hotkey.IsValid)
        {
            errorMessage = "快捷键设置无效。";
            return false;
        }

        var previous = _registeredHotkey?.Clone();
        if (previous is not null) UnregisterHotKey(_windowHandle, HotkeyId);

        if (RegisterHotKey(_windowHandle, HotkeyId, hotkey.Modifiers | ModNoRepeat, hotkey.VirtualKey))
        {
            _registeredHotkey = hotkey.Clone();
            return true;
        }

        if (previous is not null)
        {
            RegisterHotKey(_windowHandle, HotkeyId,
                previous.Modifiers | ModNoRepeat, previous.VirtualKey);
            _registeredHotkey = previous;
        }

        errorMessage = $"无法注册 {hotkey.DisplayText}，它可能已被其他程序占用。";
        return false;
    }

    public async Task SetClipboardAndPasteAsync(string text, IntPtr targetWindow)
    {
        await SetClipboardTextAsync(text);

        if (targetWindow == IntPtr.Zero) return;
        SetForegroundWindow(targetWindow);
        await Task.Delay(80);

        var inputs = new[]
        {
            KeyboardInput(VkControl, 0),
            KeyboardInput((ushort)VkV, 0),
            KeyboardInput((ushort)VkV, KeyeventfKeyup),
            KeyboardInput(VkControl, KeyeventfKeyup)
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public async Task SetClipboardTextAsync(string text)
    {
        var ignoredHash = HashText(text);
        _ignoredHash = ignoredHash;
        await SetClipboardTextWithRetryAsync(text);
        _ = ClearIgnoredHashLaterAsync(ignoredHash);
    }

    private async Task ClearIgnoredHashLaterAsync(string ignoredHash)
    {
        await Task.Delay(1_000);
        if (_ignoredHash == ignoredHash) _ignoredHash = null;
    }

    public static IntPtr GetActiveWindow() => GetForegroundWindow();

    private IntPtr WindowMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }
        else if (msg == WmClipboardUpdate)
        {
            _ = ReadClipboardAsync();
        }

        return IntPtr.Zero;
    }

    private async Task ReadClipboardAsync()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                if (!System.Windows.Clipboard.ContainsText()) return;
                var text = System.Windows.Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText);
                if (string.IsNullOrWhiteSpace(text) || text.Length > 1_000_000) return;

                var hash = HashText(text);
                if (hash == _ignoredHash)
                {
                    _ignoredHash = null;
                    return;
                }

                ClipboardTextChanged?.Invoke(this,
                    new ClipboardTextEventArgs(text, GetClipboardOwnerProcessName()));
                return;
            }
            catch (ExternalException)
            {
                await Dispatcher.CurrentDispatcher.InvokeAsync(
                    () => { }, DispatcherPriority.Background);
                await Task.Delay(25 * (attempt + 1));
            }
        }
    }

    private static async Task SetClipboardTextWithRetryAsync(string text)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetText(text, System.Windows.TextDataFormat.UnicodeText);
                return;
            }
            catch (ExternalException) when (attempt < 4)
            {
                await Task.Delay(30 * (attempt + 1));
            }
        }
    }

    private static string GetClipboardOwnerProcessName()
    {
        try
        {
            var owner = GetClipboardOwner();
            if (owner == IntPtr.Zero) return "未知应用";
            GetWindowThreadProcessId(owner, out var processId);
            return processId == 0 ? "未知应用" : Process.GetProcessById((int)processId).ProcessName;
        }
        catch
        {
            return "未知应用";
        }
    }

    private static string HashText(string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    private static INPUT KeyboardInput(ushort virtualKey, uint flags) => new()
    {
        type = 1,
        U = new InputUnion
        {
            ki = new KEYBDINPUT { wVk = virtualKey, dwFlags = flags }
        }
    };

    public void Dispose()
    {
        if (_windowHandle != IntPtr.Zero)
        {
            if (_registeredHotkey is not null) UnregisterHotKey(_windowHandle, HotkeyId);
            RemoveClipboardFormatListener(_windowHandle);
        }
        _source?.RemoveHook(WindowMessageHook);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardOwner();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, INPUT[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }
}

public sealed class ClipboardTextEventArgs : EventArgs
{
    public ClipboardTextEventArgs(string text, string sourceApplication)
    {
        Text = text;
        SourceApplication = sourceApplication;
    }

    public string Text { get; }
    public string SourceApplication { get; }
}
