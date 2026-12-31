using static SoundBar.Presentation.Effects.SoundEffectDrawing;

namespace SoundBar.Presentation.Effects;

internal sealed class RippleEffect : SoundEffectBase
{
    private const float LifetimeSeconds = 0.78f;
    private const float MelodyOnsetThreshold = 0.08f;
    private const int MaximumRipples = 8;

    private readonly List<RipplePulse> _ripples = new();

    public RippleEffect()
        : base(SoundEffectType.Ripple)
    {
    }

    public override bool IsAnimating => _ripples.Count > 0;

    public override void Reset() => _ripples.Clear();

    public override void Update(SoundEffectUpdateContext context)
    {
        float melodyVocal = Math.Clamp(context.Signal.MelodyVocal * 1.2f, 0, 1);
        if (context.HasOnset && context.OnsetStrength > 0 && melodyVocal > MelodyOnsetThreshold)
        {
            if (_ripples.Count >= MaximumRipples)
                _ripples.RemoveAt(0);

            float strength = Math.Clamp(
                0.3f + 0.55f * melodyVocal + 0.15f * context.OnsetStrength,
                0.25f,
                1f);
            _ripples.Add(new RipplePulse(0, strength));
        }

        for (int index = _ripples.Count - 1; index >= 0; index--)
        {
            RipplePulse ripple = _ripples[index];
            float age = ripple.Age + context.DeltaSeconds;
            if (age >= LifetimeSeconds)
            {
                _ripples.RemoveAt(index);
                continue;
            }

            _ripples[index] = ripple with { Age = age };
        }
    }

    public override void Draw(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float melodyVocal = Math.Clamp(signal.MelodyVocal * 1.2f, 0, 1);
        if (melodyVocal <= 0.004f && _ripples.Count == 0)
            return;

        nfloat progress = context.Progress;
        nfloat spread = GetSpreadScale(context.Intensity);
        nfloat scale = Lerp(MinimumEffectScale, MaximumEffectScale, progress) * spread;
        CGRect bodyRect = context.BodyRect;
        CGRect stageRect = context.StageRect;
        nfloat centerX = bodyRect.X + bodyRect.Width / 2;
        nfloat originY = context.ShapeRect.Y + 1;
        nfloat stageHeight = stageRect.Height;
        SoundEffectGradient gradient = context.Gradient;
        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext cg = graphicsContext.CGContext;
        nfloat bloomRadiusX = bodyRect.Width
            * (0.16f + 0.17f * (nfloat)melodyVocal)
            * (0.82f + 0.18f * progress)
            * spread;
        nfloat bloomRadiusY = stageHeight
            * (0.5f + 0.4f * (nfloat)melodyVocal)
            * (0.84f + 0.16f * progress)
            * spread;
        float bloomAlpha = Math.Clamp(
            0.12f * melodyVocal + 0.6f * melodyVocal * melodyVocal,
            0,
            0.9f);
        nfloat bloomOriginY = context.ShapeRect.Y + stageHeight * 0.12f;
        DrawRadialGlow(
            cg,
            new CGPoint(centerX, bloomOriginY),
            bloomRadiusX,
            bloomRadiusY,
            gradient.Sample(0.5f),
            bloomAlpha);
        DrawRadialGlow(
            cg,
            new CGPoint(centerX, originY),
            bloomRadiusX * 0.45f,
            bloomRadiusY * 0.55f,
            gradient.Sample(0.5f),
            bloomAlpha * 0.62f);

        DrawBottomWash(
            context.ShapeRect,
            context.Expansion,
            gradient,
            melodyVocal,
            0.16f);

        if (_ripples.Count == 0)
            return;

        float baseAlpha = (0.55f + 0.4f * melodyVocal) * 0.95f;
        nfloat maxRadiusX = (bodyRect.Width / 2 + 8) * spread;
        nfloat maxRadiusY = Lerp(stageHeight * 0.82f, 46f, progress) * spread;

        foreach (RipplePulse ripple in _ripples)
        {
            float rippleProgress = Math.Clamp(ripple.Age / LifetimeSeconds, 0, 1);
            float eased = 1 - MathF.Pow(1 - rippleProgress, 3);
            nfloat radiusX = 5 + eased * (maxRadiusX - 5);
            nfloat radiusY = radiusX * (maxRadiusY / maxRadiusX);
            nfloat width = Lerp(4.6f, 1.4f, rippleProgress)
                * scale
                * (0.75f + ripple.Strength * 0.5f);
            nfloat alpha = (nfloat)MathF.Pow(1 - rippleProgress, 1.6f)
                * ripple.Strength
                * baseAlpha;
            if (alpha <= 0.01f || radiusY <= 0.5f)
                continue;

            CGRect ringRect = new(
                centerX - radiusX,
                originY - radiusY,
                radiusX * 2,
                radiusY * 2);
            NSBezierPath ring = NSBezierPath.FromOvalInRect(ringRect);
            DrawSoftStroke(
                ring,
                gradient.Sample(0.5f),
                width * 2.8f,
                (float)alpha * 0.3f,
                9 * scale + width);
            DrawGradientStroke(ring, bodyRect, gradient, width, alpha);
        }
    }

    private readonly record struct RipplePulse(float Age, float Strength);
}
