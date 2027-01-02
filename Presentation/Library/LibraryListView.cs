using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

[Register(nameof(LibraryListView))]
internal sealed class LibraryListView : NSView
{
    private static readonly nfloat TopPadding = 4;
    private static readonly nfloat BottomPadding = 12;
    private static readonly nfloat SideInset = 4;
    private static readonly nfloat RightSideInset = 14;
    private static readonly nfloat RowCornerRadius = 8;
    private static readonly nfloat ActionButtonSize = 24;
    private static readonly nfloat DurationWidth = 46;
    private static readonly nfloat StarSize = 10;
    private static readonly nfloat StarGap = 1.5f;
    private static readonly nfloat QueueBadgeWidth = 30;
    private static readonly nfloat ScrollbarInset = 4;
    private static readonly nfloat ScrollbarWidth = 3;
    private static readonly nfloat ScrollbarHitWidth = 10;
    private static readonly nfloat ScrollbarMinThumbHeight = 28;
    private readonly HotkeySettings _hotkeys;
    private readonly List<LibraryListRow> _rows = new();
    private readonly List<nfloat> _rowTops = new();
    private readonly List<nfloat> _rowHeights = new();
    private NSTrackingArea? _trackingArea;
    private nfloat _contentHeight;
    private nfloat _scrollOffset;
    private int _hoveredIndex = -1;
    private int _selectedIndex = -1;
    private string? _selectedTrackPath;
    private bool _scrollbarHovered;
    private bool _scrollbarDragging;
    private nfloat _scrollbarDragOffset;

    public LibraryListView(CGRect frame, HotkeySettings? hotkeys = null)
        : base(frame)
    {
        _hotkeys = hotkeys ?? HotkeySettings.Default;
        ((NSView)this).AccessibilityLabel = UiText.Library;
    }

    public event Action<int>? RowActivated;

    public event Action<int, CGPoint>? RowActionRequested;

    public event Action<LibraryListRow, CGPoint, NSView>? ContextMenuRequested;

    public event Action<HotkeyAction, LibraryListRow>? ShortcutRequested;

    public override bool AcceptsFirstResponder() => true;

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

    public void ApplyRows(IReadOnlyList<LibraryListRow> rows, bool resetScroll)
    {
        _rows.Clear();
        _rows.AddRange(rows);
        _hoveredIndex = -1;
        _scrollbarHovered = false;
        _scrollbarDragging = false;

        if (resetScroll)
            _scrollOffset = 0;

        ResolveSelection();
        RecalculateLayout();
        ClampScrollOffset();
        NeedsDisplay = true;
    }

    public void FocusSelection()
    {
        Window?.MakeFirstResponder(this);
    }

