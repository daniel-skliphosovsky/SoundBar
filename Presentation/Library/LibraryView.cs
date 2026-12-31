using SoundBar.Domain.Library;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Player;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

[Register(nameof(LibraryView))]
internal sealed class LibraryView : NSView
{
    public const int PanelWidth = 680;
    public const int PanelHeight = 520;

    private static readonly nfloat SidebarWidth = 196;
    private static readonly nfloat SidebarHeaderHeight = 50;
    private static readonly nfloat SidebarFooterHeight = 40;
    private static readonly nfloat MainHeaderHeight = 68;
    private static readonly nfloat MainMargin = 20;
    private static readonly nfloat ActionButtonSize = 28;
    private static readonly nfloat ActionButtonSpacing = 4;
    private static readonly nfloat AddTracksButtonWidth = 104;
    private static readonly nfloat AddTracksButtonHeight = 28;
    private static readonly nfloat CloseButtonSize = 22;

    private readonly LibraryDisplaySettings _displaySettings;
    private readonly LibrarySidebarView _sidebarView;
    private readonly LibraryListView _listView;
    private readonly LibrarySettingsPopover _settingsPopover;
    private readonly NSTextField _titleLabel;
    private readonly NSTextField _subtitleLabel;
    private readonly PlayerButton _settingsButton;
    private readonly PlayerButton _closeButton;
    private readonly LibraryTextButton _addTracksButton;
    private readonly PlayerButton _renameButton;
    private readonly PlayerButton _deleteButton;

    private LibraryState _state = LibraryState.Empty;
    private LibraryCollection _selection = LibraryCollection.AllTracks;
    private LibraryListRow[] _activeRows = Array.Empty<LibraryListRow>();
    private LibraryTrack[] _queue = Array.Empty<LibraryTrack>();
    private string? _currentTrackPath;
    private bool _detached;

    public LibraryView(
        LibraryDisplaySettings displaySettings,
        HotkeySettings hotkeys)
        : base(new CGRect(0, 0, PanelWidth, PanelHeight))
    {
        _displaySettings = displaySettings;
        _displaySettings.Changed += OnDisplaySettingsChanged;

        _sidebarView = new LibrarySidebarView(CGRect.Empty);
        _sidebarView.SelectionChanged += OnSidebarSelectionChanged;
        _sidebarView.ActionRequested += OnSidebarActionRequested;

        _listView = new LibraryListView(CGRect.Empty, hotkeys);
        _listView.RowActivated += OnRowActivated;
        _listView.RowActionRequested += OnRowActionRequested;

        _titleLabel = LabelFactory.Create(
            UiText.AllTracks,
            AppFonts.WindowTitle,
            AppColors.TextPrimary,
            NSTextAlignment.Left);
        _subtitleLabel = LabelFactory.Create(
            string.Empty,
            AppFonts.WindowSubtitle,
            AppColors.TextSecondary,
            NSTextAlignment.Left);

        _settingsButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.Settings,
            15,
            UiText.Settings,
            new CGSize(26, 26));
        _settingsButton.Pressed += ToggleSettings;

        _closeButton = new PlayerButton(
            PlayerButtonStyle.FilledCircle,
            AppSymbols.Close,
            9,
            UiText.Close,
            new CGSize(CloseButtonSize, CloseButtonSize));
        _closeButton.Pressed += () => CloseRequested?.Invoke();

        _addTracksButton = new LibraryTextButton(
            AppSymbols.Plus,
            UiText.AddTracks,
            UiText.AddTracks,
            new CGSize(AddTracksButtonWidth, AddTracksButtonHeight));
        _addTracksButton.Pressed += OnAddTracksRequested;

