using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

internal sealed class ArtworkView : NSView
{
    private static readonly nfloat CornerRadius = 24;
    private static readonly nfloat PlaceholderIconScale = 0.62f;

    private readonly NSImage? _placeholderIcon;
    private byte[]? _artworkData;
    private NSImage? _artworkImage;
    private bool _hasTrack;

    public ArtworkView(CGRect frame)
        : base(frame)
    {
        _placeholderIcon = IconFactory.CreateTintedAppIcon(AppColors.TextPrimary);
    }

    public void Apply(byte[]? artworkData, bool hasTrack)
    {
        bool needsDisplay = false;

        if (!ReferenceEquals(_artworkData, artworkData))
        {
            _artworkData = artworkData;
            _artworkImage = null;
            needsDisplay = true;

            if (artworkData is { Length: > 0 })
            {
                try
                {
                    _artworkImage = new NSImage(NSData.FromArray(artworkData));
                }
                catch
                {
                    _artworkImage = null;
                }
            }
        }

        if (_hasTrack != hasTrack)
        {
            _hasTrack = hasTrack;
            needsDisplay = true;
        }

        if (needsDisplay)
            NeedsDisplay = true;
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect bounds = Bounds;
        NSBezierPath clipPath = NSBezierPath.FromRoundedRect(bounds, CornerRadius, CornerRadius);

        NSGraphicsContext.CurrentContext?.SaveGraphicsState();
        clipPath.AddClip();

        using (NSGradient gradient = new NSGradient(new[] { AppColors.ArtworkBackdropTop, AppColors.ArtworkBackdropBottom }))
        {
            gradient.DrawInRect(bounds, 90);
        }

        if (_hasTrack && _artworkImage is not null)
            DrawArtwork(bounds);
        else
            DrawPlaceholder(bounds);

        NSGraphicsContext.CurrentContext?.RestoreGraphicsState();

        AppColors.BorderStrong.SetStroke();
        clipPath.LineWidth = 1;
        clipPath.Stroke();
    }

    private void DrawArtwork(CGRect bounds)
    {
        if (_artworkImage is null)
            return;

        CGSize imageSize = _artworkImage.Size;
        if (imageSize.Width <= 0 || imageSize.Height <= 0)
            return;

        double scale = Math.Max(bounds.Width / imageSize.Width, bounds.Height / imageSize.Height);
        double drawWidth = imageSize.Width * scale;
        double drawHeight = imageSize.Height * scale;
        CGRect drawRect = new CGRect(
            (bounds.Width - drawWidth) / 2,
            (bounds.Height - drawHeight) / 2,
            drawWidth,
            drawHeight);

        _artworkImage.Draw(drawRect);
    }

    private void DrawPlaceholder(CGRect bounds)
    {
        if (_placeholderIcon is null)
            return;

        double side = Math.Min(bounds.Width, bounds.Height) * PlaceholderIconScale;
        CGRect iconRect = new(
            (bounds.Width - side) / 2,
            (bounds.Height - side) / 2,
            side,
            side);

        NSGraphicsContext? context = NSGraphicsContext.CurrentContext;
        if (context is not null)
            context.ImageInterpolation = NSImageInterpolation.High;

        _placeholderIcon.Draw(iconRect);
    }
}
