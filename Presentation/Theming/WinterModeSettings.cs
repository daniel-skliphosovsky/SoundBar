namespace SoundBar.Presentation.Theming;

internal sealed class WinterModeSettings
{
    private const string KeyPrefix = "SoundBar.";
    private const string EnabledKey = KeyPrefix + nameof(IsEnabled);

    private readonly NSUserDefaults _defaults = NSUserDefaults.StandardUserDefaults;

    private WinterModeSettings() =>
        IsEnabled = _defaults.BoolForKey(EnabledKey);

    public event EventHandler? Changed;

    public bool IsEnabled { get; private set; }

    public static WinterModeSettings Load() => new();

    public void SetEnabled(bool value)
    {
        if (IsEnabled == value)
            return;

        IsEnabled = value;
        _defaults.SetBool(value, EnabledKey);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle() => SetEnabled(!IsEnabled);
}
