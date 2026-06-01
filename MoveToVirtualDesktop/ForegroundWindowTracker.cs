namespace MoveToVirtualDesktop;

internal sealed class ForegroundWindowTracker : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WineventOutOfContext = 0x0000;
    private const uint WineventSkipOwnProcess = 0x0002;

    private static readonly HashSet<string> IgnoredWindowClasses = new(StringComparer.Ordinal)
    {
        "NotifyIconOverflowWindow",
        "Progman",
        "Shell_SecondaryTrayWnd",
        "Shell_TrayWnd",
        "WorkerW"
    };

    private readonly NativeMethods.WinEventProc _callback;
    private readonly IntPtr _hook;
    private IntPtr _lastUsableWindow;

    public ForegroundWindowTracker()
    {
        _callback = OnForegroundChanged;
        _lastUsableWindow = GetUsableWindowOrZero(NativeMethods.GetForegroundWindow());
        _hook = NativeMethods.SetWinEventHook(
            EventSystemForeground,
            EventSystemForeground,
            IntPtr.Zero,
            _callback,
            0,
            0,
            WineventOutOfContext | WineventSkipOwnProcess);
    }

    public IntPtr LastUsableWindow
    {
        get
        {
            var current = GetUsableWindowOrZero(NativeMethods.GetForegroundWindow());
            return current != IntPtr.Zero ? current : _lastUsableWindow;
        }
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_hook);
        }
    }

    private void OnForegroundChanged(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint idEventThread,
        uint dwmsEventTime)
    {
        var usableWindow = GetUsableWindowOrZero(hwnd);
        if (usableWindow != IntPtr.Zero)
        {
            _lastUsableWindow = usableWindow;
        }
    }

    public static IntPtr GetUsableWindowOrZero(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hwnd))
        {
            return IntPtr.Zero;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == 0 || processId == Environment.ProcessId)
        {
            return IntPtr.Zero;
        }

        var className = NativeMethods.GetWindowClassName(hwnd);
        return IgnoredWindowClasses.Contains(className) ? IntPtr.Zero : hwnd;
    }
}
