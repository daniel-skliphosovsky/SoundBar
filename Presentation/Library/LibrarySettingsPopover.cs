using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

internal sealed class LibrarySettingsPopover : IDisposable
{
    private static readonly CGSize PopoverSize = new(228, 196);

    private readonly LibraryDisplaySettings _settings;
    private readonly NSPopover _popover;
    private readonly LibrarySettingsContentView _contentView;
    private bool _disposed;

    public LibrarySettingsPopover(LibraryDisplaySettings settings)
    {
        _settings = settings;
        _contentView = new LibrarySettingsContentView(settings);
        _contentView.Frame = new CGRect(CGPoint.Empty, PopoverSize);

        NSViewController controller = new();
        controller.View = _contentView;

        _popover = new NSPopover
        {
            ContentViewController = controller,
            ContentSize = PopoverSize,
            Behavior = NSPopoverBehavior.Transient,
            Animates = true,
            Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua)
        };
    }

    public void Show(NSView anchor)
    {
        if (_disposed)
            return;

        if (_popover.Shown)
        {
            _popover.Close();
            return;
        }

        _contentView.Refresh();
        _popover.Show(anchor.Bounds, anchor, NSRectEdge.MinYEdge);
    }

    public void Close()
    {
        if (!_disposed && _popover.Shown)
            _popover.Close();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _popover.Close();
        _popover.Dispose();
    }
}

[Register(nameof(LibrarySettingsContentView))]
internal sealed class LibrarySettingsContentView : NSView
{
    private static readonly nfloat RowX = 8;
    private static readonly nfloat RowHeight = 28;
    private static readonly nfloat RowSpacing = 4;
    private static readonly nfloat FirstRowY = 16;
    private static readonly nfloat CheckboxSize = 14;
    private static readonly nfloat RowCornerRadius = 6;

    private readonly (string Title, Func<bool> IsChecked, Action<bool> SetChecked)[] _options;
    private NSTrackingArea? _trackingArea;
    private int _hoveredIndex = -1;

    public LibrarySettingsContentView(LibraryDisplaySettings settings)
        : base(CGRect.Empty)
    {
        _options = new (string, Func<bool>, Action<bool>)[]
        {
            (UiText.ShowArtist, () => settings.ShowArtist, settings.SetShowArtist),
            (UiText.ShowAlbum, () => settings.ShowAlbum, settings.SetShowAlbum),
            (UiText.ShowDuration, () => settings.ShowDuration, settings.SetShowDuration),
            (UiText.ShowFolder, () => settings.ShowFolder, settings.SetShowFolder)
        };
    }

    public void Refresh()
    {
        NeedsDisplay = true;
    }

    public override void UpdateTrackingAreas()
    {
        base.UpdateTrackingAreas();

        if (_trackingArea is not null)
            RemoveTrackingArea(_trackingArea);

        _trackingArea = new NSTrackingArea(
            Bounds,
            NSTrackingAreaOptions.MouseEnteredAndExited
                | NSTrackingAreaOptions.MouseMoved
                | NSTrackingAreaOptions.ActiveAlways
                | NSTrackingAreaOptions.InVisibleRect,
            this,
            null);
        AddTrackingArea(_trackingArea);
    }

    public override void MouseMoved(NSEvent theEvent)
    {
        int index = IndexAtPoint(ConvertPointFromView(theEvent.LocationInWindow, null));
        if (index == _hoveredIndex)
            return;

        _hoveredIndex = index;
        NeedsDisplay = true;
    }

    public override void MouseExited(NSEvent theEvent)
    {
        if (_hoveredIndex == -1)
            return;

        _hoveredIndex = -1;
        NeedsDisplay = true;
    }

    public override void MouseDown(NSEvent theEvent)
    {
        int index = IndexAtPoint(ConvertPointFromView(theEvent.LocationInWindow, null));
        if (index < 0 || index >= _options.Length)
            return;

        var option = _options[index];
        option.SetChecked(!option.IsChecked());
        NeedsDisplay = true;
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        LibraryDraw.DrawText(
            UiText.DisplaySectionTitle,
            new CGRect(16, 166, Bounds.Width - 32, 20),
            AppFonts.SettingsTitle,
            AppColors.TextPrimary);
        LibraryDraw.DrawText(
            UiText.DisplaySectionSubtitle,
            new CGRect(16, 148, Bounds.Width - 32, 14),
            AppFonts.SettingsSubtitle,
            AppColors.TextDisabled);

        for (int index = 0; index < _options.Length; index++)
        {
            CGRect rowRect = RowRect(index);
            bool hovered = index == _hoveredIndex;
            if (hovered)
            {
                LibraryDraw.DrawRoundedRect(
                    rowRect,
                    RowCornerRadius,
                    AppColors.HoverBackground);
            }

            bool isChecked = _options[index].IsChecked();
            CGRect checkboxRect = new(
                rowRect.X + 10,
                rowRect.Y + (rowRect.Height - CheckboxSize) / 2,
                CheckboxSize,
                CheckboxSize);
            if (isChecked)
            {
                LibraryDraw.DrawRoundedRect(
                    checkboxRect,
                    4,
                    AppColors.TextPrimary,
                    AppColors.TextPrimary);
                LibraryDraw.DrawSymbol(
                    AppSymbols.Checkmark,
                    checkboxRect,
                    9,
                    AppColors.DarkGlyph);
            }
            else
            {
                LibraryDraw.DrawRoundedRect(
                    checkboxRect,
                    4,
                    AppColors.White(0.04f),
                    hovered ? AppColors.BorderStrong : AppColors.Border);
            }

            LibraryDraw.DrawText(
                _options[index].Title,
                new CGRect(rowRect.X + 34, rowRect.Y, rowRect.Width - 44, rowRect.Height),
                AppFonts.SettingsItem,
                isChecked || hovered ? AppColors.TextPrimary : AppColors.TextSecondary);
        }
    }

    private CGRect RowRect(int index)
    {
        nfloat y = FirstRowY + (_options.Length - 1 - index) * (RowHeight + RowSpacing);
        return new CGRect(RowX, y, Bounds.Width - RowX * 2, RowHeight);
    }

    private int IndexAtPoint(CGPoint point)
    {
        for (int index = 0; index < _options.Length; index++)
        {
            if (RowRect(index).Contains(point))
                return index;
        }

        return -1;
    }
}
