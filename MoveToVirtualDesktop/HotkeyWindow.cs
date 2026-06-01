using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using MoveToVirtualDesktop.Interop;

namespace MoveToVirtualDesktop;

internal sealed class HotkeyWindow : IDisposable
{
    private const uint WmHotkey = 0x0312;
    private const int IdMoveLeft = 1;
    private const int IdMoveRight = 2;
    private const uint VirtualKeyLeft = 0x25;
    private const uint VirtualKeyRight = 0x27;

    private readonly Action<MoveDirection> _onHotkeyPressed;
    private readonly List<int> _registeredHotkeys = [];
    private readonly string _windowClassName = $"MoveToVirtualDesktopHotkeyWindow-{Guid.NewGuid():N}";
    private readonly NativeMethods.WndProc _wndProc;
    private readonly IntPtr _instance;
    private readonly IntPtr _handle;
    private bool _disposed;

    public HotkeyWindow(Action<MoveDirection> onHotkeyPressed)
    {
        _onHotkeyPressed = onHotkeyPressed;
        _wndProc = WndProc;
        _instance = NativeMethods.GetModuleHandle(null);

        if (_instance == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not resolve the app module handle.");
        }

        var registeredWindowClass = false;
        try
        {
            RegisterWindowClass();
            registeredWindowClass = true;

            _handle = NativeMethods.CreateWindowEx(
                0,
                _windowClassName,
                string.Empty,
                0,
                0,
                0,
                0,
                0,
                NativeMethods.HwndMessage,
                IntPtr.Zero,
                _instance,
                IntPtr.Zero);

            if (_handle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the hotkey message window.");
            }
        }
        catch
        {
            if (registeredWindowClass)
            {
                NativeMethods.UnregisterClass(_windowClassName, _instance);
            }

            throw;
        }
    }

    public void RegisterDefaults()
    {
        RegisterRequired(IdMoveLeft, HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, VirtualKeyLeft, "Ctrl+Alt+Shift+Left");
        RegisterRequired(IdMoveRight, HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, VirtualKeyRight, "Ctrl+Alt+Shift+Right");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (var id in _registeredHotkeys)
        {
            NativeMethods.UnregisterHotKey(_handle, id);
        }

        _registeredHotkeys.Clear();

        if (_handle != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_handle);
        }

        NativeMethods.UnregisterClass(_windowClassName, _instance);
    }

    private void RegisterWindowClass()
    {
        var windowClass = new NativeMethods.WindowClassEx
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WindowClassEx>(),
            lpfnWndProc = _wndProc,
            hInstance = _instance,
            lpszClassName = _windowClassName
        };

        var atom = NativeMethods.RegisterClassEx(ref windowClass);
        if (atom == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not register the hotkey message window class.");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == WmHotkey)
        {
            var id = wParam.ToInt32();
            if (id == IdMoveLeft)
            {
                Dispatcher.UIThread.Post(() => _onHotkeyPressed(MoveDirection.Left));
                return IntPtr.Zero;
            }

            if (id == IdMoveRight)
            {
                Dispatcher.UIThread.Post(() => _onHotkeyPressed(MoveDirection.Right));
                return IntPtr.Zero;
            }
        }

        return NativeMethods.DefWindowProc(hwnd, message, wParam, lParam);
    }

    private void RegisterRequired(int id, HotkeyModifiers modifiers, uint key, string displayName)
    {
        if (Register(id, modifiers, key))
        {
            return;
        }

        var error = Marshal.GetLastWin32Error();
        throw new InvalidOperationException(
            $"Could not register {displayName}. Another app may already own that shortcut. Win32 error: {error}.");
    }

    private bool Register(int id, HotkeyModifiers modifiers, uint key)
    {
        if (!NativeMethods.RegisterHotKey(_handle, id, modifiers, key))
        {
            return false;
        }

        _registeredHotkeys.Add(id);
        return true;
    }
}
