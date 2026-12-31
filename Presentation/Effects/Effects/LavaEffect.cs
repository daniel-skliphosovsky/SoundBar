using static SoundBar.Presentation.Effects.SoundEffectDrawing;

namespace SoundBar.Presentation.Effects;

internal sealed class LavaEffect : SoundEffectBase
{
    private const float DrumOnsetThreshold = 0.08f;
    private const int MaximumBlobs = 32;

    private readonly List<LavaBlob> _blobs = new();
    private readonly Random _random = new(2026);
    private float _spawnAccumulator;

    public LavaEffect()
        : base(SoundEffectType.Lava)
    {
    }

    public override bool IsAnimating => _blobs.Count > 0;

    public override void Reset()
    {
        _blobs.Clear();
        _spawnAccumulator = 0;
    }

    public override void Update(SoundEffectUpdateContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float drums = Math.Clamp(signal.Drums * 1.2f, 0, 1);
        if (context.HasOnset && context.OnsetStrength > 0 && drums > DrumOnsetThreshold)
        {
            float burstStrength = Math.Clamp(
                context.OnsetStrength * (0.45f + 0.55f * drums),
                0.2f,
                1f);
            SpawnBurst(burstStrength, context.Expansion);
        }

        if (drums > 0.02f)
        {
            _spawnAccumulator += context.DeltaSeconds * (0.15f + drums * 1.9f);
            while (_spawnAccumulator >= 1f)
            {
                _spawnAccumulator -= 1f;
                if (_blobs.Count < MaximumBlobs)
                    SpawnBlob(0.25f + drums * 0.6f, context.Expansion);
            }
        }
        else
        {
            _spawnAccumulator = 0;
        }

        for (int index = _blobs.Count - 1; index >= 0; index--)
        {
            LavaBlob blob = _blobs[index];
            blob.Age += context.DeltaSeconds;
            if (blob.Age >= blob.Lifetime)
            {
                _blobs.RemoveAt(index);
                continue;
            }

            blob.Y += blob.VelocityY * (0.7f + 0.5f * drums) * context.DeltaSeconds;
            blob.X = Math.Clamp(
                blob.X + MathF.Sin(blob.Age * blob.WobbleSpeed + blob.WobblePhase)
                    * blob.WobbleAmount
                    * context.DeltaSeconds,
                0.02f,
                0.98f);
            _blobs[index] = blob;
        }
    }

    public override void Draw(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        float drums = Math.Clamp(signal.Drums * 1.2f, 0, 1);
        if (drums <= 0.004f && _blobs.Count == 0)
            return;

        nfloat progress = context.Progress;
        nfloat spread = GetSpreadScale(context.Intensity);
        nfloat scale = Lerp(MinimumEffectScale, MaximumEffectScale, progress) * spread;
        CGRect bodyRect = context.BodyRect;
        CGRect stageRect = context.StageRect;
        nfloat stageHeight = stageRect.Height;
        SoundEffectGradient gradient = context.Gradient;
        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext cg = graphicsContext.CGContext;
        DrawBottomWash(
            context.ShapeRect,
            context.Expansion,
            gradient,
            drums,
            0.24f);
        DrawRadialGlow(
            cg,
            new CGPoint(bodyRect.X + bodyRect.Width / 2, context.ShapeRect.Y),
            bodyRect.Width * 0.45f * spread,
            stageHeight * 0.42f * spread,
            gradient.Sample(0.5f),
            Math.Clamp(0.04f + 0.42f * drums, 0, 0.7f));

        cg.SaveState();
        cg.SetBlendMode(CGBlendMode.Screen);
        foreach (LavaBlob blob in _blobs)
        {
            float life = blob.Age / blob.Lifetime;
            if (life >= 1)
                continue;

            float appear = MathF.Min(1f, blob.Age / 0.18f);
            float fade = MathF.Pow(1f - life, 0.85f) * appear;
            if (fade <= 0.01f)
                continue;

            nfloat x = bodyRect.X + blob.X * bodyRect.Width;
            nfloat y = context.ShapeRect.Y + blob.Y * stageHeight;
            nfloat wobble = 1f + 0.16f * MathF.Sin(blob.Age * blob.WobbleSpeed * 1.7f + blob.WobblePhase);
            nfloat swell = 0.72f + 0.34f * MathF.Sin(MathF.Min(1f, life) * MathF.PI);
            nfloat radius = blob.Radius * wobble * swell * scale;
            if (radius <= 0.5f)
                continue;

            NSColor color = gradient.Sample(blob.ColorPosition);
            float alpha = Math.Clamp(0.35f + 0.45f * blob.Strength, 0, 1) * fade;
            DrawRadialGlow(
                cg,
                new CGPoint(x, y),
                radius * 0.95f,
                radius * 1.42f,
                color,
                alpha * 0.4f);
            DrawRadialGlow(
                cg,
                new CGPoint(x, y),
                radius * 0.58f,
                radius * 0.88f,
                color,
                alpha * 0.78f);
            DrawRadialGlow(
                cg,
                new CGPoint(x - radius * 0.14f, y + radius * 0.24f),
                radius * 0.24f,
                radius * 0.3f,
                gradient.Sample(Math.Clamp(blob.ColorPosition + 0.2f, 0, 1)),
                alpha * 0.48f);
        }

        cg.RestoreState();
    }

    private void SpawnBurst(float strength, float expansion)
    {
        int count = 1 + (int)(strength * 2.5f);
        for (int index = 0; index < count && _blobs.Count < MaximumBlobs; index++)
            SpawnBlob(strength, expansion);
    }

    private void SpawnBlob(float strength, float expansion)
    {
        bool collapsed = expansion < 0.4f;
        float x;
        if (collapsed)
        {
            bool wing = _random.NextDouble() < 0.78;
            if (wing)
            {
                bool leftWing = _random.NextDouble() < 0.5;
                x = leftWing
                    ? NextFloat(0.045f, 0.112f)
                    : NextFloat(0.888f, 0.955f);
            }
            else
            {
                x = NextFloat(0.22f, 0.78f);
            }
        }
        else
        {
            x = NextFloat(0.05f, 0.95f);
        }

        _blobs.Add(new LavaBlob
        {
            X = x,
            Y = NextFloat(0.0f, 0.08f),
            VelocityY = NextFloat(0.16f, 0.32f) * (0.72f + 0.5f * strength),
            WobbleSpeed = NextFloat(2.2f, 4.2f),
            WobblePhase = NextFloat(0, MathF.PI * 2),
            WobbleAmount = NextFloat(0.018f, 0.05f),
            Radius = NextFloat(7f, 13f) * (collapsed ? 0.88f : 1.12f) * (0.82f + 0.38f * strength),
            Age = 0,
            Lifetime = NextFloat(1.3f, 2.2f) / (0.85f + 0.3f * strength),
            ColorPosition = Math.Clamp(x + NextFloat(-0.12f, 0.12f), 0, 1),
            Strength = strength
        });
    }

    private float NextFloat(float minimum, float maximum) =>
        minimum + (float)_random.NextDouble() * (maximum - minimum);

    private struct LavaBlob
    {
        public float X;
        public float Y;
        public float VelocityY;
        public float WobbleSpeed;
        public float WobblePhase;
        public float WobbleAmount;
        public float Radius;
        public float Age;
        public float Lifetime;
        public float ColorPosition;
        public float Strength;
    }
}
