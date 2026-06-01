using Avalonia;
using Avalonia.Controls;
using MoveToVirtualDesktop.Interop;

namespace MoveToVirtualDesktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            using var desktops = new VirtualDesktopService();

            return BuildAvaloniaApp(desktops)
                .StartWithClassicDesktopLifetime(
                    args,
                    lifetime => lifetime.ShutdownMode = ShutdownMode.OnExplicitShutdown);
        }
        catch (Exception ex)
        {
            NativeMethods.ShowMessage(ex.Message, "MoveToVirtualDesktop", MessageBoxKind.Error);
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp(VirtualDesktopService desktops)
    {
        return AppBuilder.Configure(() => new App(desktops))
            .UsePlatformDetect()
            .WithInterFont();
    }
}

[Flags]
internal enum HotkeyModifiers : uint
{
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008
}
