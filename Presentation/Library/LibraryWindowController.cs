using SoundBar.Application.Library;
using SoundBar.Domain.Library;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Services;
using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.Library;

internal sealed class LibraryWindowController : IDisposable
{
    private const int PanelWidth = LibraryView.PanelWidth;
    private const int PanelHeight = LibraryView.PanelHeight;
    private static readonly nfloat PanelCornerRadius = 14;
    private static readonly nfloat ScreenMargin = 12;

    private readonly LibraryService _libraryService;
    private readonly AudioFilePicker _filePicker = new();
    private readonly NSWindow _window;
    private readonly NSVisualEffectView _effectView;
    private readonly LibraryView _view;
    private bool _hasPositioned;
    private bool _disposed;

    public LibraryWindowController(LibraryService libraryService)
    {
        _libraryService = libraryService;
        _view = new LibraryView();
        _view.CloseRequested += Close;
        _view.AddFolderRequested += OnAddFolderRequested;
        _view.NewPlaylistRequested += OnNewPlaylistRequested;
        _view.RenamePlaylistRequested += OnRenamePlaylistRequested;
        _view.DeletePlaylistRequested += OnDeletePlaylistRequested;
        _view.RemoveFolderRequested += OnRemoveFolderRequested;
        _view.AddTracksRequested += OnAddTracksRequested;
        _view.AddToPlaylistMenuRequested += OnAddToPlaylistMenuRequested;
        _view.RemoveTrackFromPlaylistRequested += OnRemoveTrackFromPlaylistRequested;
        _view.PlayTracksRequested += OnPlayTracksRequested;

        _effectView = new NSVisualEffectView
        {
            Frame = new CGRect(0, 0, PanelWidth, PanelHeight),
            Material = NSVisualEffectMaterial.Popover,
            BlendingMode = NSVisualEffectBlendingMode.BehindWindow,
            State = NSVisualEffectState.Active,
            Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua),
            WantsLayer = true
        };
        if (_effectView.Layer is not null)
        {
            _effectView.Layer.CornerRadius = PanelCornerRadius;
            _effectView.Layer.MasksToBounds = true;
        }

        _view.Frame = _effectView.Bounds;
        _view.AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable;
        _effectView.AddSubview(_view);

        _window = new NSWindow(
            new CGRect(0, 0, PanelWidth, PanelHeight),
            NSWindowStyle.Titled | NSWindowStyle.FullSizeContentView,
            NSBackingStore.Buffered,
            deferCreation: false)
        {
            Title = UiText.Library,
            Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua),
            BackgroundColor = NSColor.Clear,
            IsOpaque = false,
            HasShadow = true,
            TitlebarAppearsTransparent = true,
            TitleVisibility = NSWindowTitleVisibility.Hidden,
            MovableByWindowBackground = true,
            HidesOnDeactivate = false,
            Level = NSWindowLevel.Floating,
            CollectionBehavior = NSWindowCollectionBehavior.CanJoinAllSpaces
                | NSWindowCollectionBehavior.FullScreenAuxiliary,
            ContentView = _effectView
        };
#pragma warning disable CS0618
        _window.ReleasedWhenClosed = false;
