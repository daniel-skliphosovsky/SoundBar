using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.Effects;

internal sealed class SoundEffectSettings
{
    private const string KeyPrefix = "SoundBar.";
    private const string TypeKey = KeyPrefix + "EffectType";
    private const string ColorKey = KeyPrefix + "EffectColor";
    private const string EffectDescriptionPrefix = "Effect: ";
    private const string GradientDescriptionPrefix = "Gradient: ";

    private static readonly SoundEffectType[] Types = Enum.GetValues<SoundEffectType>();
    private static readonly SoundEffectColor[] Colors = Enum.GetValues<SoundEffectColor>();

    public SoundEffectType Type { get; private set; } = SoundEffectType.Glow;

    public SoundEffectColor Color { get; private set; } = SoundEffectColor.White;

    public string TypeSymbol => Type switch
    {
        SoundEffectType.Off => AppSymbols.EffectOff,
        SoundEffectType.Pulse => AppSymbols.EffectPulse,
        SoundEffectType.Spectrum => AppSymbols.EffectSpectrum,
        SoundEffectType.Retro => AppSymbols.EffectRetro,
        SoundEffectType.Ripple => AppSymbols.EffectRipple,
        SoundEffectType.Lava => AppSymbols.EffectLava,
        _ => AppSymbols.EffectGlow
    };

    public SoundEffectGradient Gradient => SoundEffectPalette.Resolve(Color);

    public string TypeDescription => $"{EffectDescriptionPrefix}{Type}";

    public string ColorDescription => $"{GradientDescriptionPrefix}{Color}";

    public static SoundEffectSettings Load()
    {
        NSUserDefaults defaults = NSUserDefaults.StandardUserDefaults;
        SoundEffectSettings settings = new();

        string? typeValue = defaults.StringForKey(TypeKey);
        if (Enum.TryParse(typeValue, out SoundEffectType parsedType) && Types.Contains(parsedType))
            settings.Type = parsedType;

        string? colorValue = defaults.StringForKey(ColorKey);
        if (Enum.TryParse(colorValue, out SoundEffectColor parsedColor) && Colors.Contains(parsedColor))
            settings.Color = parsedColor;

        return settings;
    }

    public void CycleType()
    {
        Type = Next(Types, Type);
        Save();
    }

    public void CycleColor()
    {
        Color = Next(Colors, Color);
        Save();
    }

    private void Save()
    {
        NSUserDefaults defaults = NSUserDefaults.StandardUserDefaults;
        defaults.SetString(Type.ToString(), TypeKey);
        defaults.SetString(Color.ToString(), ColorKey);
    }

    private static T Next<T>(T[] values, T current)
        where T : struct, Enum
    {
        int index = Array.IndexOf(values, current);
        return values[(index + 1) % values.Length];
    }
}
