using System.Runtime.InteropServices;

namespace CursorCrosshair;

internal sealed class GlobalHotkeys : Control
{
    private const int WmHotkey = 0x0312;
    private const uint ControlShiftNoRepeat = 0x0002 | 0x0004 | 0x4000;
    private const int DrawingId = 1;
    private const int CaptureId = 2;

    public GlobalHotkeys()
    {
        DrawingRegistered = RegisterHotKey(Handle, DrawingId, ControlShiftNoRepeat, (uint)Keys.P);
        CaptureRegistered = RegisterHotKey(Handle, CaptureId, ControlShiftNoRepeat, (uint)Keys.S);
    }

    public bool DrawingRegistered { get; }
    public bool CaptureRegistered { get; }
    public event Action? DrawingPressed;
    public event Action? CapturePressed;

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey)
        {
            switch (message.WParam.ToInt32())
            {
                case DrawingId:
                    DrawingPressed?.Invoke();
                    return;
                case CaptureId:
                    CapturePressed?.Invoke();
                    return;
            }
        }

        base.WndProc(ref message);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && IsHandleCreated)
        {
            if (DrawingRegistered)
            {
                UnregisterHotKey(Handle, DrawingId);
            }

            if (CaptureRegistered)
            {
                UnregisterHotKey(Handle, CaptureId);
            }
        }

        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
