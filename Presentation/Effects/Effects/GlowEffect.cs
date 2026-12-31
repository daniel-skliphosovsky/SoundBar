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
        float drums = Math.Clamp(signal.Drums * 1.2f, 0, 1);
        float vocal = Math.Clamp(signal.Vocal * 1.35f, 0, 1);
        if (drums <= 0.012f && vocal <= 0.012f)
            return;

        nfloat progress = context.Progress;
        nfloat spread = GetSpreadScale(context.Intensity);
        nfloat scale = Lerp(MinimumEffectScale, MaximumEffectScale, progress) * spread;
        bool collapsedStyle = progress < 0.35f;
        SoundEffectGradient gradient = context.Gradient;
        CGPath wallPath = CreateWallPath(context.ShapeRect, context.Expansion, context.CornerRadius);

        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext cg = graphicsContext.CGContext;
        CGGradient verticalFade = collapsedStyle ? WingFade : VerticalFade;
        CGRect gradientRect = ExpandGradientRect(context.ShapeRect);
        nfloat flicker = 1f + 0.1f * (nfloat)(MathF.Sin(signal.Phase * 2.6f) * drums);

        if (vocal > 0.012f)
        {
            DrawFadingEdgeStroke(
                cg,
                wallPath,
                context.ShapeRect,
                gradientRect,
                gradient,
                18f * scale * (0.84f + 0.36f * vocal),
                vocal * (collapsedStyle ? 0.46f : 0.34f),
                verticalFade);
            DrawFadingEdgeStroke(
                cg,
                wallPath,
                context.ShapeRect,
                gradientRect,
                gradient,
                9f * scale * (0.86f + 0.3f * vocal),
                vocal * (collapsedStyle ? 0.58f : 0.46f),
                verticalFade);
        }

        if (drums > 0.012f)
        {
            DrawFadingEdgeStroke(
                cg,
                wallPath,
                context.ShapeRect,
                gradientRect,
                gradient,
                3.4f * scale * flicker,
                drums * (collapsedStyle ? 0.98f : 0.9f),
                verticalFade);
        }
    }
}
