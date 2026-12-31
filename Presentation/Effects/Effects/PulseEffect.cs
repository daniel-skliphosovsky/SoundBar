using static SoundBar.Presentation.Effects.SoundEffectDrawing;

namespace SoundBar.Presentation.Effects;

internal sealed class PulseEffect : SoundEffectBase
{
    public PulseEffect()
        : base(SoundEffectType.Pulse)
    {
    }

    public override void DrawOuter(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float drums = Math.Clamp(signal.Drums * 1.2f, 0, 1);
        if (drums <= 0.012f)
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
        float edgeAlpha = Math.Clamp(0.2f + 0.76f * drums, 0, 0.98f);

        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            (14f + 6f * drums) * scale,
            edgeAlpha * (collapsedStyle ? 0.34f : 0.28f),
            verticalFade);
        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            (6.5f + 3f * drums) * scale,
            edgeAlpha * (collapsedStyle ? 0.52f : 0.44f),
            verticalFade);
        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            (2.4f + 1.6f * drums) * scale,
            edgeAlpha,
            verticalFade);
    }

    public override void Draw(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float vocal = Math.Clamp(signal.Vocal * 1.35f, 0, 1);
        if (vocal <= 0.012f)
            return;

        nfloat progress = context.Progress;
        nfloat spread = GetSpreadScale(context.Intensity);
        nfloat scale = Lerp(MinimumEffectScale, MaximumEffectScale, progress) * spread;
        CGRect bodyRect = context.BodyRect;
        CGRect stageRect = context.StageRect;
        nfloat centerX = bodyRect.X + bodyRect.Width / 2;
        nfloat originY = context.ShapeRect.Y;
        SoundEffectGradient gradient = context.Gradient;
        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext cg = graphicsContext.CGContext;
        float collapsedBloom = (float)Math.Clamp((progress - 0.35) / 0.25, 0, 1);
        DrawBottomWash(
            context.ShapeRect,
            context.Expansion,
            gradient,
            vocal,
            0.26f);

        if (collapsedBloom > 0.01f)
        {
            nfloat bloomRadiusX = bodyRect.Width * (0.12f + 0.15f * (nfloat)vocal) * spread;
            nfloat bloomRadiusY = stageRect.Height * (0.55f + 0.35f * (nfloat)vocal) * spread;
            float bloomAlpha = MathF.Min(
                0.95f,
                (0.1f + 0.7f * vocal) * collapsedBloom);
            DrawRadialGlow(
                cg,
                new CGPoint(centerX, originY + 1),
                bloomRadiusX,
                bloomRadiusY,
                gradient.Sample(0.5f),
                bloomAlpha);
            DrawRadialGlow(
                cg,
                new CGPoint(centerX, originY + 1),
                bloomRadiusX * 0.45f,
                bloomRadiusY * 0.62f,
                gradient.Sample(0.5f),
                bloomAlpha * 0.62f);
        }

        if (vocal > 0.03f)
        {
            float barSpread = 1f - vocal;
            nfloat barWidth = bodyRect.Width * (0.26f + 0.7f * barSpread);
            nfloat barHeight = Lerp(2.6f, 5.4f, (nfloat)vocal) * Lerp(0.85f, 1f, progress) * spread;
            CGRect barRect = new(
                centerX - barWidth / 2,
                originY + 2f * scale,
                barWidth,
                barHeight);
            NSBezierPath bar = NSBezierPath.FromRoundedRect(
                barRect,
                barHeight / 2,
                barHeight / 2);
            DrawGradientStroke(
                bar,
                bodyRect,
                gradient,
                barHeight * 0.55f,
                Math.Clamp((float)MathF.Pow(vocal, 1.5f) * 0.9f, 0, 1));
        }
    }
}
