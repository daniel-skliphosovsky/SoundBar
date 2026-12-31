using SoundBar.Presentation.Library;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(PlayerSettingsView))]
internal sealed class PlayerSettingsView : NSView
{
    private const ushort EscapeKeyCode = 53;
    private static readonly nfloat SidePadding = 16;
    private static readonly nfloat PanelRadius = 12;
    private static readonly nfloat RowCornerRadius = 6;
    private static readonly nfloat TitleTop = 12;
    private static readonly nfloat TitleHeight = 18;
    private static readonly nfloat DisplayLabelTop = 40;
    private static readonly nfloat LabelHeight = 14;
    private static readonly nfloat DisplayRowTop = 58;
    private static readonly nfloat DisplayRowHeight = 27;
    private static readonly nfloat DisplayRowSpacing = 2;
    private static readonly nfloat AppearanceLabelTop = 184;
    private static readonly nfloat WinterRowTop = 202;
    private static readonly nfloat WinterRowHeight = 28;
    private static readonly nfloat QueueLabelTop = 242;
    private static readonly nfloat HotkeyRowTop = 260;
    private static readonly nfloat HotkeyRowHeight = 32;
    private static readonly nfloat HotkeyRowSpacing = 4;
    private static readonly nfloat HintTop = 338;
    private static readonly nfloat HintHeight = 12;
    private static readonly nfloat CheckboxSize = 14;
    private static readonly nfloat KeyBadgeWidth = 112;
    private static readonly nfloat KeyBadgeHeight = 24;
    private static readonly nfloat KeyBadgeRadius = 6;

    private readonly HotkeySettings _hotkeys;
    private readonly WinterModeSettings _winterMode;
    private readonly (string Title, Func<bool> IsChecked, Action<bool> SetChecked)[] _displayOptions;
    private NSTrackingArea? _trackingArea;
    private int _hoveredIndex = -1;
    private HotkeyAction? _capturingAction;

    public PlayerSettingsView(
        LibraryDisplaySettings displaySettings,
        WinterModeSettings winterMode,
        HotkeySettings hotkeys)
        : base(CGRect.Empty)
    {
        _winterMode = winterMode;
        _hotkeys = hotkeys;
        _displayOptions = new (string, Func<bool>, Action<bool>)[]
        {
            (UiText.ShowArtist, () => displaySettings.ShowArtist, displaySettings.SetShowArtist),
            (UiText.ShowAlbum, () => displaySettings.ShowAlbum, displaySettings.SetShowAlbum),
            (UiText.ShowDuration, () => displaySettings.ShowDuration, displaySettings.SetShowDuration),
            (UiText.ShowFolder, () => displaySettings.ShowFolder, displaySettings.SetShowFolder)
        };
    }

    public event Action? CloseRequested;

    public override bool AcceptsFirstResponder() => true;

    public void ResetCapture()
    {
        _capturingAction = null;
        _hoveredIndex = -1;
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
        CGPoint point = ConvertPointFromView(theEvent.LocationInWindow, null);

        for (int index = 0; index < _displayOptions.Length; index++)
        {
            if (!DisplayRowRect(index).Contains(point))
                continue;

            _displayOptions[index].SetChecked(!_displayOptions[index].IsChecked());
            NeedsDisplay = true;
            return;
        }

        if (WinterRowRect.Contains(point))
        {
            _winterMode.Toggle();
            NeedsDisplay = true;
            return;
        }

        for (int index = 0; index < 2; index++)
        {
            if (!HotkeyRowRect(index).Contains(point))
                continue;

            HotkeyAction action = ActionForRow(index);
            _capturingAction = _capturingAction == action ? null : action;
            Window?.MakeFirstResponder(this);
            NeedsDisplay = true;
            return;
        }

        _capturingAction = null;
        NeedsDisplay = true;
    }

    public override void KeyDown(NSEvent theEvent)
    {
        if (_capturingAction is HotkeyAction action)
        {
            if (theEvent.KeyCode == EscapeKeyCode)
            {
                _capturingAction = null;
                NeedsDisplay = true;
                return;
            }

            if (HotkeyGesture.TryFromEvent(theEvent, out HotkeyGesture gesture))
            {
                _hotkeys.Rebind(action, gesture);
                _capturingAction = null;
                NeedsDisplay = true;
            }

            return;
        }

        if (theEvent.KeyCode == EscapeKeyCode)
        {
            CloseRequested?.Invoke();
            return;
        }

        base.KeyDown(theEvent);
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect panelRect = new(1, 1, Bounds.Width - 2, Bounds.Height - 2);
        LibraryDraw.DrawRoundedRect(
            panelRect,
            PanelRadius,
            AppColors.WinterMode ? AppColors.Color(12, 29, 46) : AppColors.Color(24, 24, 27),
            AppColors.BorderStrong);

        LibraryDraw.DrawText(
            UiText.Settings,
            RectFromTop(TitleTop, TitleHeight, SidePadding + 2),
            AppFonts.SettingsTitle,
            AppColors.TextPrimary);
        LibraryDraw.DrawText(
            UiText.DisplaySectionTitle,
            RectFromTop(DisplayLabelTop, LabelHeight, SidePadding + 2),
            AppFonts.SettingsSubtitle,
            AppColors.TextSecondary);
        LibraryDraw.DrawText(
            UiText.AppearanceSectionTitle,
            RectFromTop(AppearanceLabelTop, LabelHeight, SidePadding + 2),
            AppFonts.SettingsSubtitle,
            AppColors.TextSecondary);
        LibraryDraw.DrawText(
            UiText.QueueShortcutsTitle,
            RectFromTop(QueueLabelTop, LabelHeight, SidePadding + 2),
            AppFonts.SettingsSubtitle,
            AppColors.TextSecondary);
        LibraryDraw.DrawText(
            UiText.HotkeySettingsHint,
            RectFromTop(HintTop, HintHeight, SidePadding + 2),
            AppFonts.SettingsSubtitle,
            AppColors.TextDisabled);

        DrawDisplayOptions();
        DrawWinterOption();
        DrawHotkeyShortcuts();
    }

