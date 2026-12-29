namespace SoundBar.Presentation.Effects;

internal sealed class SoundEffectSettings
{
    private const string TypeKey = "SoundBar.EffectType";
    private const string ColorKey = "SoundBar.EffectColor";

    private static readonly SoundEffectType[] Types = Enum.GetValues<SoundEffectType>();
    private static readonly SoundEffectColor[] Colors = Enum.GetValues<SoundEffectColor>();

    public SoundEffectType Type { get; private set; } = SoundEffectType.Glow;

    public SoundEffectColor Color { get; private set; } = SoundEffectColor.White;

    public string TypeSymbol => Type switch
    {
        SoundEffectType.Off => "nosign",
        SoundEffectType.Pulse => "bolt.fill",
        SoundEffectType.Spectrum => "chart.bar.fill",
        SoundEffectType.Retro => "square.grid.3x3.fill",
        SoundEffectType.Ripple => "dot.radiowaves.left.and.right",
        SoundEffectType.Lava => "flame.fill",
        _ => "sparkles"
    };

    public SoundEffectGradient Gradient => SoundEffectPalette.Resolve(Color);

    public string TypeDescription => $"Effect: {Type}";

    public string ColorDescription => $"Gradient: {Color}";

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
