namespace MoveToVirtualDesktop;

internal sealed record TrayMenuItemModel(
    string Label,
    string ShortcutText,
    Action? Execute,
    bool IsSeparator,
    bool IsEnabled)
{
    public static TrayMenuItemModel Command(string label, Action execute, string shortcutText = "", bool isEnabled = true)
    {
        return new TrayMenuItemModel(label, shortcutText, execute, false, isEnabled);
    }

    public static TrayMenuItemModel Separator()
    {
        return new TrayMenuItemModel(string.Empty, string.Empty, null, true, false);
    }
}