    private void DrawDisplayOptions()
    {
        for (int index = 0; index < _displayOptions.Length; index++)
        {
            DrawCheckboxRow(
                DisplayRowRect(index),
                _displayOptions[index].Title,
                _displayOptions[index].IsChecked(),
                _hoveredIndex == index);
        }
    }

    private void DrawWinterOption()
    {
        DrawCheckboxRow(
            WinterRowRect,
            UiText.WinterMode,
            _winterMode.IsEnabled,
            _hoveredIndex == _displayOptions.Length);
    }

    private static void DrawCheckboxRow(
        CGRect rowRect,
        string title,
        bool isChecked,
        bool hovered)
    {
        if (hovered)
        {
            LibraryDraw.DrawRoundedRect(
                rowRect,
                RowCornerRadius,
                AppColors.HoverBackground);
        }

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
                AppColors.Highlight,
                AppColors.Highlight);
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
            title,
            new CGRect(
                rowRect.X + 34,
                rowRect.Y,
                rowRect.Width - 44,
                rowRect.Height),
            AppFonts.SettingsItem,
            isChecked || hovered ? AppColors.TextPrimary : AppColors.TextSecondary);
    }

    private void DrawHotkeyShortcuts()
    {
        for (int index = 0; index < 2; index++)
        {
            HotkeyAction action = ActionForRow(index);
            CGRect rowRect = HotkeyRowRect(index);
            bool hovered = _hoveredIndex == _displayOptions.Length + 1 + index;
            bool capturing = _capturingAction == action;
            if (hovered || capturing)
            {
                LibraryDraw.DrawRoundedRect(
                    rowRect,
                    RowCornerRadius,
                    capturing ? AppColors.Surface : AppColors.HoverBackground,
                    capturing ? AppColors.BorderStrong : null);
            }

            string label = action == HotkeyAction.InsertIntoQueue
                ? UiText.InsertIntoQueue
                : UiText.RemoveFromQueue;
            LibraryDraw.DrawText(
                label,
                new CGRect(
                    rowRect.X + 10,
                    rowRect.Y,
                    rowRect.Width - KeyBadgeWidth - 30,
                    rowRect.Height),
                AppFonts.SettingsItem,
                hovered || capturing ? AppColors.TextPrimary : AppColors.TextSecondary);

            CGRect badgeRect = new(
                rowRect.X + rowRect.Width - 8 - KeyBadgeWidth,
                rowRect.Y + (rowRect.Height - KeyBadgeHeight) / 2,
                KeyBadgeWidth,
                KeyBadgeHeight);
            LibraryDraw.DrawRoundedRect(
                badgeRect,
                KeyBadgeRadius,
                capturing ? AppColors.SurfaceHover : AppColors.White(0.06f),
                capturing
                    ? AppColors.Highlight
                    : hovered
                        ? AppColors.BorderStrong
                        : AppColors.Border);

            HotkeyGesture gesture = action == HotkeyAction.InsertIntoQueue
                ? _hotkeys.InsertIntoQueue
                : _hotkeys.RemoveFromQueue;
            LibraryDraw.DrawText(
                capturing ? UiText.HotkeyCapturePrompt : gesture.Text,
                badgeRect,
                AppFonts.SettingsSubtitle,
                capturing ? AppColors.TextPrimary : AppColors.TextSecondary,
                NSTextAlignment.Center);
        }
    }

    private CGRect DisplayRowRect(int index)
    {
        nfloat top = DisplayRowTop + index * (DisplayRowHeight + DisplayRowSpacing);
        return RectFromTop(top, DisplayRowHeight, SidePadding);
    }

    private CGRect WinterRowRect => RectFromTop(WinterRowTop, WinterRowHeight, SidePadding);

    private CGRect HotkeyRowRect(int index)
    {
        nfloat top = HotkeyRowTop + index * (HotkeyRowHeight + HotkeyRowSpacing);
        return RectFromTop(top, HotkeyRowHeight, SidePadding);
    }

    private CGRect RectFromTop(nfloat top, nfloat height, nfloat x) =>
        new(
            x,
            Bounds.Height - top - height,
            Bounds.Width - SidePadding * 2,
            height);

    private int IndexAtPoint(CGPoint point)
    {
        for (int index = 0; index < _displayOptions.Length; index++)
        {
            if (DisplayRowRect(index).Contains(point))
                return index;
        }

        if (WinterRowRect.Contains(point))
            return _displayOptions.Length;

        for (int index = 0; index < 2; index++)
        {
            if (HotkeyRowRect(index).Contains(point))
                return _displayOptions.Length + 1 + index;
        }

        return -1;
    }

    private static HotkeyAction ActionForRow(int index) =>
        index == 0
            ? HotkeyAction.InsertIntoQueue
            : HotkeyAction.RemoveFromQueue;
}