#pragma warning restore CS0618

        HideTrafficLightButton(NSWindowButton.CloseButton);
        HideTrafficLightButton(NSWindowButton.MiniaturizeButton);
        HideTrafficLightButton(NSWindowButton.ZoomButton);
    }

    public event Action<IReadOnlyList<Track>, int>? PlayRequested;

    public bool IsVisible => !_disposed && _window.IsVisible;

    public void ShowNear(CGRect anchorRect)
    {
        if (_disposed)
            return;

        if (!_hasPositioned)
        {
            PositionWindow(anchorRect);
            _hasPositioned = true;
        }

        NSApplication.SharedApplication.Activate();
        _window.MakeKeyAndOrderFront(null);
        _view.FocusContent();
    }

    public void Close()
    {
        if (_disposed)
            return;

        _window.OrderOut(null);
    }

    public void ApplyLibraryState(LibraryState state)
    {
        if (!_disposed)
            _view.ApplyLibraryState(state);
    }

    public void ApplyPlaybackState(PlaybackState state)
    {
        if (!_disposed)
            _view.ApplyPlaybackState(state);
    }

    public void ApplyTheme()
    {
        if (_disposed)
            return;

        _effectView.NeedsDisplay = true;
        _view.ApplyTheme();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _view.CloseRequested -= Close;
        _view.AddFolderRequested -= OnAddFolderRequested;
        _view.NewPlaylistRequested -= OnNewPlaylistRequested;
        _view.RenamePlaylistRequested -= OnRenamePlaylistRequested;
        _view.DeletePlaylistRequested -= OnDeletePlaylistRequested;
        _view.RemoveFolderRequested -= OnRemoveFolderRequested;
        _view.AddTracksRequested -= OnAddTracksRequested;
        _view.AddToPlaylistMenuRequested -= OnAddToPlaylistMenuRequested;
        _view.RemoveTrackFromPlaylistRequested -= OnRemoveTrackFromPlaylistRequested;
        _view.PlayTracksRequested -= OnPlayTracksRequested;
        _view.Detach();
        _window.OrderOut(null);
        _window.ContentView = null;
        _window.Dispose();
    }

    private void PositionWindow(CGRect anchorRect)
    {
        NSScreen? screen = NSScreen.Screens.FirstOrDefault(candidate =>
                anchorRect.Width > 0
                && anchorRect.Height > 0
                && candidate.Frame.Contains(anchorRect.GetMidX(), anchorRect.GetMidY()))
            ?? NSScreen.MainScreen
            ?? NSScreen.Screens.FirstOrDefault();
        if (screen is null)
            return;

        CGRect visible = screen.VisibleFrame;
        bool hasAnchor = anchorRect.Width > 0 && anchorRect.Height > 0;
        nfloat x = hasAnchor
            ? anchorRect.GetMidX() - PanelWidth / 2f
            : visible.GetMidX() - PanelWidth / 2f;
        nfloat y = hasAnchor
            ? anchorRect.Y - PanelHeight - 8
            : visible.GetMidY() - PanelHeight / 2f;

        x = LibraryMath.Clamp(
            x,
            visible.X + ScreenMargin,
            LibraryMath.Max(visible.X + ScreenMargin, visible.X + visible.Width - PanelWidth - ScreenMargin));
        y = LibraryMath.Clamp(
            y,
            visible.Y + ScreenMargin,
            LibraryMath.Max(visible.Y + ScreenMargin, visible.Y + visible.Height - PanelHeight - ScreenMargin));
        _window.SetFrameOrigin(new CGPoint(x, y));
    }

    private void OnAddFolderRequested()
    {
        string? folderPath = _filePicker.PickFolder();
        if (folderPath is null)
            return;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(folderPath);
        }
        catch
        {
            return;
        }

        FolderSource? existing = _libraryService.State.Folders.FirstOrDefault(folder =>
            string.Equals(folder.Path, fullPath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            _view.SelectCollection(new LibraryCollection(LibraryCollectionKind.Folder, existing.Id));
            return;
        }

        _ = AddFolderAsync(fullPath);
    }

    private async Task AddFolderAsync(string folderPath)
    {
        try
        {
            bool added = await _libraryService.AddFolderAsync(folderPath).ConfigureAwait(false);
            if (!added)
                return;

            NSApplication.SharedApplication.BeginInvokeOnMainThread(() =>
            {
                if (_disposed)
                    return;

                FolderSource? folder = _libraryService.State.Folders
                    .FirstOrDefault(item => string.Equals(
                        item.Path,
                        folderPath,
                        StringComparison.OrdinalIgnoreCase));
                if (folder is not null)
                    _view.SelectCollection(new LibraryCollection(LibraryCollectionKind.Folder, folder.Id));
            });
        }
        catch
        {
            // Scanning errors must not interrupt the interface.
        }
    }

    private void OnNewPlaylistRequested()
    {
        string? name = LibraryDialogs.PromptForText(
            UiText.NewPlaylistPromptTitle,
            UiText.NewPlaylistPromptMessage,
            string.Empty,
            UiText.Create);
        if (name is null)
            return;

        CustomPlaylist? playlist = _libraryService.CreatePlaylist(name);
        if (playlist is not null)
            _view.SelectCollection(new LibraryCollection(LibraryCollectionKind.Playlist, playlist.Id));
    }

    private void OnRenamePlaylistRequested(string playlistId)
    {
        CustomPlaylist? playlist = FindPlaylist(playlistId);
        if (playlist is null)
            return;

        string? name = LibraryDialogs.PromptForText(
            UiText.RenamePlaylistPromptTitle,
            UiText.RenamePlaylistPromptMessage,
            playlist.Name,
            UiText.Save);
        if (name is not null)
            _libraryService.RenamePlaylist(playlistId, name);
    }

    private void OnDeletePlaylistRequested(string playlistId)
    {
        CustomPlaylist? playlist = FindPlaylist(playlistId);
        if (playlist is null)
            return;

        bool confirmed = LibraryDialogs.Confirm(
            UiText.DeletePlaylistConfirmTitle,
            $"\u201c{playlist.Name}\u201d — {UiText.DeletePlaylistConfirmMessage}",
            UiText.Delete,
            UiText.Cancel);
        if (confirmed)
            _libraryService.DeletePlaylist(playlistId);
    }

    private void OnRemoveFolderRequested(string folderId)
    {
        FolderSource? folder = _libraryService.State.Folders
            .FirstOrDefault(item => item.Id == folderId);
        if (folder is null)
            return;

        bool confirmed = LibraryDialogs.Confirm(
            UiText.RemoveFolderConfirmTitle,
            $"\u201c{folder.DisplayName}\u201d — {UiText.RemoveFolderConfirmMessage}",
            UiText.Remove,
            UiText.Cancel);
        if (confirmed)
            _libraryService.RemoveFolder(folderId);
    }

    private void OnAddTracksRequested(string playlistId)
    {
        CustomPlaylist? playlist = FindPlaylist(playlistId);
        if (playlist is null)
            return;

        string[] filePaths = _filePicker.PickFiles();
        if (filePaths.Length == 0)
            return;

        _ = AddFilesToPlaylistAsync(playlistId, filePaths);
    }

    private async Task AddFilesToPlaylistAsync(
        string playlistId,
        IReadOnlyList<string> filePaths)
    {
        foreach (string filePath in filePaths)
        {
            try
            {
                await _libraryService
                    .AddFileToPlaylistAsync(playlistId, filePath)
                    .ConfigureAwait(false);
            }
            catch
            {
                // File import errors must not interrupt the interface.
            }
        }
    }

    private void OnAddToPlaylistMenuRequested(string trackPath, CGPoint point, NSView view)
    {
        NSMenu menu = new()
        {
            AutoEnablesItems = false
        };

        IReadOnlyList<CustomPlaylist> playlists = _libraryService.State.Playlists;
        foreach (CustomPlaylist playlist in playlists)
        {
            bool contains = playlist.TrackPaths.Contains(trackPath, StringComparer.Ordinal);
            NSMenuItem item = new(
                playlist.Name,
                (_, _) => _libraryService.AddTrackToPlaylist(playlist.Id, trackPath))
            {
                Enabled = !contains,
                State = contains ? NSCellStateValue.On : NSCellStateValue.Off
            };
            menu.AddItem(item);
        }

        if (playlists.Count > 0)
            menu.AddItem(NSMenuItem.SeparatorItem);

        menu.AddItem(new NSMenuItem(
            UiText.NewPlaylist + "\u2026",
            (_, _) => CreatePlaylistWithTrack(trackPath)));

        menu.PopUpMenu(null, point, view);
    }

    private void CreatePlaylistWithTrack(string trackPath)
    {
        string? name = LibraryDialogs.PromptForText(
            UiText.NewPlaylistPromptTitle,
            UiText.NewPlaylistPromptMessage,
            string.Empty,
            UiText.Create);
        if (name is null)
            return;

        CustomPlaylist? playlist = _libraryService.CreatePlaylist(name);
        if (playlist is not null)
            _libraryService.AddTrackToPlaylist(playlist.Id, trackPath);
    }

    private void OnRemoveTrackFromPlaylistRequested(string playlistId, string trackPath)
    {
        CustomPlaylist? playlist = FindPlaylist(playlistId);
        if (playlist is null)
            return;

        LibraryState state = _libraryService.State;
        LibraryTrack? track = state.Tracks
            .Concat(state.ExternalTracks)
            .FirstOrDefault(item => string.Equals(item.FilePath, trackPath, StringComparison.Ordinal));
        string trackTitle = track?.Title
            ?? Path.GetFileNameWithoutExtension(trackPath);
        if (string.IsNullOrWhiteSpace(trackTitle))
            trackTitle = trackPath;

        bool confirmed = LibraryDialogs.Confirm(
            UiText.RemoveTrackConfirmTitle,
            $"\u201c{trackTitle}\u201d — {UiText.RemoveTrackConfirmMessage}",
            UiText.Remove,
            UiText.Cancel);
        if (confirmed)
            _libraryService.RemoveTrackFromPlaylist(playlistId, trackPath);
    }

    private void OnPlayTracksRequested(IReadOnlyList<LibraryTrack> tracks, int index)
    {
        if (tracks.Count == 0)
            return;

        Track[] playbackTracks = tracks
            .Select(track => new Track(
                track.FilePath,
                track.Title,
                track.Artist,
                track.Album,
                track.Duration))
            .ToArray();
        PlayRequested?.Invoke(playbackTracks, LibraryMath.Clamp(index, 0, playbackTracks.Length - 1));
    }

    private CustomPlaylist? FindPlaylist(string playlistId) =>
        _libraryService.State.Playlists.FirstOrDefault(playlist => playlist.Id == playlistId);

    private void HideTrafficLightButton(NSWindowButton button)
    {
        NSButton? standardButton = _window.StandardWindowButton(button);
        if (standardButton is not null)
            standardButton.Hidden = true;
    }
}

