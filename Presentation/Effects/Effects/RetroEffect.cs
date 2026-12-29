using SoundBar.Presentation.Theming;
using static SoundBar.Presentation.Effects.SoundEffectDrawing;

namespace SoundBar.Presentation.Effects;

internal sealed class RetroEffect : SoundEffectBase
{
    private const int CollapsedColumnCount = 28;
    private const int ExpandedColumnCount = 40;
    private const int CollapsedVisibleRows = 4;
    private const int ExpandedRowCount = 6;
    private const float CollapsedGapRatio = 0.26f;
    private const float ExpandedGapRatio = 0.3f;
    private const float CollapsedCellAspect = 2.9f;

    public RetroEffect()
        : base(SoundEffectType.Retro)
    {
    }

    public override void Draw(SoundEffectRenderContext context)
    {
        SoundEffectSignal signal = context.Signal;
        nfloat progress = context.Progress;
        CGRect bodyRect = context.BodyRect;
        CGRect stageRect = context.StageRect;
        CGRect notchRect = context.PhysicalNotchRect;
        nfloat horizontalPadding = Lerp(6f, 16f, progress);
        nfloat verticalPadding = Lerp(2f, 4f, progress);
        nfloat usableWidth = Max(0, bodyRect.Width - horizontalPadding * 2);
        nfloat usableHeight = Max(0, stageRect.Height - verticalPadding);
        nfloat bottom = context.ShapeRect.Y + 2f;
        nfloat stageTop = stageRect.Y + stageRect.Height;

        int columnCount = (int)MathF.Round((float)Lerp(CollapsedColumnCount, ExpandedColumnCount, progress));
        nfloat collapsedSpan = Max(
            4f,
            Min(stageTop, notchRect.Width > 0 ? notchRect.Y : stageTop) - bottom);
        nfloat collapsedCellHeight = Max(
            1f,
            collapsedSpan / (CollapsedVisibleRows + (CollapsedVisibleRows - 1) * CollapsedGapRatio));
        nfloat expandedCellHeight = Max(
            1.5f,
            usableHeight / (ExpandedRowCount + (ExpandedRowCount - 1) * ExpandedGapRatio));
        nfloat cellHeight = Lerp(collapsedCellHeight, expandedCellHeight, progress);
        nfloat gapRatio = Lerp(CollapsedGapRatio, ExpandedGapRatio, progress);
        nfloat gapY = cellHeight * gapRatio;

        nfloat desiredGapX = Lerp(1.4f, 2.0f, progress);
        nfloat maxCellWidth = Max(0.8f, (usableWidth - desiredGapX * (columnCount - 1)) / columnCount);
        nfloat aspect = Lerp(CollapsedCellAspect, 1f, progress);
        nfloat cellWidth = Max(0.8f, Min(maxCellWidth, cellHeight * aspect));
        nfloat gapX = columnCount > 1
            ? Max(0f, (usableWidth - columnCount * cellWidth) / (columnCount - 1))
            : 0f;
        nfloat radius = Min(cellWidth, cellHeight) * Lerp(0.24f, 0.3f, progress);
        nfloat totalWidth = columnCount * cellWidth + (columnCount - 1) * gapX;
        nfloat startX = bodyRect.X + (bodyRect.Width - totalWidth) / 2;
        SoundEffectGradient gradient = context.Gradient;
        NSColor latticeColor = AppColors.White(0.06f);

        int[] rowCounts = new int[columnCount];
        for (int column = 0; column < columnCount; column++)
        {
            nfloat x = startX + column * (cellWidth + gapX);
            bool underNotch = notchRect.Width > 0
                && x + cellWidth > notchRect.X
                && x < notchRect.X + notchRect.Width;
            nfloat columnTop = underNotch ? Min(stageTop, notchRect.Y) : stageTop;
            nfloat span = Max(0, columnTop - bottom);
            int rows = Math.Max(
                1,
                (int)MathF.Floor((float)((span + gapY) / (cellHeight + gapY))));
            rowCounts[column] = rows;
        }

        for (int column = 0; column < columnCount; column++)
        {
            nfloat x = startX + column * (cellWidth + gapX);
            for (int row = 0; row < rowCounts[column]; row++)
            {
                nfloat y = bottom + row * (cellHeight + gapY);
                NSBezierPath cell = NSBezierPath.FromRoundedRect(
                    new CGRect(x, y, cellWidth, cellHeight),
                    radius,
                    radius);
                latticeColor.SetFill();
                cell.Fill();
            }
        }

        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        graphicsContext.SaveGraphicsState();
        NSShadow shadow = new()
        {
            ShadowBlurRadius = 2f + 3f * progress,
            ShadowOffset = CGSize.Empty,
            ShadowColor = AppColors.WithAlpha(gradient.BlendColor, 0.38f)
        };
        shadow.Set();

        float pulseBoost = 1f + 0.14f * signal.Pulse;
        for (int column = 0; column < columnCount; column++)
        {
            float rawLevel = signal.SampleMirroredBandLevel(column, columnCount);
            float level = Math.Clamp(rawLevel * pulseBoost + 0.03f * signal.Pulse, 0, 1);
            if (level <= 0.018f)
                continue;

            int rows = rowCounts[column];
            float filledCells = level * rows;
            NSColor columnColor = gradient.Sample(column / (nfloat)(columnCount - 1));
            nfloat x = startX + column * (cellWidth + gapX);
            for (int row = 0; row < rows; row++)
            {
                nfloat remaining = filledCells - row;
                if (remaining <= 0.02f)
                    continue;

                nfloat fill = Clamp(remaining, 0, 1);
                nfloat y = bottom + row * (cellHeight + gapY);
                NSBezierPath cell = NSBezierPath.FromRoundedRect(
                    new CGRect(x, y, cellWidth, cellHeight),
                    radius,
                    radius);

                graphicsContext.SaveGraphicsState();
                cell.AddClip();
                AppColors.WithAlpha(columnColor, Math.Clamp(0.2f + 0.5f * (float)fill * pulseBoost, 0, 1)).SetFill();
                NSBezierPath.FromRect(new CGRect(x, y, cellWidth, cellHeight)).Fill();
                AppColors.WithAlpha(columnColor, Math.Clamp(0.84f * pulseBoost, 0, 1)).SetFill();
                NSBezierPath.FromRect(new CGRect(x, y, cellWidth, cellHeight * fill)).Fill();
                graphicsContext.RestoreGraphicsState();
            }
        }

        graphicsContext.RestoreGraphicsState();
    }
}
