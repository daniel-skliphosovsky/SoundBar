namespace SoundBar.Presentation.Effects;

internal readonly record struct SoundEffectRenderContext(
    CGRect ShapeRect,
    nfloat CornerRadius,
    double Expansion,
    CGRect PhysicalNotchRect,
    SoundEffectGradient Gradient,
    SoundEffectSignal Signal,
    float Intensity)
{
    public nfloat Progress => (nfloat)Math.Clamp(Expansion, 0, 1);

    public CGRect BodyRect => SoundEffectDrawing.GetBodyRect(ShapeRect, Expansion);

    public CGRect StageRect => SoundEffectDrawing.GetStageRect(ShapeRect, Expansion);
}
