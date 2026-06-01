using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MoveToVirtualDesktop.Interop;

namespace MoveToVirtualDesktop;

public partial class App : Application
{
    private readonly VirtualDesktopService? _desktops;
    private IClassicDesktopStyleApplicationLifetime? _desktopLifetime;
    private TrayAppViewModel? _trayApp;

    public App()
    {
    }

    internal App(VirtualDesktopService desktops)
    {
        _desktops = desktops;
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (_desktops is not null &&
            ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktopLifetime = desktop;
            _desktopLifetime.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _desktopLifetime.Exit += OnDesktopLifetimeExit;

            _trayApp = new TrayAppViewModel(_desktops, _desktopLifetime);
            DataContext = _trayApp;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnDesktopLifetimeExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (_desktopLifetime is not null)
        {
            _desktopLifetime.Exit -= OnDesktopLifetimeExit;
            _desktopLifetime = null;
        }

        _trayApp?.Dispose();
        _trayApp = null;
    }
}
