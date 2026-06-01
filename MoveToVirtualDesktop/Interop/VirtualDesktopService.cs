using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MoveToVirtualDesktop.Interop;

internal enum MoveDirection
{
    Left,
    Right
}

internal sealed record MoveResult(bool Success, string Message)
{
    public static MoveResult Ok { get; } = new(true, string.Empty);
}

internal sealed class VirtualDesktopService : IDisposable
{
    private const int EAccessDenied = unchecked((int)0x80070005);
    private const int LeftDirection = 3;
    private const int RightDirection = 4;
    private static readonly Guid AppOnAllDesktops = new("BB64D5B7-4DE3-4AB2-A87C-DB7601AEA7DC");
    private static readonly Guid WindowOnAllDesktops = new("C2DDEA68-66F2-4CF9-8264-1BFD00FBBBAC");

    private readonly IVirtualDesktopManagerInternal _manager;
    private readonly IVirtualDesktopManager _publicManager;
    private readonly IApplicationViewCollection _views;
    private readonly IVirtualDesktopPinnedApps _pinnedApps;

    public VirtualDesktopService()
    {
        var shellType = Type.GetTypeFromCLSID(ComGuids.CLSID_ImmersiveShell, throwOnError: true)!;
        var shell = (IServiceProvider)Activator.CreateInstance(shellType)!;

        _manager = QueryService<IVirtualDesktopManagerInternal>(shell, ComGuids.CLSID_VirtualDesktopManagerInternal);
        _views = QueryService<IApplicationViewCollection>(shell, typeof(IApplicationViewCollection).GUID);
        _pinnedApps = QueryService<IVirtualDesktopPinnedApps>(shell, ComGuids.CLSID_VirtualDesktopPinnedApps);

        var managerType = Type.GetTypeFromCLSID(ComGuids.CLSID_VirtualDesktopManager, throwOnError: true)!;
        _publicManager = (IVirtualDesktopManager)Activator.CreateInstance(managerType)!;

        if (Marshal.IsComObject(shell))
        {
            Marshal.ReleaseComObject(shell);
        }
    }

    public MoveResult MoveWindow(IntPtr hwnd, MoveDirection direction, bool followWindow, bool wrap)
    {
        if (hwnd == IntPtr.Zero)
        {
            return new MoveResult(false, "No foreground window was found.");
        }

        var processId = GetWindowProcessId(hwnd);
        if (processId == Environment.ProcessId)
        {
            return new MoveResult(false, "The foreground window belongs to MoveToVirtualDesktop.");
        }

        var target = GetTargetDesktop(direction, wrap);
        if (target is null)
        {
            return new MoveResult(false, direction == MoveDirection.Left
                ? "Already on the first virtual desktop."
                : "Already on the last virtual desktop.");
        }

        try
        {
            if (IsWindowOnAllDesktops(hwnd))
            {
                return new MoveResult(false, "The foreground window is pinned to all desktops.");
            }

            var view = GetApplicationView(hwnd, processId);
            if (!_manager.CanViewMoveDesktops(view))
            {
                return new MoveResult(false, "Windows does not allow moving this window between virtual desktops.");
            }

            _manager.MoveViewToDesktop(view, target);

            if (followWindow)
            {
                SwitchTo(target);
            }

            return MoveResult.Ok;
        }
        catch (UnauthorizedAccessException ex) when (ex.HResult == EAccessDenied)
        {
            return new MoveResult(false, AccessDeniedMessage);
        }
        catch (COMException ex) when (ex.HResult == EAccessDenied)
        {
            return new MoveResult(false, AccessDeniedMessage);
        }
        catch (COMException ex)
        {
            return new MoveResult(false, $"Windows virtual desktop API call failed: 0x{ex.HResult:X8}.");
        }
        catch (Win32Exception ex)
        {
            return new MoveResult(false, ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return new MoveResult(false, ex.Message);
        }
    }

    private static string AccessDeniedMessage =>
        "Windows denied moving this window. This usually happens when the app and target window are running at different elevations, or Windows does not allow moving that window.";

    public void Dispose()
    {
        Release(_pinnedApps);
        Release(_views);
        Release(_publicManager);
        Release(_manager);
    }

    private IVirtualDesktop? GetTargetDesktop(MoveDirection direction, bool wrap)
    {
        var current = _manager.GetCurrentDesktop();
        var hr = _manager.GetAdjacentDesktop(current, direction == MoveDirection.Left ? LeftDirection : RightDirection, out var target);

        if (hr == 0)
        {
            return target;
        }

        if (!wrap)
        {
            return null;
        }

        return direction == MoveDirection.Left ? GetDesktopAt(_manager.GetCount() - 1) : GetDesktopAt(0);
    }

    private IVirtualDesktop GetDesktopAt(int index)
    {
        if (index < 0 || index >= _manager.GetCount())
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        _manager.GetDesktops(out var desktops);
        try
        {
            var iid = typeof(IVirtualDesktop).GUID;
            desktops.GetAt(index, ref iid, out var desktop);
            return (IVirtualDesktop)desktop;
        }
        finally
        {
            Release(desktops);
        }
    }

    private bool IsWindowOnAllDesktops(IntPtr hwnd)
    {
        try
        {
            var desktopId = _publicManager.GetWindowDesktopId(hwnd);
            if (desktopId == AppOnAllDesktops || desktopId == WindowOnAllDesktops)
            {
                return true;
            }

            var view = GetApplicationView(hwnd, GetWindowProcessId(hwnd));
            return _pinnedApps.IsViewPinned(view);
        }
        catch
        {
            return false;
        }
    }

    private IApplicationView GetApplicationView(IntPtr hwnd, int processId)
    {
        var hr = _views.GetViewForHwnd(hwnd, out var view);
        if (hr == 0 && view is not null)
        {
            return view;
        }

        var mainWindow = GetMainWindow(processId);
        if (mainWindow != IntPtr.Zero && mainWindow != hwnd)
        {
            hr = _views.GetViewForHwnd(mainWindow, out view);
            if (hr == 0 && view is not null)
            {
                return view;
            }
        }

        throw new InvalidOperationException("Could not resolve the active window to a virtual desktop view.");
    }

    private static IntPtr GetMainWindow(int processId)
    {
        try
        {
            return System.Diagnostics.Process.GetProcessById(processId).MainWindowHandle;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    private void SwitchTo(IVirtualDesktop desktop)
    {
        try
        {
            _manager.WaitForAnimationToComplete();
            _manager.SwitchDesktopWithAnimation(desktop);
            _manager.WaitForAnimationToComplete();
        }
        catch (COMException)
        {
            _manager.SwitchDesktop(desktop);
        }
    }

    private static int GetWindowProcessId(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not resolve the foreground window process.");
        }

        return processId;
    }

    private static T QueryService<T>(IServiceProvider provider, Guid service)
    {
        var iid = typeof(T).GUID;
        var serviceId = service;
        return (T)provider.QueryService(ref serviceId, ref iid);
    }

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }
}
