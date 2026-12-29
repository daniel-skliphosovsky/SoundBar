namespace SoundBar.Presentation.Shared;

internal static class IconFactory
{
    private static readonly nfloat CanvasPadding = 4;

    public static NSImage? CreateTintedAppIcon(NSColor tint)
    {
        string? iconPath = NSBundle.MainBundle.PathForResource(
            AppResources.AppIconName,
            AppResources.ImageExtension);
        if (string.IsNullOrEmpty(iconPath))
            return null;

        NSImage? source = new NSImage(iconPath);
        CGSize size = new(256, 256);
        CGRect rect = new(CGPoint.Empty, size);

        return NSImage.ImageWithSize(size, false, _ =>
        {
            source.Draw(rect);
            tint.SetFill();
            NSGraphics.RectFill(rect, NSCompositingOperation.SourceAtop);
            return true;
        });
    }

    public static NSImage? CreateTintedSymbol(string symbolName, nfloat pointSize, nfloat weight, NSColor tint)
    {
        NSImage? baseImage = NSImage.GetSystemSymbol(symbolName, null);
        if (baseImage is null)
            return null;

        NSImageSymbolConfiguration configuration = NSImageSymbolConfiguration.Create(pointSize, (double)weight);
        NSImage configured = baseImage.GetImage(configuration) ?? baseImage;
        nfloat canvasSize = pointSize + CanvasPadding;
        CGRect canvasRect = new CGRect(0, 0, canvasSize, canvasSize);

        NSImage image = NSImage.ImageWithSize(new CGSize(canvasSize, canvasSize), false, _ =>
        {
            configured.Draw(canvasRect);
            tint.SetFill();
            NSGraphics.RectFill(canvasRect, NSCompositingOperation.SourceAtop);
            return true;
        });

        image.Template = false;
        return image;
    }
}