    public bool HandleShortcutKey(NSEvent theEvent)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _rows.Count)
            return false;

        HotkeyAction? action = _hotkeys.Resolve(
            theEvent.KeyCode,
            theEvent.ModifierFlags);
        if (action is null)
            return false;

        LibraryListRow row = _rows[_selectedIndex];
        if (row.Kind != LibraryListRowKind.Track)
            return false;

        ShortcutRequested?.Invoke(action.Value, row);
        return true;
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
        CGPoint point = ConvertPointFromView(theEvent.LocationInWindow, null);
        bool overScrollbar = IsScrollbarVisible && ScrollbarHitRect.Contains(point);
        SetScrollbarHovered(overScrollbar);
        UpdateHoveredIndex(overScrollbar ? -1 : IndexAtPoint(point));
    }

    public override void MouseExited(NSEvent theEvent)
    {
        if (_hoveredIndex == -1 && !_scrollbarHovered)
            return;

        _hoveredIndex = -1;
        SetScrollbarHovered(false);
    }

    public override void MouseDown(NSEvent theEvent)
    {
        CGPoint point = ConvertPointFromView(theEvent.LocationInWindow, null);
        if (IsScrollbarVisible && ScrollbarHitRect.Contains(point))
        {
            BeginScrollbarDrag(point);
            return;
        }

        int index = IndexAtPoint(point);
        if (index < 0 || index >= _rows.Count)
            return;

        LibraryListRow row = _rows[index];
        if (row.Kind != LibraryListRowKind.Track)
            return;

        FocusSelection();

        if ((theEvent.ModifierFlags & NSEventModifierMask.ControlKeyMask) != 0)
        {
            SelectIndex(index);
            ContextMenuRequested?.Invoke(row, point, this);
            return;
        }

        if (row.Action != LibraryRowAction.None && ActionRectFor(RowRect(index)).Contains(point))
        {
            SelectIndex(index);
            RowActionRequested?.Invoke(index, point);
            return;
        }

        SelectIndex(index);
        if (theEvent.ClickCount >= 2)
            RowActivated?.Invoke(index);
    }

    public override void RightMouseDown(NSEvent theEvent)
    {
        CGPoint point = ConvertPointFromView(theEvent.LocationInWindow, null);
        int index = IndexAtPoint(point);
        if (index < 0 || index >= _rows.Count)
            return;

        LibraryListRow row = _rows[index];
        if (row.Kind != LibraryListRowKind.Track)
            return;

        FocusSelection();
        SelectIndex(index);
        ContextMenuRequested?.Invoke(row, point, this);
    }

    public override void MouseDragged(NSEvent theEvent)
    {
        if (!_scrollbarDragging)
            return;

        UpdateScrollbarDrag(ConvertPointFromView(theEvent.LocationInWindow, null));
    }

    public override void MouseUp(NSEvent theEvent)
    {
        if (!_scrollbarDragging)
            return;

        UpdateScrollbarDrag(ConvertPointFromView(theEvent.LocationInWindow, null));
        _scrollbarDragging = false;
        NeedsDisplay = true;
    }

    public override void KeyDown(NSEvent theEvent)
    {
        if (HandleShortcutKey(theEvent))
            return;

        base.KeyDown(theEvent);
    }

    public override void ScrollWheel(NSEvent theEvent)
    {
        nfloat maximumOffset = MaximumScrollOffset;
        if (maximumOffset <= 0)
            return;

        nfloat delta = theEvent.HasPreciseScrollingDeltas
            ? theEvent.ScrollingDeltaY
            : theEvent.ScrollingDeltaY * 28;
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
                CGRect rowRect = RowRect(index);
                if ((rowRect.Y + rowRect.Height) < 0 || rowRect.Y > Bounds.Height)
                    continue;

                DrawRow(_rows[index], index, rowRect);
            }
        }
        finally
        {
            context.RestoreState();
        }

        DrawScrollbar();
    }

    private void DrawRow(LibraryListRow row, int index, CGRect rowRect)
    {
        switch (row.Kind)
        {
            case LibraryListRowKind.Section:
                LibraryDraw.DrawText(
                    row.Title.ToUpperInvariant(),
                    new CGRect(rowRect.X + 10, rowRect.Y, rowRect.Width - 20, rowRect.Height),
                    AppFonts.ListSection,
                    AppColors.TextDisabled);
                break;

            case LibraryListRowKind.Message:
                DrawMessage(row, rowRect);
                break;

            case LibraryListRowKind.Track:
                DrawTrack(row, index, rowRect);
                break;
        }
    }

    private void DrawMessage(LibraryListRow row, CGRect rowRect)
    {
        nfloat titleHeight = 22;
        nfloat subtitleHeight = 18;
        nfloat spacing = 4;
        nfloat total = titleHeight + spacing + subtitleHeight;
        nfloat top = rowRect.Y + (rowRect.Height - total) / 2;
        if (top < rowRect.Y)
            top = rowRect.Y;
        nfloat contentWidth = LibraryMath.Max(0, LibraryMath.Min(rowRect.Width - 48, 360));
        nfloat contentX = rowRect.X + (rowRect.Width - contentWidth) / 2;

        LibraryDraw.DrawText(
            row.Title,
            new CGRect(contentX, top + spacing + subtitleHeight, contentWidth, titleHeight),
            AppFonts.WindowTitle,
            AppColors.TextSecondary,
            NSTextAlignment.Center);
        LibraryDraw.DrawText(
            row.Subtitle,
            new CGRect(contentX, top, contentWidth, subtitleHeight),
            AppFonts.WindowSubtitle,
            AppColors.TextDisabled,
            NSTextAlignment.Center);
    }

    private void DrawTrack(LibraryListRow row, int index, CGRect rowRect)
    {
        CGRect itemRect = new(
            rowRect.X + SideInset,
            rowRect.Y + 1,
            rowRect.Width - SideInset - RightSideInset,
            rowRect.Height - 2);
        bool hovered = index == _hoveredIndex;
        bool selected = index == _selectedIndex;
        bool hasAction = row.Action != LibraryRowAction.None;

        if (row.IsCurrent)
        {
            LibraryDraw.DrawRoundedRect(
                itemRect,
                RowCornerRadius,
                AppColors.Surface,
                AppColors.Border);
        }
        else if (selected)
        {
            LibraryDraw.DrawRoundedRect(
                itemRect,
                RowCornerRadius,
                AppColors.Surface,
                AppColors.BorderStrong);
        }
        else if (hovered)
        {
            LibraryDraw.DrawRoundedRect(
                itemRect,
                RowCornerRadius,
                AppColors.HoverBackground);
        }

        if (row.IsCurrent)
        {
            LibraryDraw.DrawRoundedRect(
                new CGRect(itemRect.X + 6, itemRect.Y + 10, 2.5f, LibraryMath.Max(0, itemRect.Height - 20)),
                1.25f,
                AppColors.Highlight);
        }

        nfloat itemRight = itemRect.X + itemRect.Width;
        nfloat rightReserve = hasAction ? 34 : 10;
        nfloat cursor = itemRight - rightReserve;

        if (row.QueuePosition > 0)
        {
            nfloat queueX = cursor - QueueBadgeWidth;
            LibraryDraw.DrawText(
                UiText.FormatQueuePosition(row.QueuePosition),
                new CGRect(queueX, itemRect.Y, QueueBadgeWidth, itemRect.Height),
                AppFonts.Time,
                row.IsCurrent || selected ? AppColors.TextPrimary : AppColors.TextSecondary,
                NSTextAlignment.Right);
            cursor = queueX - 6;
        }

        if (!string.IsNullOrEmpty(row.Trailing))
        {
            nfloat trailingX = cursor - DurationWidth;
            LibraryDraw.DrawText(
                row.Trailing,
                new CGRect(trailingX, itemRect.Y, DurationWidth, itemRect.Height),
                AppFonts.Time,
                row.IsCurrent || selected ? AppColors.TextSecondary : AppColors.TextDisabled,
                NSTextAlignment.Right);
            cursor = trailingX - 8;
        }

        int rating = Math.Clamp(row.Rating, 0, 5);
        if (rating > 0)
        {
            nfloat starsWidth = rating * StarSize + (rating - 1) * StarGap;
            nfloat starsX = cursor - starsWidth;
            DrawStars(starsX, itemRect.Y + itemRect.Height / 2, rating, row.IsCurrent || selected);
            cursor = starsX - 8;
        }

        nfloat titleX = itemRect.X + 16;
        nfloat titleWidth = LibraryMath.Max(0, cursor - titleX);
        DrawTwoLineText(
            row,
            new CGRect(titleX, itemRect.Y, titleWidth, itemRect.Height),
            row.IsCurrent || selected);

        if (!hasAction)
            return;

        CGRect actionRect = ActionRectFor(rowRect);
        if (hovered || selected)
        {
            LibraryDraw.DrawCircle(
                actionRect,
                AppColors.SurfaceHover,
                AppColors.BorderStrong);
        }

        bool removeAction = row.Action == LibraryRowAction.RemoveFromPlaylist;
        LibraryDraw.DrawSymbol(
            removeAction ? AppSymbols.Close : AppSymbols.Plus,
            actionRect,
            removeAction ? 9 : 10,
            hovered || selected ? AppColors.TextPrimary : AppColors.TextDisabled);
    }

    private static void DrawStars(nfloat x, nfloat centerY, int rating, bool emphasized)
    {
        NSColor color = emphasized ? AppColors.TextPrimary : AppColors.TextSecondary;
        for (int index = 0; index < rating; index++)
        {
            nfloat starX = x + index * (StarSize + StarGap);
            LibraryDraw.DrawSymbol(
                AppSymbols.StarFill,
                new CGRect(starX, centerY - StarSize / 2, StarSize, StarSize),
                StarSize,
                color);
        }
    }

    private static void DrawTwoLineText(
        LibraryListRow row,
        CGRect contentRect,
        bool emphasized)
    {
        bool hasSubtitle = !string.IsNullOrEmpty(row.Subtitle);
        nfloat titleHeight = 18;
        nfloat subtitleHeight = 14;
        nfloat spacing = 2;
        NSColor titleColor = emphasized ? AppColors.TextPrimary : AppColors.TextSecondary;
        NSColor subtitleColor = emphasized ? AppColors.TextSecondary : AppColors.TextDisabled;

        if (!hasSubtitle)
        {
            LibraryDraw.DrawText(
                row.Title,
                new CGRect(contentRect.X, contentRect.Y, contentRect.Width, contentRect.Height),
                AppFonts.ListTitle,
                titleColor);
            return;
        }

        nfloat total = titleHeight + spacing + subtitleHeight;
        nfloat subtitleY = contentRect.Y + (contentRect.Height - total) / 2;
        nfloat titleY = subtitleY + subtitleHeight + spacing;
        LibraryDraw.DrawText(
            row.Title,
            new CGRect(contentRect.X, titleY, contentRect.Width, titleHeight),
            AppFonts.ListTitle,
            titleColor);
        LibraryDraw.DrawText(
            row.Subtitle,
            new CGRect(contentRect.X, subtitleY, contentRect.Width, subtitleHeight),
            AppFonts.ListSubtitle,
            subtitleColor);
    }

    private void SelectIndex(int index)
    {
        if (index < 0 || index >= _rows.Count)
            return;

        LibraryListRow row = _rows[index];
        _selectedIndex = index;
        _selectedTrackPath = row.TrackPath;
        NeedsDisplay = true;
    }

    private void ResolveSelection()
    {
        if (_selectedTrackPath is null)
        {
            _selectedIndex = -1;
            return;
        }

        _selectedIndex = -1;
        for (int index = 0; index < _rows.Count; index++)
        {
            if (_rows[index].Kind == LibraryListRowKind.Track
                && string.Equals(_rows[index].TrackPath, _selectedTrackPath, StringComparison.Ordinal))
            {
                _selectedIndex = index;
                return;
            }
        }

        _selectedTrackPath = null;
    }

    private CGRect RowRect(int index)
    {
        nfloat height = _rowHeights[index];
        nfloat y = Bounds.Height - (_rowTops[index] - _scrollOffset) - height;
        return new CGRect(0, y, Bounds.Width, height);
    }

    private CGRect ActionRectFor(CGRect rowRect)
    {
        return new CGRect(
            (rowRect.X + rowRect.Width) - RightSideInset - ActionButtonSize - 4,
            rowRect.Y + (rowRect.Height - ActionButtonSize) / 2,
            ActionButtonSize,
            ActionButtonSize);
    }

    private bool IsScrollbarVisible => MaximumScrollOffset > 0;

    private CGRect ScrollbarTrackRect => new(
        Bounds.Width - ScrollbarInset - ScrollbarWidth,
        ScrollbarInset,
        ScrollbarWidth,
        LibraryMath.Max(0, Bounds.Height - ScrollbarInset * 2));

    private CGRect ScrollbarHitRect =>
        new(Bounds.Width - ScrollbarHitWidth, 0, ScrollbarHitWidth, Bounds.Height);

    private CGRect ScrollbarThumbRect
    {
        get
        {
            nfloat trackHeight = ScrollbarTrackRect.Height;
            nfloat maximumOffset = MaximumScrollOffset;
            if (maximumOffset <= 0 || trackHeight <= 0 || _contentHeight <= 0)
                return CGRect.Empty;

            nfloat visibleFraction = LibraryMath.Clamp(Bounds.Height / _contentHeight, 0, 1);
            nfloat thumbHeight = LibraryMath.Clamp(
                trackHeight * visibleFraction,
                ScrollbarMinThumbHeight,
                trackHeight);
            nfloat travel = trackHeight - thumbHeight;
            nfloat progress = LibraryMath.Clamp(_scrollOffset / maximumOffset, 0, 1);
            nfloat thumbY = Bounds.Height - ScrollbarInset - thumbHeight - progress * travel;
            return new CGRect(
                ScrollbarTrackRect.X,
                thumbY,
                ScrollbarWidth,
                thumbHeight);
        }
    }

    private void DrawScrollbar()
    {
        if (!IsScrollbarVisible)
            return;

        LibraryDraw.DrawRoundedRect(
            ScrollbarTrackRect,
            ScrollbarWidth / 2,
            AppColors.ScrollbarTrack);
        LibraryDraw.DrawRoundedRect(
            ScrollbarThumbRect,
            ScrollbarWidth / 2,
            _scrollbarDragging || _scrollbarHovered
                ? AppColors.ScrollbarThumbHover
                : AppColors.ScrollbarThumb);
    }

    private void SetScrollbarHovered(bool hovered)
    {
        if (_scrollbarHovered == hovered)
            return;

        _scrollbarHovered = hovered;
        NeedsDisplay = true;
    }

    private void BeginScrollbarDrag(CGPoint point)
    {
        if (!IsScrollbarVisible)
            return;

        CGRect thumbRect = ScrollbarThumbRect;
        _scrollbarDragging = true;
        if (thumbRect.Contains(point))
        {
            _scrollbarDragOffset = point.Y - thumbRect.Y;
        }
        else
        {
            _scrollbarDragOffset = thumbRect.Height / 2;
            UpdateScrollbarDrag(point);
        }

        NeedsDisplay = true;
    }

    private void UpdateScrollbarDrag(CGPoint point)
    {
        if (!_scrollbarDragging)
            return;

        nfloat maximumOffset = MaximumScrollOffset;
        nfloat thumbHeight = ScrollbarThumbRect.Height;
        nfloat travel = ScrollbarTrackRect.Height - thumbHeight;
        if (maximumOffset <= 0 || travel <= 0)
            return;

        nfloat thumbBottomLimit = Bounds.Height - ScrollbarInset - thumbHeight;
        nfloat thumbTopLimit = ScrollbarInset;
        nfloat thumbY = LibraryMath.Clamp(
            point.Y - _scrollbarDragOffset,
            thumbTopLimit,
            thumbBottomLimit);
        nfloat progress = (thumbBottomLimit - thumbY) / travel;
        _scrollOffset = progress * maximumOffset;
        _hoveredIndex = -1;
        NeedsDisplay = true;
    }

    private void RecalculateLayout()
    {
        _rowTops.Clear();
        _rowHeights.Clear();

        nfloat top = TopPadding;
        foreach (LibraryListRow row in _rows)
        {
            nfloat height = row.Kind switch
            {
                LibraryListRowKind.Section => 26,
                LibraryListRowKind.Message => 96,
                _ => string.IsNullOrEmpty(row.Subtitle) ? 36 : 46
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
}
