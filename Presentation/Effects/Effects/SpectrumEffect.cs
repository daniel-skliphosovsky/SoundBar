using SoundBar.Presentation.Theming;
using static SoundBar.Presentation.Effects.SoundEffectDrawing;

namespace SoundBar.Presentation.Effects;

internal sealed class SpectrumEffect : SoundEffectBase
{
    private const int BarCount = 32;

    public SpectrumEffect()
        : base(SoundEffectType.Spectrum)
    {
    }

    public override void Draw(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        nfloat progress = context.Progress;
        CGRect bodyRect = context.BodyRect;
        CGRect stageRect = context.StageRect;
        CGRect physicalNotchRect = context.PhysicalNotchRect;
        nfloat horizontalPadding = Lerp(6f, 16f, progress);
        nfloat gap = Lerp(1.5f, 2.6f, progress);
        nfloat usableWidth = Max(0, bodyRect.Width - horizontalPadding * 2);
        nfloat barWidth = (usableWidth - gap * (BarCount - 1)) / BarCount;
        if (barWidth < 2f)
        {
            gap = 0.8f;
            barWidth = Max(1f, (usableWidth - gap * (BarCount - 1)) / BarCount);
        }

        nfloat maximumHeight = Lerp(stageRect.Height - 4f, 38f, progress);
        nfloat bottom = context.ShapeRect.Y + 2f;
        SoundEffectGradient gradient = context.Gradient;
        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        graphicsContext.SaveGraphicsState();
        NSShadow shadow = new()
        {
            ShadowBlurRadius = 2f + 3f * progress,
            ShadowOffset = CGSize.Empty,
            ShadowColor = AppColors.WithAlpha(gradient.BlendColor, 0.32f)
        };
        shadow.Set();

        float pulseBoost = 1f + 0.12f * signal.Pulse;
        float beatFill = signal.Pulse * (context.Progress < 0.5f ? 0.14f : 0.05f);
        for (int index = 0; index < BarCount; index++)
        {
            nfloat x = bodyRect.X + horizontalPadding + index * (barWidth + gap);
            NSColor color = gradient.Sample(index / (nfloat)(BarCount - 1));
            NSBezierPath baseline = NSBezierPath.FromRoundedRect(
                new CGRect(x, bottom, barWidth, 1.9f),
                barWidth * 0.5f,
                barWidth * 0.5f);
            AppColors.WithAlpha(color, 0.2f).SetFill();
            baseline.Fill();

            float rawLevel = signal.SampleMirroredBandLevel(index, BarCount);
            float level = Math.Clamp(rawLevel * pulseBoost + beatFill, 0, 1);
            if (level <= 0.018f)
                continue;

            nfloat columnMaximumHeight = maximumHeight;
            bool underNotch = physicalNotchRect.Width > 0
                && x + barWidth > physicalNotchRect.X
                && x < physicalNotchRect.X + physicalNotchRect.Width;
            if (underNotch)
            {
                nfloat notchMaximumHeight = physicalNotchRect.Y - bottom - 1.9f;
                columnMaximumHeight = Clamp(
                    Min(columnMaximumHeight, notchMaximumHeight),
                    0,
                    maximumHeight);
            }

            nfloat shaped = (nfloat)MathF.Pow(level, 1.05f);
            nfloat height = 1.9f + shaped * columnMaximumHeight;
            nfloat corner = Min(barWidth * 0.5f, height * 0.5f);
            NSBezierPath bar = NSBezierPath.FromRoundedRect(
                new CGRect(x, bottom, barWidth, height),
                corner,
                corner);
            AppColors.WithAlpha(color, Math.Clamp(0.42f + 0.55f * (float)shaped, 0, 1)).SetFill();
            bar.Fill();

            if (height > 5f)
            {
                nfloat capHeight = Min(height * 0.26f, barWidth * 0.7f);
                NSBezierPath cap = NSBezierPath.FromRoundedRect(
                    new CGRect(x, bottom + height - capHeight, barWidth, capHeight),
                    capHeight * 0.5f,
                    capHeight * 0.5f);
                AppColors.WithAlpha(color, 0.92f).SetFill();
                cap.Fill();
            }
        }

        graphicsContext.RestoreGraphicsState();
    }
}
