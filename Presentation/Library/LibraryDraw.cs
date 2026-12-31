using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

internal static class LibraryDraw
{
    public static void DrawText(
        string? text,
        CGRect rect,
        NSFont font,
        NSColor color,
        NSTextAlignment alignment = NSTextAlignment.Left)
    {
        if (string.IsNullOrEmpty(text) || rect.Width <= 0 || rect.Height <= 0)
            return;

        NSMutableParagraphStyle style = new()
        {
            Alignment = alignment,
            LineBreakMode = NSLineBreakMode.TruncatingTail
        };
        NSStringAttributes attributes = new()
        {
            Font = font,
            ForegroundColor = color,
            ParagraphStyle = style
        };

        using NSAttributedString attributed = new(text, attributes);
        nfloat lineHeight = font.Ascender - font.Descender + font.Leading;
        if (lineHeight <= 0)
            lineHeight = rect.Height;

        nfloat height = LibraryMath.Min(rect.Height, lineHeight);
        nfloat y = rect.Y + (rect.Height - height) / 2;
        attributed.DrawString(
            new CGRect(rect.X, y, rect.Width, height),
            NSStringDrawingOptions.UsesLineFragmentOrigin
                | NSStringDrawingOptions.TruncatesLastVisibleLine);
    }

    public static void DrawSymbol(string symbolName, CGRect rect, nfloat size, NSColor tint)
    {
        NSImage? image = IconFactory.CreateTintedSymbol(
            symbolName,
            size,
            NSFontWeight.Semibold,
            tint);
        if (image is null)
            return;

        CGRect iconRect = new(
            rect.X + (rect.Width - size) / 2,
            rect.Y + (rect.Height - size) / 2,
            size,
            size);
        image.Draw(iconRect);
    }

    public static void DrawRoundedRect(
        CGRect rect,
        nfloat radius,
        NSColor fill,
        NSColor? stroke = null,
        nfloat? strokeWidth = null)
    {
        NSBezierPath path = NSBezierPath.FromRoundedRect(rect, radius, radius);
        fill.SetFill();
        path.Fill();

        if (stroke is null)
            return;

        stroke.SetStroke();
        path.LineWidth = strokeWidth ?? 1f;
        path.Stroke();
    }

    public static void DrawCircle(
        CGRect rect,
        NSColor fill,
        NSColor? stroke = null,
        nfloat? strokeWidth = null)
    {
        NSBezierPath path = NSBezierPath.FromOvalInRect(rect);
        fill.SetFill();
        path.Fill();

        if (stroke is null)
            return;

        stroke.SetStroke();
        path.LineWidth = strokeWidth ?? 1f;
        path.Stroke();
    }
}
