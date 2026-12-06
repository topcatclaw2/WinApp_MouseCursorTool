using System.ComponentModel;
using System.Runtime.InteropServices;

namespace CursorCrosshair;

internal sealed class GlobalInputHooks : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const int HcAction = 0;
    private const int WmMouseMove = 0x0200;
    private const int WmLeftButtonDown = 0x0201;
    private const int WmLeftButtonUp = 0x0202;
    private const int VkEscape = 0x1B;
    private const uint LlkhfUp = 0x80;

    private readonly HookProcedure _keyboardProcedure;
    private readonly HookProcedure _mouseProcedure;
    private IntPtr _keyboardHook;
    private IntPtr _mouseHook;
    private bool _enabled;
    private bool _mouseCaptureEnabled;
    private bool _capturedPress;
    private bool _strokeInProgress;
    private bool _escapeIsDown;

    public GlobalInputHooks()
    {
        _keyboardProcedure = KeyboardHookCallback;
        _mouseProcedure = MouseHookCallback;
    }

    public event Action<Point>? StrokeStarted;
    public event Action<Point>? StrokeContinued;
    public event Action<Point>? StrokeEnded;
    public event Action? EscapePressed;
    public bool EscapeEnabled { get; set; }
    public Func<Point, bool>? ShouldPassLeftPress { get; init; }

    public bool MouseCaptureEnabled
    {
        set
        {
            _mouseCaptureEnabled = value;
            if (!value)
            {
                _strokeInProgress = false;
            }
        }
    }

    public bool Start(out string error)
    {
        if (_enabled)
        {
            error = string.Empty;
            return true;
        }

        var moduleHandle = GetModuleHandle(null);
        _mouseHook = SetWindowsHookEx(WhMouseLl, _mouseProcedure, moduleHandle, 0);
        if (_mouseHook == IntPtr.Zero)
        {
            error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
            return false;
        }

        _keyboardHook = SetWindowsHookEx(WhKeyboardLl, _keyboardProcedure, moduleHandle, 0);
        if (_keyboardHook == IntPtr.Zero)
        {
            error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
            Dispose();
            return false;
        }

        _enabled = true;
        error = string.Empty;
        return true;
    }

    public void Dispose()
    {
        _enabled = false;
        MouseCaptureEnabled = false;
        EscapeEnabled = false;
        _capturedPress = false;
        _escapeIsDown = false;

        if (_keyboardHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }

        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    private IntPtr MouseHookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code == HcAction && _enabled)
        {
            var nativeMessage = message.ToInt32();
            if (nativeMessage == WmLeftButtonDown && _mouseCaptureEnabled)
            {
                var point = ReadPoint(data);
                if (ShouldPassLeftPress?.Invoke(point) != true)
                {
                    _capturedPress = true;
                    _strokeInProgress = true;
                    StrokeStarted?.Invoke(point);
                    return new IntPtr(1);
                }
            }

            if (nativeMessage == WmMouseMove && _strokeInProgress)
            {
                StrokeContinued?.Invoke(ReadPoint(data));
            }

            // Consume the matching release even if a shortcut paused the stroke.
            if (nativeMessage == WmLeftButtonUp && _capturedPress)
            {
                _capturedPress = false;
                if (_strokeInProgress)
                {
                    _strokeInProgress = false;
                    StrokeEnded?.Invoke(ReadPoint(data));
                }

                return new IntPtr(1);
            }
        }

        return CallNextHookEx(_mouseHook, code, message, data);
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code != HcAction || !_enabled || (!EscapeEnabled && !_escapeIsDown))
        {
            return CallNextHookEx(_keyboardHook, code, message, data);
        }

        var keyData = Marshal.PtrToStructure<LowLevelKeyboardData>(data);
        if (keyData.VirtualKey == VkEscape)
        {
            if ((keyData.Flags & LlkhfUp) != 0)
            {
                var wasCaptured = _escapeIsDown;
                _escapeIsDown = false;
                return wasCaptured ? new IntPtr(1) : CallNextHookEx(_keyboardHook, code, message, data);
            }

            if (!_escapeIsDown)
            {
                _escapeIsDown = true;
                EscapePressed?.Invoke();
            }

            return new IntPtr(1);
        }

        return CallNextHookEx(_keyboardHook, code, message, data);
    }

    private static Point ReadPoint(IntPtr data)
    {
        var point = Marshal.PtrToStructure<LowLevelMouseData>(data).Point;
        return new Point(point.X, point.Y);
    }

    private delegate IntPtr HookProcedure(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LowLevelMouseData
    {
        public NativePoint Point;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LowLevelKeyboardData
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookType,
        HookProcedure callback,
        IntPtr moduleHandle,
        uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(
        IntPtr hookHandle,
        int code,
        IntPtr message,
        IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
