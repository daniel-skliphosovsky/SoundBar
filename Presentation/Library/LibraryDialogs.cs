using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

internal static class LibraryDialogs
{
    public static string? PromptForText(
        string title,
        string message,
        string initialValue,
        string confirmTitle)
    {
        NSAlert alert = new()
        {
            MessageText = title,
            InformativeText = message
        };
        StyleAlert(alert);
        alert.AddButton(confirmTitle);
        alert.AddButton(UiText.Cancel);

        NSTextField input = new()
        {
            Frame = new CGRect(0, 0, 280, 24),
            StringValue = initialValue,
            PlaceholderString = title,
            Font = AppFonts.SettingsItem,
            FocusRingType = NSFocusRingType.Exterior
        };
        alert.AccessoryView = input;
        alert.Window.InitialFirstResponder = input;

        nint response = alert.RunModal();
        if (response != (nint)NSAlertButtonReturn.First)
            return null;

        string value = input.StringValue.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static bool Confirm(
        string title,
        string message,
        string confirmTitle,
        string cancelTitle)
    {
        NSAlert alert = new()
        {
            MessageText = title,
            InformativeText = message
        };
        StyleAlert(alert);
        alert.AddButton(confirmTitle);
        alert.AddButton(cancelTitle);
        return alert.RunModal() == (nint)NSAlertButtonReturn.First;
    }

    private static void StyleAlert(NSAlert alert) =>
        alert.Window.Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua);
}
