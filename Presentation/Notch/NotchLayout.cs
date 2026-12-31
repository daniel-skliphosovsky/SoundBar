namespace SoundBar.Presentation.Notch;

internal static class NotchLayout
{
    public const int CollapsedSideExtension = 32;
    public const int CollapsedBottomExtension = 14;
    public const int EffectMargin = 18;
    public const int EffectStripHeight = 36;
    public const int ExpandedBodyWidth = 400;
    public const int MinimumExpandedExtraWidth = 150;
    public const int ExpandedContentHeight = 124;
    public const int CollapsedCornerRadius = 22;
    public const int ExpandedCornerRadius = 28;
    public const int ExpandedTopFlare = 26;

    public const int ContentHorizontalPadding = 18;
    public const int ContentBottomPadding = 24;
    public const int ArtworkSize = 56;
    public const int ArtworkTextGap = 12;
    public const int ControlsGap = 10;
    public const int PlayButtonSize = 40;
    public const int PlaySymbolSize = 18;
    public const int TrackControlSize = 26;
    public const int TrackControlSymbolSize = 12;
    public const int ControlGap = 4;
    public const int SeekBarHeight = 14;
    public const int SeekBarY = 24;
    public const int TimeWidth = 36;
    public const int TimeGap = 3;
    public const int ArtistY = 44;
    public const int ArtistHeight = 18;
    public const int TitleY = 64;
    public const int TitleHeight = 22;
    public const int PlayButtonY = 38;

    public const int OptionButtonSize = 22;
    public const int OptionGap = 8;
    public const int OptionButtonY = 94;

    public static CGRect GetShapeFrame(
        NotchGeometry geometry,
        double expansion,
        double effectReveal = 1)
    {
        nfloat progress = (nfloat)Math.Clamp(expansion, 0, 1);
        nfloat reveal = (nfloat)Math.Clamp(effectReveal, 0, 1);

        nfloat collapsedBodyWidth = geometry.NotchRect.Width + CollapsedSideExtension * 2;
        nfloat expandedBodyWidth = (nfloat)Math.Max(
            (double)ExpandedBodyWidth,
            (double)collapsedBodyWidth + MinimumExpandedExtraWidth);
        nfloat bodyWidth = Lerp(collapsedBodyWidth, expandedBodyWidth, progress);
        nfloat flare = GetTopFlare(progress);
        nfloat shapeWidth = bodyWidth + flare * 2;

        nfloat collapsedHeight = geometry.NotchHeight + CollapsedBottomExtension;
        nfloat expandedHeight = geometry.NotchHeight + ExpandedContentHeight + EffectStripHeight * reveal;
        nfloat shapeHeight = Lerp(collapsedHeight, expandedHeight, progress);
        nfloat centerX = geometry.NotchRect.X + geometry.NotchRect.Width / 2;
        nfloat screenTop = geometry.ScreenFrame.Y + geometry.ScreenFrame.Height;

        return new CGRect(
            centerX - shapeWidth / 2,
            screenTop - shapeHeight,
            shapeWidth,
            shapeHeight);
    }

    public static CGRect GetPanelFrame(NotchGeometry geometry, double expansion, double effectReveal = 1)
    {
        CGRect shapeFrame = GetShapeFrame(geometry, expansion, effectReveal);
        return new CGRect(
            shapeFrame.X - EffectMargin,
            shapeFrame.Y - EffectMargin,
            shapeFrame.Width + EffectMargin * 2,
            shapeFrame.Height + EffectMargin);
    }

    public static CGRect GetShapeRect(CGRect panelBounds) =>
        new(
            panelBounds.X + EffectMargin,
            panelBounds.Y + EffectMargin,
            panelBounds.Width - EffectMargin * 2,
            panelBounds.Height - EffectMargin);

    public static CGRect GetBodyRect(CGRect panelBounds, double expansion)
    {
        CGRect shapeRect = GetShapeRect(panelBounds);
        nfloat flare = GetTopFlare(expansion);
        return new CGRect(
            shapeRect.X + flare,
            shapeRect.Y,
            shapeRect.Width - flare * 2,
            shapeRect.Height);
    }

    public static CGRect GetContentRect(CGRect panelBounds, double expansion, double effectReveal = 1)
    {
        CGRect bodyRect = GetBodyRect(panelBounds, expansion);
        nfloat progress = (nfloat)Math.Clamp(expansion, 0, 1);
        nfloat reveal = (nfloat)Math.Clamp(effectReveal, 0, 1);
        nfloat stripHeight = EffectStripHeight * reveal * progress;
        return new CGRect(
            bodyRect.X,
            bodyRect.Y + stripHeight,
            bodyRect.Width,
            Math.Max(0, bodyRect.Height - stripHeight));
    }

    public static nfloat GetCornerRadius(double expansion)
    {
        nfloat progress = (nfloat)Math.Clamp(expansion, 0, 1);
        return Lerp(CollapsedCornerRadius, ExpandedCornerRadius, progress);
    }

    public static nfloat GetTopFlare(double expansion)
    {
        nfloat progress = (nfloat)Math.Clamp(expansion, 0, 1);
        return ExpandedTopFlare * progress;
    }

    private static nfloat Lerp(nfloat from, nfloat to, nfloat progress) =>
        from + (to - from) * progress;
}
