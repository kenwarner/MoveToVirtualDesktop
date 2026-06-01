using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace MoveToVirtualDesktop;

internal sealed class NextClickedWindowMover : IDisposable
{
    private readonly Action<IntPtr> _onWindowClicked;
    private readonly NativeMethods.LowLevelMouseProc _callback;
    private IntPtr _hook;
    private bool _disposed;

    public NextClickedWindowMover(Action<IntPtr> onWindowClicked)
    {
        _onWindowClicked = onWindowClicked;
        _callback = HookProc;
    }

    public void Arm()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Disarm();

        var module = NativeMethods.GetModuleHandle(null);
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, _callback, module, 0);
        if (_hook == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not listen for the next clicked window.");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Disarm();
    }

    private void Disarm()
    {
        if (_hook == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && unchecked((uint)wParam.ToInt64()) == NativeMethods.WmLButtonUp)
        {
            var hook = _hook;
            var window = GetClickedUsableWindow(lParam);
            if (window != IntPtr.Zero)
            {
                Disarm();
                Dispatcher.UIThread.Post(() => _onWindowClicked(window));
                return NativeMethods.CallNextHookEx(hook, nCode, wParam, lParam);
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static IntPtr GetClickedUsableWindow(IntPtr lParam)
    {
        var info = Marshal.PtrToStructure<NativeMethods.LowLevelMouseHookStruct>(lParam);
        var window = NativeMethods.WindowFromPoint(info.pt);
        if (window == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var root = NativeMethods.GetAncestor(window, NativeMethods.GaRoot);
        return ForegroundWindowTracker.GetUsableWindowOrZero(root != IntPtr.Zero ? root : window);
    }
}
