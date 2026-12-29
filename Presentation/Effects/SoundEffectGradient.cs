using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Effects;

internal sealed class SoundEffectGradient
{
    private readonly (float Red, float Green, float Blue)[] _stops;
    private readonly NSColor[] _colors;

    public SoundEffectGradient(params (byte Red, byte Green, byte Blue)[] stops)
    {
        _stops = stops
            .Select(stop => (stop.Red / 255f, stop.Green / 255f, stop.Blue / 255f))
            .ToArray();
        _colors = stops
            .Select(stop => AppColors.Color(stop.Red, stop.Green, stop.Blue))
            .ToArray();
        Gradient = new NSGradient(_colors);
        NSColor blend = Sample(0.5f);
        FadeToClear = new NSGradient(blend, AppColors.WithAlpha(blend, 0f));
    }

    public NSGradient Gradient { get; }

    public NSGradient FadeToClear { get; }

    public NSColor BlendColor => Sample(0.5f);

    public NSColor Sample(nfloat progress)
    {
        float clamped = Math.Clamp((float)progress, 0f, 1f);
        if (_stops.Length == 1)
            return _colors[0];

        float scaled = clamped * (_stops.Length - 1);
        int index = (int)MathF.Floor(scaled);
        if (index >= _stops.Length - 1)
            return _colors[^1];

        float local = scaled - index;
        (float r1, float g1, float b1) = _stops[index];
        (float r2, float g2, float b2) = _stops[index + 1];
        float red = r1 + (r2 - r1) * local;
        float green = g1 + (g2 - g1) * local;
        float blue = b1 + (b2 - b1) * local;

        return NSColor.FromRgba(red, green, blue, 1f)!;
    }
}
