using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Threading;

namespace MoveToVirtualDesktop;

internal sealed class TrayIconHost : IDisposable
{
    private const uint CallbackMessage = NativeMethods.WmApp + 1;
    private const uint IconId = 1;
    private const uint ImageIcon = 1;
    private const uint LoadFromFile = 0x00000010;
    private const uint LoadDefaultSize = 0x00000040;

    private readonly Action _onClicked;
    private readonly string _toolTipText;
    private readonly string _windowClassName = $"MoveToVirtualDesktopTrayIcon-{Guid.NewGuid():N}";
    private readonly NativeMethods.WndProc _wndProc;
    private readonly IntPtr _instance;
    private readonly IntPtr _windowHandle;
    private readonly IntPtr _iconHandle;
    private bool _isVisible;
    private bool _disposed;

    public TrayIconHost(string toolTipText, Action onClicked)
    {
        _toolTipText = toolTipText;
        _onClicked = onClicked;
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
            _windowHandle = CreateMessageWindow();
            _iconHandle = LoadTrayIcon();
        }
        catch
        {
            if (_iconHandle != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_iconHandle);
            }

            if (_windowHandle != IntPtr.Zero)
            {
                NativeMethods.DestroyWindow(_windowHandle);
            }

            if (registeredWindowClass)
            {
                NativeMethods.UnregisterClass(_windowClassName, _instance);
            }

            throw;
        }
    }

    public void Show()
    {
        if (_isVisible)
        {
            return;
        }

        var data = CreateNotifyIconData();
        if (!NativeMethods.Shell_NotifyIcon(NativeMethods.NimAdd, ref data))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not add the notification area icon.");
        }

        _isVisible = true;
    }

    public PixelRect? TryGetBounds()
    {
        var identifier = new NativeMethods.NotifyIconIdentifier
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NotifyIconIdentifier>(),
            hWnd = _windowHandle,
            uID = IconId
        };

        var result = NativeMethods.Shell_NotifyIconGetRect(ref identifier, out var rect);
        return result == 0
            ? new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_isVisible)
        {
            var data = CreateNotifyIconData();
            NativeMethods.Shell_NotifyIcon(NativeMethods.NimDelete, ref data);
            _isVisible = false;
        }

        if (_iconHandle != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_iconHandle);
        }

        if (_windowHandle != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_windowHandle);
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
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not register the tray icon message window class.");
        }
    }

    private IntPtr CreateMessageWindow()
    {
        var handle = NativeMethods.CreateWindowEx(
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

        if (handle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the tray icon message window.");
        }

        return handle;
    }

    private IntPtr LoadTrayIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "MoveToVirtualDesktop.ico");
        var handle = NativeMethods.LoadImage(IntPtr.Zero, iconPath, ImageIcon, 0, 0, LoadFromFile | LoadDefaultSize);
        if (handle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not load tray icon: {iconPath}");
        }

        return handle;
    }

    private NativeMethods.NotifyIconData CreateNotifyIconData()
    {
        return new NativeMethods.NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NotifyIconData>(),
            hWnd = _windowHandle,
            uID = IconId,
            uFlags = NativeMethods.NifMessage | NativeMethods.NifIcon | NativeMethods.NifTip | NativeMethods.NifShowTip,
            uCallbackMessage = CallbackMessage,
            hIcon = _iconHandle,
            szTip = _toolTipText,
            szInfo = string.Empty,
            szInfoTitle = string.Empty
        };
    }

    private IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == CallbackMessage)
        {
            var mouseMessage = unchecked((uint)lParam.ToInt64());
            if (mouseMessage is NativeMethods.WmLButtonUp or NativeMethods.WmRButtonUp)
            {
                Dispatcher.UIThread.Post(_onClicked);
                return IntPtr.Zero;
            }
        }

        return NativeMethods.DefWindowProc(hwnd, message, wParam, lParam);
    }
}
