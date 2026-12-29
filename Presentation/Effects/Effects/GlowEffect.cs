using static SoundBar.Presentation.Effects.SoundEffectDrawing;

namespace SoundBar.Presentation.Effects;

internal sealed class GlowEffect : SoundEffectBase
{
    public GlowEffect()
        : base(SoundEffectType.Glow)
    {
    }

    public override void DrawOuter(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float energy = signal.Energy;
        float strength = Math.Clamp(energy * 0.92f + signal.Pulse * 0.42f, 0, 1);
        if (strength <= 0.012f)
            return;

        nfloat progress = context.Progress;
        nfloat scale = Lerp(MinimumEffectScale, MaximumEffectScale, progress);
        bool collapsedStyle = progress < 0.35f;
        SoundEffectGradient gradient = context.Gradient;
        CGPath wallPath = CreateWallPath(context.ShapeRect, context.Expansion, context.CornerRadius);

        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext cg = graphicsContext.CGContext;
        CGGradient verticalFade = collapsedStyle ? WingFade : VerticalFade;
        CGRect gradientRect = ExpandGradientRect(context.ShapeRect);
        nfloat bloom = (nfloat)strength;
        nfloat flicker = 0.92f + 0.12f * (nfloat)MathF.Sin(signal.Phase * 2.6f);

        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            18f * scale * (0.94f + 0.14f * bloom),
            strength * (collapsedStyle ? 0.34f : 0.28f),
            verticalFade);
        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            9f * scale * (0.94f + 0.12f * bloom),
            strength * (collapsedStyle ? 0.52f : 0.43f),
            verticalFade);
        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            3.4f * scale * flicker,
            strength * (collapsedStyle ? 0.98f : 0.9f),
            verticalFade);
    }
}
