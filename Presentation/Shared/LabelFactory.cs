namespace SoundBar.Presentation.Shared;

internal static class LabelFactory
{
    public static NSTextField Create(
        string text,
        NSFont font,
        NSColor color,
        NSTextAlignment alignment)
    {
        NSTextField label = NSTextField.CreateLabel(text);
        label.Font = font;
        label.TextColor = color;
        label.Alignment = alignment;
        label.LineBreakMode = NSLineBreakMode.TruncatingTail;
        label.MaximumNumberOfLines = 1;
        label.DrawsBackground = false;
        label.Bordered = false;
        label.Editable = false;
        label.Selectable = false;
        return label;
    }

    public static void SetText(NSTextField label, string text)
    {
        if (label.StringValue == text)
            return;

        label.StringValue = text;
    }
}
