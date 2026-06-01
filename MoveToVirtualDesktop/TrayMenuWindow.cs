using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace MoveToVirtualDesktop;

internal sealed class TrayMenuWindow : Window
{
    private const double MenuWidth = 258;
    private const double MenuItemHeight = 24;
    private const double CursorHorizontalOffset = 36;
    private const double IconLeftAdjustment = -8;
    private const double IconTopAdjustment = 4;
    private const double IconTopGap = 8;
    private const double ChromePadding = 8;
    private const double ScreenMargin = 8;
    private const double InnerPadding = 5;
    private const double ItemHorizontalPadding = 10;
    private const double ShortcutColumnWidth = 148;
    private const double ItemCornerRadius = 4;
    private const double BorderCornerRadius = 7;
    private const double MenuFontSize = 12.5;

    private PixelRect? _iconBounds;
    private bool _closeOnDeactivate;

    public TrayMenuWindow(IReadOnlyList<TrayMenuItemModel> items)
    {
        Width = MenuWidth + (ChromePadding * 2);
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowDecorations = WindowDecorations.None;
        Topmost = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Position = new PixelPoint(-32000, -32000);
        Content = BuildContent(items);
        Deactivated += OnWindowDeactivated;
    }

    public void ShowNear(PixelRect? iconBounds)
    {
        _iconBounds = iconBounds;
        Show();
        Activate();

        Dispatcher.UIThread.Post(() =>
        {
            UpdateLayout();
            Position = CalculatePosition();
            _closeOnDeactivate = true;
        }, DispatcherPriority.Loaded);
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_closeOnDeactivate)
        {
            Close();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }

        base.OnKeyDown(e);
    }

    private Control BuildContent(IReadOnlyList<TrayMenuItemModel> items)
    {
        var palette = TrayMenuPalette.FromTheme(Application.Current?.ActualThemeVariant ?? ActualThemeVariant);
        var stack = new StackPanel
        {
            Spacing = 0,
            Margin = new Thickness(InnerPadding),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        foreach (var item in items)
        {
            stack.Children.Add(item.IsSeparator
                ? CreateSeparator(palette)
                : CreateMenuButton(item, palette));
        }

        return new Border
        {
            Padding = new Thickness(ChromePadding),
            Background = Brushes.Transparent,
            Child = new Border
            {
                Width = MenuWidth,
                Background = palette.Background,
                BorderBrush = palette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(BorderCornerRadius),
                BoxShadow = new BoxShadows(new BoxShadow
                {
                    Color = Color.FromArgb((byte)(palette.ShadowOpacity * 255), 0, 0, 0),
                    Blur = 18,
                    Spread = 0,
                    OffsetX = 0,
                    OffsetY = 6
                }),
                Child = stack
            }
        };
    }

    private static Control CreateSeparator(TrayMenuPalette palette)
    {
        return new Border
        {
            Height = 1,
            Margin = new Thickness(8, 3, 8, 3),
            Background = palette.Separator
        };
    }

    private Button CreateMenuButton(TrayMenuItemModel item, TrayMenuPalette palette)
    {
        var button = new Button
        {
            Height = MenuItemHeight,
            MinHeight = MenuItemHeight,
            Padding = new Thickness(ItemHorizontalPadding, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(ItemCornerRadius),
            IsEnabled = item.IsEnabled,
            Content = CreateMenuItemContent(item, palette)
        };

        button.Classes.Add("tray-menu-item");
        button.Click += (_, _) =>
        {
            item.Execute?.Invoke();
            Close();
        };

        button.Styles.Add(new Style(x => x.OfType<Button>().Class("tray-menu-item").Template().OfType<Border>().Name("PART_Border"))
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, Brushes.Transparent)
            }
        });

        button.Styles.Add(new Style(x => x.OfType<Button>().Class("tray-menu-item").Class(":pointerover").Template().OfType<Border>().Name("PART_Border"))
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, palette.Hover)
            }
        });

        button.Styles.Add(new Style(x => x.OfType<Button>().Class("tray-menu-item").Class(":pressed").Template().OfType<Border>().Name("PART_Border"))
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, palette.Pressed)
            }
        });

        return button;
    }

    private static Grid CreateMenuItemContent(TrayMenuItemModel item, TrayMenuPalette palette)
    {
        var grid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ColumnDefinitions =
            {
                new ColumnDefinition(1, GridUnitType.Star),
                new ColumnDefinition(ShortcutColumnWidth, GridUnitType.Pixel)
            }
        };

        var text = new TextBlock
        {
            Text = item.Label,
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize = MenuFontSize,
            Foreground = palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetColumn(text, 0);
        grid.Children.Add(text);

        if (!string.IsNullOrWhiteSpace(item.ShortcutText))
        {
            var shortcutText = new TextBlock
            {
                Text = item.ShortcutText,
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = MenuFontSize,
                Foreground = palette.SecondaryText,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };

            Grid.SetColumn(shortcutText, 1);
            grid.Children.Add(shortcutText);
        }

        return grid;
    }

    private PixelPoint CalculatePosition()
    {
        NativeMethods.GetCursorPos(out var cursor);
        var cursorPoint = new PixelPoint(cursor.X, cursor.Y);
        var anchor = _iconBounds?.Center ?? cursorPoint;
        var screen = Screens.ScreenFromPoint(anchor) ?? Screens.Primary;
        var scaling = screen?.Scaling ?? 1;
        var menuWidth = ToPixels(Bounds.Width, scaling);
        var menuHeight = ToPixels(Bounds.Height, scaling);

        var (x, y) = _iconBounds is { } icon
            ? (
                icon.X + ToPixels(IconLeftAdjustment, scaling),
                icon.Y - menuHeight - ToPixels(IconTopGap, scaling) + ToPixels(IconTopAdjustment, scaling))
            : (
                cursor.X - menuWidth + ToPixels(CursorHorizontalOffset, scaling),
                cursor.Y - menuHeight - ToPixels(ScreenMargin, scaling));

        if (screen is null)
        {
            return new PixelPoint(x, y);
        }

        var margin = ToPixels(ScreenMargin, scaling);
        var area = screen.WorkingArea;
        x = Clamp(x, area.X + margin, area.Right - menuWidth - margin);
        y = Clamp(y, area.Y + margin, area.Bottom - menuHeight - margin);
        return new PixelPoint(x, y);
    }

    private static int ToPixels(double value, double scaling)
    {
        return (int)Math.Ceiling(value * scaling);
    }

    private static int Clamp(int value, int min, int max)
    {
        return Math.Min(Math.Max(value, min), max);
    }

    private sealed record TrayMenuPalette(
        IBrush Background,
        IBrush Border,
        IBrush Text,
        IBrush SecondaryText,
        IBrush Hover,
        IBrush Pressed,
        IBrush Separator,
        double ShadowOpacity)
    {
        public static TrayMenuPalette FromTheme(ThemeVariant theme)
        {
            return theme == ThemeVariant.Dark
                ? new TrayMenuPalette(
                    Brush(32, 33, 36),
                    Brush(64, 67, 72),
                    Brush(232, 234, 237),
                    Brush(174, 178, 184),
                    Brush(64, 64, 64),
                    Brush(78, 78, 78),
                    Brush(64, 67, 72),
                    0.36)
                : new TrayMenuPalette(
                    Brush(250, 250, 250),
                    Brush(213, 217, 222),
                    Brush(31, 35, 40),
                    Brush(87, 96, 106),
                    Brush(231, 231, 231),
                    Brush(218, 218, 218),
                    Brush(225, 229, 234),
                    0.18);
        }

        private static SolidColorBrush Brush(byte red, byte green, byte blue)
        {
            return new SolidColorBrush(Color.FromRgb(red, green, blue));
        }
    }
}
