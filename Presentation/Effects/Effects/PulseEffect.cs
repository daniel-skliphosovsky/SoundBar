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
        float energy = signal.Energy;
        float flash = Math.Clamp(energy * 0.3f + signal.Pulse, 0, 1);
        if (flash <= 0.012f)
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
        float edgeAlpha = Math.Clamp(0.22f + 0.34f * energy + 0.72f * signal.Pulse, 0, 0.98f);

        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            (14f + 6f * (nfloat)signal.Pulse) * scale,
            edgeAlpha * (collapsedStyle ? 0.34f : 0.28f),
            verticalFade);
        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            (6.5f + 3f * (nfloat)signal.Pulse) * scale,
            edgeAlpha * (collapsedStyle ? 0.52f : 0.44f),
            verticalFade);
        DrawFadingEdgeStroke(
            cg,
            wallPath,
            context.ShapeRect,
            gradientRect,
            gradient,
            (2.4f + 1.6f * (nfloat)signal.Pulse) * scale,
            edgeAlpha,
            verticalFade);
    }

    public override void Draw(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float energy = signal.Energy;
        float flash = Math.Clamp(energy * 0.3f + signal.Pulse, 0, 1);
        if (flash <= 0.012f)
            return;

        nfloat progress = context.Progress;
        nfloat scale = Lerp(MinimumEffectScale, MaximumEffectScale, progress);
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
            Math.Clamp(energy * 0.35f + signal.Pulse * 0.72f, 0, 1),
            0.26f);

        if (collapsedBloom > 0.01f)
        {
            nfloat bloomRadiusX = bodyRect.Width * (0.14f + 0.1f * (nfloat)energy + 0.13f * (nfloat)signal.Pulse);
            nfloat bloomRadiusY = stageRect.Height * (0.62f + 0.22f * (nfloat)energy + 0.35f * (nfloat)signal.Pulse);
            float bloomAlpha = MathF.Min(
                0.95f,
                Math.Clamp(0.14f + 0.28f * energy + 0.62f * signal.Pulse, 0, 0.95f) * collapsedBloom);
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

        if (signal.Pulse > 0.03f)
        {
            float spread = 1f - signal.Pulse;
            nfloat barWidth = bodyRect.Width * (0.26f + 0.7f * spread);
            nfloat barHeight = Lerp(2.6f, 5.4f, (nfloat)signal.Pulse) * Lerp(0.85f, 1f, progress);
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
                Math.Clamp((float)MathF.Pow(signal.Pulse, 1.5f) * 0.9f, 0, 1));
        }
    }
}
