using System.ComponentModel;
using Avalonia.Controls.ApplicationLifetimes;
using MoveToVirtualDesktop.Interop;

namespace MoveToVirtualDesktop;

internal sealed class TrayAppViewModel : IDisposable
{
    private readonly VirtualDesktopService _desktops;
    private readonly IClassicDesktopStyleApplicationLifetime _lifetime;
    private readonly ForegroundWindowTracker _foregroundWindowTracker;
    private readonly NextClickedWindowMover _nextClickedWindowMover;
    private readonly HotkeyWindow _hotkeyWindow;
    private readonly TrayIconHost _trayIcon;
    private TrayMenuWindow? _trayMenu;
    private MoveDirection? _pendingClickMoveDirection;
    private bool _disposed;

    public TrayAppViewModel(
        VirtualDesktopService desktops,
        IClassicDesktopStyleApplicationLifetime lifetime)
    {
        _desktops = desktops;
        _lifetime = lifetime;
        _foregroundWindowTracker = new ForegroundWindowTracker();
        _nextClickedWindowMover = new NextClickedWindowMover(MoveClickedWindow);
        _hotkeyWindow = new HotkeyWindow(Move);
        _trayIcon = new TrayIconHost("MoveToVirtualDesktop", ToggleTrayMenu);

        try
        {
            _trayIcon.Show();
            _hotkeyWindow.RegisterDefaults();
        }
        catch
        {
            _trayIcon.Dispose();
            _hotkeyWindow.Dispose();
            _nextClickedWindowMover.Dispose();
            _foregroundWindowTracker.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CloseTrayMenu();
        _trayIcon.Dispose();
        _hotkeyWindow.Dispose();
        _nextClickedWindowMover.Dispose();
        _foregroundWindowTracker.Dispose();
    }

    private void ToggleTrayMenu()
    {
        if (_trayMenu is { IsVisible: true })
        {
            CloseTrayMenu();
            return;
        }

        var menu = new TrayMenuWindow(BuildTrayMenuItems());
        _trayMenu = menu;
        menu.Closed += OnTrayMenuClosed;
        menu.ShowNear(_trayIcon.TryGetBounds());
    }

    private IReadOnlyList<TrayMenuItemModel> BuildTrayMenuItems()
    {
        return
        [
            TrayMenuItemModel.Command("Move Left", MoveLeft, "Ctrl+Alt+Shift+Left"),
            TrayMenuItemModel.Command("Move Right", MoveRight, "Ctrl+Alt+Shift+Right"),
            TrayMenuItemModel.Separator(),
            TrayMenuItemModel.Command("Exit", Exit)
        ];
    }

    private void OnTrayMenuClosed(object? sender, EventArgs e)
    {
        if (sender is TrayMenuWindow menu)
        {
            menu.Closed -= OnTrayMenuClosed;
        }

        if (ReferenceEquals(_trayMenu, sender))
        {
            _trayMenu = null;
        }
    }

    private void CloseTrayMenu()
    {
        if (_trayMenu is null)
        {
            return;
        }

        var menu = _trayMenu;
        _trayMenu = null;
        menu.Closed -= OnTrayMenuClosed;
        menu.Close();
    }

    private void MoveLeft()
    {
        ArmNextClickedWindowMove(MoveDirection.Left);
    }

    private void MoveRight()
    {
        ArmNextClickedWindowMove(MoveDirection.Right);
    }

    private void Exit()
    {
        _lifetime.Shutdown();
    }

    private void Move(MoveDirection direction)
    {
        var hwnd = _foregroundWindowTracker.LastUsableWindow;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var result = _desktops.MoveWindow(hwnd, direction, followWindow: true, wrap: true);

        if (!result.Success)
        {
            NativeMethods.ShowMessage(result.Message, "MoveToVirtualDesktop", MessageBoxKind.Warning);
        }
    }

    private void ArmNextClickedWindowMove(MoveDirection direction)
    {
        _pendingClickMoveDirection = direction;

        try
        {
            _nextClickedWindowMover.Arm();
        }
        catch (Win32Exception ex)
        {
            _pendingClickMoveDirection = null;
            NativeMethods.ShowMessage(ex.Message, "MoveToVirtualDesktop", MessageBoxKind.Warning);
        }
    }

    private void MoveClickedWindow(IntPtr hwnd)
    {
        var direction = _pendingClickMoveDirection;
        _pendingClickMoveDirection = null;

        if (direction is null)
        {
            return;
        }

        var result = _desktops.MoveWindow(hwnd, direction.Value, followWindow: true, wrap: true);
        if (!result.Success)
        {
            NativeMethods.ShowMessage(result.Message, "MoveToVirtualDesktop", MessageBoxKind.Warning);
        }
    }
}