        _renameButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.Edit,
            13,
            UiText.RenamePlaylist,
            new CGSize(ActionButtonSize, ActionButtonSize));
        _renameButton.Pressed += OnRenamePlaylistRequested;

        _deleteButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.Trash,
            13,
            UiText.DeletePlaylist,
            new CGSize(ActionButtonSize, ActionButtonSize));
        _deleteButton.Pressed += OnDeleteRequested;

        AddSubview(_sidebarView);
        AddSubview(_titleLabel);
        AddSubview(_subtitleLabel);
        AddSubview(_settingsButton);
        AddSubview(_closeButton);
        AddSubview(_addTracksButton);
        AddSubview(_renameButton);
        AddSubview(_deleteButton);
        AddSubview(_listView);

        _settingsPopover = new LibrarySettingsPopover(displaySettings);
        UpdateHeaderAndActions();
    }

    public event Action? CloseRequested;

    public event Action? AddFolderRequested;

    public event Action? NewPlaylistRequested;

    public event Action<string>? RenamePlaylistRequested;

    public event Action<string>? DeletePlaylistRequested;

    public event Action<string>? RemoveFolderRequested;

    public event Action<string>? AddTracksRequested;

    public event Action<string, CGPoint, NSView>? AddToPlaylistMenuRequested;

    public event Action<string, string>? RemoveTrackFromPlaylistRequested;

    public event Action<IReadOnlyList<LibraryTrack>, int>? PlayTracksRequested;

    public override bool AcceptsFirstResponder() => true;

    public void ApplyLibraryState(LibraryState state)
    {
        _state = state;
        bool selectionValid = LibraryPlaylistCatalog.Find(state, _selection) is not null;
        if (!selectionValid)
            _selection = LibraryCollection.AllTracks;

        _sidebarView.Apply(_state, _selection);
        RebuildContent(resetScroll: !selectionValid, updateSidebar: false);
    }

    public void ApplyPlaybackState(PlaybackState state)
    {
        string? trackPath = state.Track?.FilePath;
        if (string.Equals(_currentTrackPath, trackPath, StringComparison.Ordinal))
            return;

        _currentTrackPath = trackPath;
        RebuildContent(resetScroll: false, updateSidebar: false);
    }

    public void SelectCollection(LibraryCollection collection)
    {
        if (_selection == collection)
            return;

        _selection = collection;
        _sidebarView.Apply(_state, _selection);
        RebuildContent(resetScroll: true, updateSidebar: false);
    }

    public void FocusContent() => Window?.MakeFirstResponder(this);

    public void ClosePopovers() => _settingsPopover.Close();

    public void Detach()
    {
        if (_detached)
            return;

        _detached = true;
        _displaySettings.Changed -= OnDisplaySettingsChanged;
        _sidebarView.SelectionChanged -= OnSidebarSelectionChanged;
        _sidebarView.ActionRequested -= OnSidebarActionRequested;
        _listView.RowActivated -= OnRowActivated;
        _listView.RowActionRequested -= OnRowActionRequested;
        _addTracksButton.Pressed -= OnAddTracksRequested;
        _settingsPopover.Dispose();
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        AppColors.White(0.025f).SetFill();
        NSGraphics.RectFill(new CGRect(0, 0, SidebarWidth, Bounds.Height));

        AppColors.Border.SetFill();
        NSGraphics.RectFill(new CGRect(SidebarWidth - 1, 0, 1, Bounds.Height));
        NSGraphics.RectFill(new CGRect(0, Bounds.Height - SidebarHeaderHeight, SidebarWidth, 1));
        NSGraphics.RectFill(new CGRect(0, SidebarFooterHeight, SidebarWidth, 1));
        NSGraphics.RectFill(new CGRect(
            SidebarWidth,
            Bounds.Height - MainHeaderHeight,
            Bounds.Width - SidebarWidth,
            1));

        LibraryDraw.DrawText(
            UiText.Library,
            new CGRect(16, Bounds.Height - SidebarHeaderHeight, 120, SidebarHeaderHeight),
            AppFonts.SettingsTitle,
            AppColors.TextSecondary);
    }

    public override void Layout()
    {
        base.Layout();

        nfloat width = Bounds.Width;
        nfloat height = Bounds.Height;

        _sidebarView.Frame = new CGRect(
            0,
            SidebarFooterHeight,
            SidebarWidth,
            height - SidebarHeaderHeight - SidebarFooterHeight);

        nfloat headerCenterY = height - SidebarHeaderHeight / 2;
        _closeButton.Frame = new CGRect(
            SidebarWidth - 14 - CloseButtonSize,
            headerCenterY - CloseButtonSize / 2,
            CloseButtonSize,
            CloseButtonSize);

        _settingsButton.Frame = new CGRect(
            12,
            (SidebarFooterHeight - 26) / 2,
            26,
            26);

        nfloat contentX = SidebarWidth + 22;
        nfloat titleX = contentX;
        nfloat actionRight = width - MainMargin;
        nfloat actionY = height - 48;

        _deleteButton.Frame = new CGRect(
            actionRight - ActionButtonSize,
            actionY,
            ActionButtonSize,
            ActionButtonSize);
        _renameButton.Frame = new CGRect(
            actionRight - ActionButtonSize * 2 - ActionButtonSpacing,
            actionY,
            ActionButtonSize,
            ActionButtonSize);
        _addTracksButton.Frame = new CGRect(
            actionRight - ActionButtonSize * 2 - ActionButtonSpacing - 8 - AddTracksButtonWidth,
            height - 47,
            AddTracksButtonWidth,
            AddTracksButtonHeight);

        nfloat actionsLeft = actionRight;
        if (!_deleteButton.Hidden)
            actionsLeft -= ActionButtonSize;
        if (!_renameButton.Hidden)
            actionsLeft -= ActionButtonSpacing + ActionButtonSize;
        if (!_addTracksButton.Hidden)
            actionsLeft -= 8 + AddTracksButtonWidth;

        nfloat titleWidth = LibraryMath.Max(0, actionsLeft - 12 - titleX);
        _titleLabel.Frame = new CGRect(titleX, height - 46, titleWidth, 22);
        _subtitleLabel.Frame = new CGRect(titleX, height - 63, titleWidth, 14);
        _listView.Frame = new CGRect(
            SidebarWidth + 10,
            8,
            width - SidebarWidth - 20,
            height - MainHeaderHeight - 14);
    }

    private void ToggleSettings()
    {
        if (_detached)
            return;

        _settingsPopover.Show(_settingsButton);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (_detached)
            return;

        RebuildContent(resetScroll: false, updateSidebar: false);
    }

    private void OnSidebarSelectionChanged(LibraryCollection collection)
    {
        _selection = collection;
        RebuildContent(resetScroll: true, updateSidebar: false);
    }

    private void OnSidebarActionRequested(string actionKey)
    {
        if (actionKey == LibrarySidebarActions.NewPlaylist)
            NewPlaylistRequested?.Invoke();
        else if (actionKey == LibrarySidebarActions.AddFolder)
            AddFolderRequested?.Invoke();
    }

    private void OnAddTracksRequested()
    {
        if (_selection.Kind == LibraryCollectionKind.Playlist && _selection.Id is string playlistId)
            AddTracksRequested?.Invoke(playlistId);
    }

    private void OnRenamePlaylistRequested()
    {
        if (_selection.Kind == LibraryCollectionKind.Playlist && _selection.Id is string playlistId)
            RenamePlaylistRequested?.Invoke(playlistId);
    }

    private void OnDeleteRequested()
    {
        if (_selection.Id is not string id)
            return;

        if (_selection.Kind == LibraryCollectionKind.Playlist)
            DeletePlaylistRequested?.Invoke(id);
        else if (_selection.Kind == LibraryCollectionKind.Folder)
            RemoveFolderRequested?.Invoke(id);
    }

    private void OnRowActivated(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _activeRows.Length)
            return;

        LibraryListRow row = _activeRows[rowIndex];
        if (row.Kind != LibraryListRowKind.Track
            || row.TrackIndex < 0
            || row.TrackIndex >= _queue.Length)
        {
            return;
        }

        PlayTracksRequested?.Invoke(_queue, row.TrackIndex);
    }

    private void OnRowActionRequested(int rowIndex, CGPoint point)
    {
        if (rowIndex < 0 || rowIndex >= _activeRows.Length)
            return;

        LibraryListRow row = _activeRows[rowIndex];
        if (row.Kind != LibraryListRowKind.Track || row.TrackPath is null)
            return;

        if (row.Action == LibraryRowAction.RemoveFromPlaylist
            && _selection.Kind == LibraryCollectionKind.Playlist
            && _selection.Id is string playlistId)
        {
            RemoveTrackFromPlaylistRequested?.Invoke(playlistId, row.TrackPath);
            return;
        }

        if (row.Action == LibraryRowAction.AddToPlaylist)
            AddToPlaylistMenuRequested?.Invoke(row.TrackPath, point, _listView);
    }

    private void RebuildContent(bool resetScroll, bool updateSidebar)
    {
        if (updateSidebar)
            _sidebarView.Apply(_state, _selection);

        LibraryPlaylistEntry? entry = LibraryPlaylistCatalog.Find(_state, _selection);
        if (entry is null)
        {
            _selection = LibraryCollection.AllTracks;
            entry = LibraryPlaylistCatalog.Find(_state, _selection);
        }

        LibraryRowAction action = _selection.Kind == LibraryCollectionKind.Playlist
            ? LibraryRowAction.RemoveFromPlaylist
            : LibraryRowAction.AddToPlaylist;
        LibraryPlaylistContent content = LibraryPlaylistContentBuilder.Build(
            _state,
            _selection,
            action,
            _displaySettings,
            _currentTrackPath);

        List<LibraryListRow> rows = new(content.Rows);
        if (content.Queue.Count == 0)
            AddEmptyMessage(rows);

        _queue = content.Queue.ToArray();
        _activeRows = rows.ToArray();
        _listView.ApplyRows(_activeRows, resetScroll);
        UpdateHeader(entry, content.Queue.Count);
        UpdateHeaderAndActions();
        NeedsLayout = true;
    }

    private void UpdateHeader(LibraryPlaylistEntry? entry, int trackCount)
    {
        string title = entry?.Name ?? UiText.AllTracks;
        string subtitle = _selection.Kind == LibraryCollectionKind.Folder
            ? BuildFolderSubtitle(trackCount)
            : UiText.FormatCollectionSubtitle(trackCount, _state.IsLoading);
        LabelFactory.SetText(_titleLabel, title);
        LabelFactory.SetText(_subtitleLabel, subtitle);
    }

    private string BuildFolderSubtitle(int trackCount)
    {
        FolderSource? folder = _state.Folders.FirstOrDefault(item =>
            item.Id == _selection.Id);
        if (folder is null)
            return UiText.FormatCollectionSubtitle(trackCount, _state.IsLoading);

        string prefix = LibraryPlaylistCatalog.BuildFolderPrefix(folder.Path);
        int albumCount = _state.Tracks
            .Where(track => track.FilePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(track => track.Album?.Trim())
            .Where(album => !string.IsNullOrWhiteSpace(album))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return UiText.FormatFolderPlaylistSubtitle(trackCount, albumCount, _state.IsLoading);
    }

    private void AddEmptyMessage(List<LibraryListRow> rows)
    {
        string title;
        string subtitle;
        switch (_selection.Kind)
        {
            case LibraryCollectionKind.Folder:
                title = _state.IsLoading ? UiText.ScanningTitle : UiText.EmptyFolderTitle;
                subtitle = _state.IsLoading ? UiText.ScanningSubtitle : UiText.EmptyFolderSubtitle;
                break;

            case LibraryCollectionKind.Playlist:
                title = UiText.EmptyPlaylistTitle;
                subtitle = UiText.EmptyPlaylistSubtitle;
                break;

            default:
                title = _state.IsLoading ? UiText.ScanningTitle : UiText.EmptyLibraryTitle;
                subtitle = _state.IsLoading ? UiText.ScanningSubtitle : UiText.EmptyLibrarySubtitle;
                break;
        }

        rows.Add(new LibraryListRow
        {
            Kind = LibraryListRowKind.Message,
            Title = title,
            Subtitle = subtitle
        });
    }

    private void UpdateHeaderAndActions()
    {
        bool isCustomPlaylist = _selection.Kind == LibraryCollectionKind.Playlist;
        bool isFolderPlaylist = _selection.Kind == LibraryCollectionKind.Folder;
        bool canDelete = isCustomPlaylist || isFolderPlaylist;

        _addTracksButton.Hidden = !isCustomPlaylist;
        _renameButton.Hidden = !isCustomPlaylist;
        _deleteButton.Hidden = !canDelete;

        string deleteLabel = isFolderPlaylist
            ? UiText.RemoveFolder
            : UiText.DeletePlaylist;
        _deleteButton.ToolTip = deleteLabel;
        ((NSView)_deleteButton).AccessibilityLabel = deleteLabel;
    }
}
