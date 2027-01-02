using SoundBar.Domain.Library;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

[Register(nameof(LibrarySidebarView))]
internal sealed class LibrarySidebarView : NSView
{
    private static readonly nfloat TopPadding = 8;
    private static readonly nfloat BottomPadding = 12;
    private static readonly nfloat SectionHeight = 26;
    private static readonly nfloat ItemHeight = 30;
    private static readonly nfloat ActionHeight = 30;
    private static readonly nfloat SideInset = 8;
    private static readonly nfloat RowCornerRadius = 7;
    private static readonly nfloat TextInset = 10;
    private const string ActionPrefix = "+ ";

    private readonly List<LibrarySidebarRow> _rows = new();
    private readonly List<nfloat> _rowTops = new();
    private readonly List<nfloat> _rowHeights = new();
    private NSTrackingArea? _trackingArea;
    private LibraryCollection _selection = LibraryCollection.AllTracks;
    private nfloat _contentHeight;
    private nfloat _scrollOffset;
    private int _hoveredIndex = -1;

    public LibrarySidebarView(CGRect frame)
        : base(frame)
    {
        ((NSView)this).AccessibilityLabel = UiText.Library;
    }

    public event Action<LibraryCollection>? SelectionChanged;

    public event Action<LibrarySidebarAction>? ActionRequested;

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

    public void Apply(LibraryState state, LibraryCollection selection)
    {
        _selection = selection;
        _rows.Clear();
        _rowTops.Clear();
        _rowHeights.Clear();

        _rows.Add(new LibrarySidebarRow(LibrarySidebarRowKind.Section, UiText.PlaylistSection));
        foreach (LibraryPlaylistEntry entry in LibraryPlaylistCatalog.Enumerate(state))
        {
            _rows.Add(new LibrarySidebarRow(
                LibrarySidebarRowKind.Item,
                entry.Name,
                FormatCount(entry.TrackCount),
                entry.Collection));
        }

        _rows.Add(new LibrarySidebarRow(
            LibrarySidebarRowKind.Action,
            ActionPrefix + UiText.NewPlaylist,
            Action: LibrarySidebarAction.NewPlaylist));
        _rows.Add(new LibrarySidebarRow(
            LibrarySidebarRowKind.Action,
            ActionPrefix + UiText.AddFolder,
            Action: LibrarySidebarAction.AddFolder));

        RecalculateLayout();
        UpdateHoveredIndex(-1);
        ClampScrollOffset();
        NeedsDisplay = true;
    }

    public override void SetFrameSize(CGSize newSize)
    {
        base.SetFrameSize(newSize);
        ClampScrollOffset();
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
        UpdateHoveredIndex(IndexAtPoint(ConvertPointFromView(theEvent.LocationInWindow, null)));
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
        if (index < 0 || index >= _rows.Count)
            return;

        LibrarySidebarRow row = _rows[index];
        if (row.Kind == LibrarySidebarRowKind.Action && row.Action is LibrarySidebarAction action)
        {
            ActionRequested?.Invoke(action);
            return;
        }

        if (row.Kind == LibrarySidebarRowKind.Item && row.Collection is LibraryCollection collection)
        {
            if (_selection == collection)
                return;

            _selection = collection;
            NeedsDisplay = true;
            SelectionChanged?.Invoke(collection);
        }
    }

    public override void ScrollWheel(NSEvent theEvent)
    {
        nfloat maximumOffset = MaximumScrollOffset;
        if (maximumOffset <= 0)
            return;

        nfloat delta = theEvent.HasPreciseScrollingDeltas
            ? theEvent.ScrollingDeltaY
            : theEvent.ScrollingDeltaY * 24;
        if (LibraryMath.Abs(delta) < 0.01f)
            return;

        nfloat nextOffset = LibraryMath.Clamp(_scrollOffset - delta, 0, maximumOffset);
        if (LibraryMath.Abs(nextOffset - _scrollOffset) < 0.01f)
            return;

        _scrollOffset = nextOffset;
        _hoveredIndex = -1;
        NeedsDisplay = true;
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        if (_rows.Count == 0)
            return;

        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext context = graphicsContext.CGContext;
        context.SaveState();
        NSBezierPath.FromRect(Bounds).AddClip();
        try
        {
            for (int index = 0; index < _rows.Count; index++)
            {
                nfloat rowHeight = _rowHeights[index];
                nfloat rowY = Bounds.Height
                    - (_rowTops[index] - _scrollOffset)
                    - rowHeight;
                CGRect rowRect = new(SideInset, rowY, Bounds.Width - SideInset * 2, rowHeight);
                if ((rowRect.Y + rowRect.Height) < 0 || rowRect.Y > Bounds.Height)
                    continue;

                DrawRow(_rows[index], index, rowRect);
            }
        }
        finally
        {
            context.RestoreState();
        }
    }

    private void DrawRow(LibrarySidebarRow row, int index, CGRect rowRect)
    {
        switch (row.Kind)
        {
            case LibrarySidebarRowKind.Section:
                LibraryDraw.DrawText(
                    row.Title.ToUpperInvariant(),
                    new CGRect(TextInset + SideInset, rowRect.Y, rowRect.Width - TextInset, rowRect.Height),
                    AppFonts.SidebarSection,
                    AppColors.TextDisabled);
                break;

            case LibrarySidebarRowKind.Item:
                {
                    bool selected = row.Collection is LibraryCollection collection
                        && collection == _selection;
                    bool hovered = index == _hoveredIndex && !selected;
                    CGRect itemRect = InsetVertical(rowRect, 1);
                    if (selected)
                    {
                        LibraryDraw.DrawRoundedRect(
                            itemRect,
                            RowCornerRadius,
                            AppColors.Surface,
                            AppColors.Border);
                    }
                    else if (hovered)
                    {
                        LibraryDraw.DrawRoundedRect(
                            itemRect,
                            RowCornerRadius,
                            AppColors.HoverBackground);
                    }

                    nfloat countWidth = string.IsNullOrEmpty(row.CountText) ? 0 : 32;
                    nfloat titleWidth = LibraryMath.Max(0, itemRect.Width - TextInset * 2 - countWidth);
                    LibraryDraw.DrawText(
                        row.Title,
                        new CGRect(itemRect.X + TextInset, itemRect.Y, titleWidth, itemRect.Height),
                        AppFonts.SidebarItem,
                        selected || hovered ? AppColors.TextPrimary : AppColors.TextSecondary);

                    if (!string.IsNullOrEmpty(row.CountText))
                    {
                        LibraryDraw.DrawText(
                            row.CountText,
                            new CGRect(
                                itemRect.X + itemRect.Width - TextInset - 32,
                                itemRect.Y,
                                32,
                                itemRect.Height),
                            AppFonts.SidebarCount,
                            selected ? AppColors.TextSecondary : AppColors.TextDisabled,
                            NSTextAlignment.Right);
                    }

                    break;
                }

            case LibrarySidebarRowKind.Action:
                {
                    bool hovered = index == _hoveredIndex;
                    if (hovered)
                    {
                        LibraryDraw.DrawRoundedRect(
                            InsetVertical(rowRect, 1),
                            RowCornerRadius,
                            AppColors.HoverBackground);
                    }

                    LibraryDraw.DrawText(
                        row.Title,
                        new CGRect(rowRect.X + TextInset, rowRect.Y, rowRect.Width - TextInset * 2, rowRect.Height),
                        AppFonts.SidebarItem,
                        hovered ? AppColors.TextPrimary : AppColors.TextDisabled);
                    break;
                }
        }
    }

    private void RecalculateLayout()
    {
        _rowTops.Clear();
        _rowHeights.Clear();

        nfloat top = TopPadding;
        foreach (LibrarySidebarRow row in _rows)
        {
            nfloat height = row.Kind switch
            {
                LibrarySidebarRowKind.Section => SectionHeight,
                LibrarySidebarRowKind.Action => ActionHeight,
                _ => ItemHeight
            };
            _rowTops.Add(top);
            _rowHeights.Add(height);
            top += height;
        }

        _contentHeight = top + BottomPadding;
    }

    private nfloat MaximumScrollOffset =>
        LibraryMath.Max(0, _contentHeight - Bounds.Height);

    private void ClampScrollOffset()
    {
        _scrollOffset = LibraryMath.Clamp(_scrollOffset, 0, MaximumScrollOffset);
    }

    private int IndexAtPoint(CGPoint point)
    {
        if (!Bounds.Contains(point) || _rows.Count == 0)
            return -1;

        nfloat offsetFromTop = Bounds.Height - point.Y + _scrollOffset;
        for (int index = 0; index < _rows.Count; index++)
        {
            nfloat top = _rowTops[index];
            if (offsetFromTop < top)
                return -1;

            if (offsetFromTop < top + _rowHeights[index])
                return index;
        }

        return -1;
    }

    private void UpdateHoveredIndex(int index)
    {
        if (index == _hoveredIndex)
            return;

        _hoveredIndex = index;
        NeedsDisplay = true;
    }

    private static CGRect InsetVertical(CGRect rect, nfloat inset) =>
        new(rect.X, rect.Y + inset, rect.Width, LibraryMath.Max(0, rect.Height - inset * 2));

    private static string? FormatCount(int count) =>
        count > 0 ? count.ToString() : null;

}
