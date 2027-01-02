using System.Diagnostics;
using SoundBar.Domain.Library;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Library;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(MainPlayerView))]
internal sealed class MainPlayerView : NSView
{
    private static readonly TimeSpan SettingsShowDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan SettingsHideDuration = TimeSpan.FromMilliseconds(140);
    private const double SettingsSlideDistance = 12;
    private const double SettingsEasingPower = 3;
    private const float SettingsBackdropOpacity = 0.42f;

    private readonly NSVisualEffectView _glassEffect;
    private readonly PlayerButton _quitButton;
    private readonly PlayerButton _openButton;
    private readonly PlayerButton _libraryButton;
    private readonly PlayerButton _orderButton;
    private readonly PlayerButton _settingsButton;
    private readonly PlaylistPickerView _pickerView;
    private readonly LibraryListView _listView;
    private readonly PlayerSettingsView _settingsView;
    private readonly NowPlayingBar _nowPlayingBar;
    private readonly PopoverSnowView _snowOverlay;
    private readonly LibraryDisplaySettings _displaySettings;
    private readonly HotkeySettings _hotkeys;
    private NSObject? _settingsDismissMonitor;
    private NSTimer? _settingsRevealTimer;
    private CGRect _settingsFrame;
    private long _settingsRevealStartedAt;
    private double _settingsRevealDurationSeconds;
    private double _settingsRevealStart;
    private double _settingsRevealTarget;
    private double _settingsReveal;
    private bool _settingsOpen;

    private LibraryState _libraryState = LibraryState.Empty;
    private PlaybackState _playbackState = PlaybackState.Empty;
    private ExternalMediaState _externalMediaState = ExternalMediaState.Empty;
    private bool _externalActive;
    private float _volume = 1f;
    private LibraryCollection _selection = LibraryCollection.AllTracks;
    private LibraryListRow[] _activeRows = Array.Empty<LibraryListRow>();
    private LibraryTrack[] _queueTracks = Array.Empty<LibraryTrack>();
    private string? _currentTrackPath;
    private string _queueSignature = string.Empty;

    public MainPlayerView(
        LibraryDisplaySettings displaySettings,
        WinterModeSettings winterMode,
        HotkeySettings hotkeys)
        : base(new CGRect(0, 0, MainPanelLayout.Width, MainPanelLayout.Height))
    {
        _displaySettings = displaySettings;
        _displaySettings.Changed += OnDisplaySettingsChanged;
        _hotkeys = hotkeys;

        _glassEffect = new NSVisualEffectView
        {
            Frame = Bounds,
            Material = NSVisualEffectMaterial.Popover,
            BlendingMode = NSVisualEffectBlendingMode.BehindWindow,
            State = NSVisualEffectState.Active,
            Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua),
            AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable
        };

        _openButton = new PlayerButton(
            PlayerButtonStyle.Circle,
            AppSymbols.Folder,
            MainPanelLayout.OpenSymbolSize,
            UiText.OpenFile,
            new CGSize(MainPanelLayout.OpenButtonSize, MainPanelLayout.OpenButtonSize));
        _openButton.Pressed += () => OpenFileRequested?.Invoke();

        _libraryButton = new PlayerButton(
            PlayerButtonStyle.Circle,
            AppSymbols.Library,
            MainPanelLayout.LibrarySymbolSize,
            UiText.LibraryButton,
            new CGSize(MainPanelLayout.LibraryButtonSize, MainPanelLayout.LibraryButtonSize));
        _libraryButton.Pressed += () => LibraryRequested?.Invoke();

        _quitButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.Power,
            MainPanelLayout.QuitSymbolSize,
            UiText.Quit,
            new CGSize(MainPanelLayout.QuitButtonSize, MainPanelLayout.QuitButtonSize));
        _quitButton.Pressed += () => QuitRequested?.Invoke();

        _orderButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.PlaylistOrder,
            MainPanelLayout.OrderSymbolSize,
            UiText.PlaylistOrder,
            new CGSize(MainPanelLayout.OrderButtonSize, MainPanelLayout.OrderButtonSize));
        _orderButton.Pressed += () => PlaybackOrderToggleRequested?.Invoke();

        _settingsButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.Settings,
            MainPanelLayout.SettingsSymbolSize,
            UiText.Settings,
            new CGSize(MainPanelLayout.SettingsButtonSize, MainPanelLayout.SettingsButtonSize));
        _settingsButton.Pressed += OnSettingsPressed;

        _pickerView = new PlaylistPickerView(CGRect.Empty);
        _pickerView.Clicked += OnPickerClicked;

        _listView = new LibraryListView(CGRect.Empty, hotkeys);
        _listView.RowActivated += OnRowActivated;
        _listView.ContextMenuRequested += OnContextMenuRequested;
        _listView.ShortcutRequested += OnShortcutRequested;

        _settingsView = new PlayerSettingsView(displaySettings, winterMode, hotkeys)
        {
            Hidden = true
        };
        _settingsView.CloseRequested += OnSettingsCloseRequested;

        _nowPlayingBar = new NowPlayingBar(CGRect.Empty);
        _nowPlayingBar.TogglePlayPauseRequested += () => NowPlayingTogglePlayPauseRequested?.Invoke();
        _nowPlayingBar.PreviousRequested += () => NowPlayingPreviousRequested?.Invoke();
        _nowPlayingBar.NextRequested += () => NowPlayingNextRequested?.Invoke();
        _nowPlayingBar.SeekRequested += fraction => NowPlayingSeekRequested?.Invoke(fraction);
        _nowPlayingBar.VolumeChanged += volume => VolumeChanged?.Invoke(volume);
        _nowPlayingBar.SkipBackwardRequested += () => ExternalSkipBackwardRequested?.Invoke();
        _nowPlayingBar.SkipForwardRequested += () => ExternalSkipForwardRequested?.Invoke();
        _nowPlayingBar.ShuffleRequested += () => ExternalShuffleRequested?.Invoke();
        _nowPlayingBar.RepeatRequested += () => ExternalRepeatRequested?.Invoke();
        _nowPlayingBar.StopRequested += () => ExternalStopRequested?.Invoke();

        _snowOverlay = new PopoverSnowView(CGRect.Empty);
        _snowOverlay.SetEnabled(winterMode.IsEnabled);

        AddSubview(_glassEffect);
        AddSubview(_nowPlayingBar);
        AddSubview(_openButton);
        AddSubview(_libraryButton);
        AddSubview(_orderButton);
        AddSubview(_settingsButton);
        AddSubview(_quitButton);
        AddSubview(_pickerView);
        AddSubview(_listView);
        AddSubview(_settingsView);
        AddSubview(_snowOverlay);

        ApplySettingsReveal(0);
        InstallSettingsDismissMonitor();
        ApplyNowPlayingState();
        UpdateOrderButton(_playbackState);
        RebuildContent(resetScroll: true);
    }

    public event Action? OpenFileRequested;

    public event Action? LibraryRequested;

    public event Action? QuitRequested;

    public event Action<IReadOnlyList<Track>, int>? PlayTracksRequested;

    public event Action<string, int>? RatingChangeRequested;

    public event Action<Track>? QueueInsertRequested;

    public event Action<string>? QueueRemoveRequested;

    public event Action? PlaybackOrderToggleRequested;

    public event Action? NowPlayingTogglePlayPauseRequested;

    public event Action? NowPlayingPreviousRequested;

    public event Action? NowPlayingNextRequested;

    public event Action<double>? NowPlayingSeekRequested;

    public event Action<float>? VolumeChanged;

    public event Action? ExternalSkipBackwardRequested;

    public event Action? ExternalSkipForwardRequested;

    public event Action? ExternalShuffleRequested;

    public event Action? ExternalRepeatRequested;

    public event Action? ExternalStopRequested;

    public override bool AcceptsFirstResponder() => true;

    public void ApplyLibraryState(LibraryState state)
    {
        _libraryState = state;
        bool selectionValid = LibraryPlaylistCatalog.Find(state, _selection) is not null;
        if (!selectionValid)
            _selection = LibraryCollection.AllTracks;

        RebuildContent(resetScroll: !selectionValid);
    }

    public void ApplyPlaybackState(PlaybackState state)
    {
        _playbackState = state;
        UpdateOrderButton(state);
        if (!_externalActive)
            _nowPlayingBar.ApplyLocal(state, _volume);

        string? trackPath = state.Track?.FilePath;
        string queueSignature = BuildQueueSignature(state);
        bool trackChanged = !string.Equals(_currentTrackPath, trackPath, StringComparison.Ordinal);
        bool queueChanged = !string.Equals(_queueSignature, queueSignature, StringComparison.Ordinal);
        if (!trackChanged && !queueChanged)
            return;

        _currentTrackPath = trackPath;
        _queueSignature = queueSignature;
        RebuildContent(resetScroll: false);
    }

    public void ApplyExternalMediaState(ExternalMediaState state, float volume)
    {
        _volume = volume;
        _externalMediaState = state;
        _externalActive = state.IsActive;
        ApplyNowPlayingState();
    }

    public void ApplyVolume(float volume)
    {
        _volume = volume;
        _nowPlayingBar.ApplyVolume(volume);
    }

    public void ApplyWinterMode(bool enabled)
    {
        _snowOverlay.SetEnabled(enabled);
        ApplyTheme();
    }

    public void FocusContent() => _listView.FocusSelection();

    public void CloseSettings()
    {
        StopSettingsAnimation();
        _settingsOpen = false;
        _settingsReveal = 0;
        _settingsRevealStart = 0;
        _settingsRevealTarget = 0;
        ApplySettingsReveal(0);
        _settingsView.Hidden = true;
        _settingsView.ResetCapture();
    }

    public override void KeyDown(NSEvent theEvent)
    {
        if (_listView.HandleShortcutKey(theEvent))
            return;

        base.KeyDown(theEvent);
    }

    public override void Layout()
    {
        base.Layout();

        _glassEffect.Frame = Bounds;

        nfloat headerCenterY = Bounds.Height - MainPanelLayout.HeaderTopOffset;
        _openButton.Frame = new CGRect(
            MainPanelLayout.OpenButtonX,
            headerCenterY - MainPanelLayout.OpenButtonSize / 2f,
            MainPanelLayout.OpenButtonSize,
            MainPanelLayout.OpenButtonSize);
        _libraryButton.Frame = new CGRect(
            MainPanelLayout.LibraryButtonX,
            headerCenterY - MainPanelLayout.LibraryButtonSize / 2f,
            MainPanelLayout.LibraryButtonSize,
            MainPanelLayout.LibraryButtonSize);
        _orderButton.Frame = new CGRect(
            MainPanelLayout.OrderButtonX,
            headerCenterY - MainPanelLayout.OrderButtonSize / 2f,
            MainPanelLayout.OrderButtonSize,
            MainPanelLayout.OrderButtonSize);
        _settingsButton.Frame = new CGRect(
            MainPanelLayout.SettingsButtonX,
            headerCenterY - MainPanelLayout.SettingsButtonSize / 2f,
            MainPanelLayout.SettingsButtonSize,
            MainPanelLayout.SettingsButtonSize);
        _quitButton.Frame = new CGRect(
            MainPanelLayout.QuitButtonX,
            headerCenterY - MainPanelLayout.QuitButtonSize / 2f,
            MainPanelLayout.QuitButtonSize,
            MainPanelLayout.QuitButtonSize);
        _nowPlayingBar.Frame = new CGRect(
            MainPanelLayout.ExternalBarX,
            MainPanelLayout.ExternalBarY,
            MainPanelLayout.ExternalBarWidth,
            MainPanelLayout.ExternalBarHeight);
        _pickerView.Frame = new CGRect(
            MainPanelLayout.PickerX,
            MainPanelLayout.PickerY,
            MainPanelLayout.PickerWidth,
            MainPanelLayout.PickerHeight);
        _listView.Frame = new CGRect(
            MainPanelLayout.ListInset,
            MainPanelLayout.ListY,
            MainPanelLayout.Width - MainPanelLayout.ListInset * 2,
            MainPanelLayout.ListHeight);
        _settingsFrame = new CGRect(
            MainPanelLayout.ListInset,
            MainPanelLayout.ListY,
            MainPanelLayout.Width - MainPanelLayout.ListInset * 2,
            MainPanelLayout.PickerY + MainPanelLayout.PickerHeight - MainPanelLayout.ListY);
        ApplySettingsReveal(_settingsReveal);
        _snowOverlay.Frame = Bounds;
    }

    public void ApplyTheme() => RefreshTheme(this);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopSettingsAnimation();

            if (_settingsDismissMonitor is not null)
            {
                NSEvent.RemoveMonitor(_settingsDismissMonitor);
                _settingsDismissMonitor = null;
            }
        }

        base.Dispose(disposing);
    }

    private void ApplyNowPlayingState()
    {
        if (_externalActive)
            _nowPlayingBar.ApplyExternal(_externalMediaState, _volume);
        else
            _nowPlayingBar.ApplyLocal(_playbackState, _volume);
    }

    private void OnSettingsPressed()
    {
        if (_settingsOpen)
        {
            DismissSettings();
            FocusContent();
            return;
        }

        _settingsOpen = true;
        _settingsView.ResetCapture();
        _settingsView.Hidden = false;
        _settingsRevealTarget = 1;
        if (_settingsReveal <= 0.001)
        {
            _settingsReveal = 0;
            ApplySettingsReveal(0);
        }

        AnimateSettingsReveal(1, SettingsShowDuration);
        Window?.MakeFirstResponder(_settingsView);
    }

    private void OnSettingsCloseRequested()
    {
        DismissSettings();
        FocusContent();
    }

    private void DismissSettings()
    {
        if (!_settingsOpen)
            return;

        _settingsOpen = false;
        AnimateSettingsReveal(0, SettingsHideDuration);
    }

    private void AnimateSettingsReveal(double target, TimeSpan duration)
    {
        StopSettingsAnimation();

        _settingsRevealStart = _settingsReveal;
        _settingsRevealTarget = target;
        double distance = Math.Abs(target - _settingsReveal);
        if (distance < 0.001)
        {
            ApplySettingsReveal(target);
            _settingsView.Hidden = target <= 0;
            return;
        }

        _settingsRevealDurationSeconds = duration.TotalSeconds * Math.Max(0.35, distance);
        _settingsRevealStartedAt = Stopwatch.GetTimestamp();
        _settingsRevealTimer = CommonModeTimer.Create(
            TimeSpan.FromSeconds(1.0 / 60.0),
            _ => OnSettingsRevealTick());
    }

    private void OnSettingsRevealTick()
    {
        double elapsedSeconds = (Stopwatch.GetTimestamp() - _settingsRevealStartedAt)
            / (double)Stopwatch.Frequency;
        double linearProgress = Math.Clamp(elapsedSeconds / _settingsRevealDurationSeconds, 0, 1);
        double easedProgress = 1 - Math.Pow(1 - linearProgress, SettingsEasingPower);
        double current = _settingsRevealStart
            + (_settingsRevealTarget - _settingsRevealStart) * easedProgress;

        ApplySettingsReveal(current);

        if (linearProgress >= 1)
        {
            StopSettingsAnimation();
            ApplySettingsReveal(_settingsRevealTarget);
            if (_settingsRevealTarget <= 0)
                _settingsView.Hidden = true;
        }
    }

    private void ApplySettingsReveal(double value)
    {
        _settingsReveal = Math.Clamp(value, 0, 1);
        nfloat reveal = (nfloat)_settingsReveal;
        _settingsView.AlphaValue = reveal;

        if (_settingsFrame.Width > 0 && _settingsFrame.Height > 0)
        {
            _settingsView.Frame = new CGRect(
                _settingsFrame.X,
                _settingsFrame.Y + (nfloat)((1 - _settingsReveal) * SettingsSlideDistance),
                _settingsFrame.Width,
                _settingsFrame.Height);
        }

        nfloat backdropOpacity = 1 - (1 - SettingsBackdropOpacity) * reveal;
        _listView.AlphaValue = backdropOpacity;
        _pickerView.AlphaValue = backdropOpacity;
    }

    private void StopSettingsAnimation()
    {
        if (_settingsRevealTimer is null)
            return;

        _settingsRevealTimer.Invalidate();
        _settingsRevealTimer.Dispose();
        _settingsRevealTimer = null;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        RebuildContent(resetScroll: false);
    }

    private static void RefreshTheme(NSView view)
    {
        view.NeedsDisplay = true;
        foreach (NSView subview in view.Subviews)
            RefreshTheme(subview);
    }

    private void OnPickerClicked(CGPoint point)
    {
        RebuildContent(resetScroll: false);

        NSMenu menu = new()
        {
            AutoEnablesItems = false
        };

        foreach (LibraryPlaylistEntry entry in LibraryPlaylistCatalog.Enumerate(_libraryState))
        {
            LibraryCollection collection = entry.Collection;
            NSMenuItem item = new(
                entry.Name,
                (_, _) => SelectCollection(collection))
            {
                State = collection == _selection ? NSCellStateValue.On : NSCellStateValue.Off
            };
            menu.AddItem(item);
        }

        menu.AddItem(NSMenuItem.SeparatorItem);
        menu.AddItem(new NSMenuItem(
            UiText.LibraryButton + "\u2026",
            (_, _) => LibraryRequested?.Invoke()));

        menu.PopUpMenu(null, point, _pickerView);
    }

    private void SelectCollection(LibraryCollection collection)
    {
        _selection = collection;
        RebuildContent(resetScroll: true);
        FocusContent();
    }

    private void InstallSettingsDismissMonitor()
    {
        _settingsDismissMonitor = NSEvent.AddLocalMonitorForEventsMatchingMask(
            NSEventMask.LeftMouseDown | NSEventMask.RightMouseDown | NSEventMask.OtherMouseDown,
            OnLocalMouseDown);
    }

    private NSEvent OnLocalMouseDown(NSEvent theEvent)
    {
        if (!_settingsOpen || Window is null || theEvent.Window != Window)
            return theEvent;

        CGPoint point = ConvertPointFromView(theEvent.LocationInWindow, null);
        if (_settingsFrame.Contains(point) || _settingsButton.Frame.Contains(point))
            return theEvent;

        DismissSettings();
        return theEvent;
    }

    private void RebuildContent(bool resetScroll)
    {
        LibraryPlaylistEntry? entry = LibraryPlaylistCatalog.Find(_libraryState, _selection);
        if (entry is null)
        {
            _selection = LibraryCollection.AllTracks;
            entry = LibraryPlaylistCatalog.Find(_libraryState, _selection);
        }

        LibraryPlaylistContent content = LibraryPlaylistContentBuilder.Build(
            _libraryState,
            _selection,
            LibraryRowAction.None,
            _displaySettings,
            _currentTrackPath);
        List<LibraryListRow> rows = new(content.Rows);
        if (content.Queue.Count == 0)
            AddEmptyMessage(rows);

        Dictionary<string, int> queuePositions = new(StringComparer.Ordinal);
        for (int index = 0; index < _playbackState.Queue.Count; index++)
            queuePositions.TryAdd(_playbackState.Queue[index].FilePath, index + 1);
        foreach (LibraryListRow row in rows)
        {
            if (row.Kind == LibraryListRowKind.Track
                && row.TrackPath is not null
                && queuePositions.TryGetValue(row.TrackPath, out int position))
            {
                row.QueuePosition = position;
            }
        }

        _queueTracks = content.Queue.ToArray();
        _activeRows = rows.ToArray();
        _listView.ApplyRows(_activeRows, resetScroll);
        _pickerView.Apply(entry?.Name ?? UiText.AllTracks);
    }

    private void AddEmptyMessage(List<LibraryListRow> rows)
    {
        string title;
        string subtitle;
        switch (_selection.Kind)
        {
            case LibraryCollectionKind.Folder:
                title = _libraryState.IsLoading ? UiText.ScanningTitle : UiText.EmptyFolderTitle;
                subtitle = _libraryState.IsLoading ? UiText.ScanningSubtitle : UiText.EmptyFolderSubtitle;
                break;

            case LibraryCollectionKind.Playlist:
                title = UiText.EmptyPlaylistTitle;
                subtitle = UiText.EmptyPlaylistSubtitle;
                break;

            default:
                title = _libraryState.IsLoading ? UiText.ScanningTitle : UiText.EmptyLibraryTitle;
                subtitle = _libraryState.IsLoading ? UiText.ScanningSubtitle : UiText.EmptyLibrarySubtitle;
                break;
        }

        rows.Add(new LibraryListRow
        {
            Kind = LibraryListRowKind.Message,
            Title = title,
            Subtitle = subtitle
        });
    }

    private void OnRowActivated(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _activeRows.Length)
            return;

        LibraryListRow row = _activeRows[rowIndex];
        if (row.Kind != LibraryListRowKind.Track
            || row.TrackIndex < 0
            || row.TrackIndex >= _queueTracks.Length)
        {
            return;
        }

        Track[] playbackTracks = _queueTracks.Select(ToPlaybackTrack).ToArray();
        PlayTracksRequested?.Invoke(playbackTracks, row.TrackIndex);
    }

    private void OnContextMenuRequested(LibraryListRow row, CGPoint point, NSView view)
    {
        if (row.TrackPath is not string trackPath)
            return;

        NSMenu menu = new()
        {
            AutoEnablesItems = false
        };

        NSMenu ratingMenu = new();
        int currentRating = _libraryState.RatingFor(trackPath);
        for (int stars = 0; stars <= 5; stars++)
        {
            int value = stars;
            ratingMenu.AddItem(new NSMenuItem(
                UiText.FormatRatingChoice(value),
                (_, _) => RatingChangeRequested?.Invoke(trackPath, value))
            {
                State = currentRating == value ? NSCellStateValue.On : NSCellStateValue.Off
            });
        }

        NSMenuItem ratingRoot = new(UiText.Rating, (_, _) => { })
        {
            Submenu = ratingMenu
        };
        menu.AddItem(ratingRoot);
        menu.AddItem(NSMenuItem.SeparatorItem);

        bool queued = IsQueued(trackPath);
        NSMenuItem insertItem = new(
            UiText.InsertIntoQueue,
            (_, _) => InsertIntoQueue(trackPath))
        {
            Enabled = !queued
        };
        SetShortcutHint(insertItem, _hotkeys.InsertIntoQueue);
        menu.AddItem(insertItem);

        NSMenuItem removeItem = new(
            UiText.RemoveFromQueue,
            (_, _) => QueueRemoveRequested?.Invoke(trackPath))
        {
            Enabled = queued
        };
        SetShortcutHint(removeItem, _hotkeys.RemoveFromQueue);
        menu.AddItem(removeItem);

        menu.PopUpMenu(null, point, view);
    }

    private void OnShortcutRequested(HotkeyAction action, LibraryListRow row)
    {
        if (row.TrackPath is not string trackPath)
            return;

        switch (action)
        {
            case HotkeyAction.InsertIntoQueue when !IsQueued(trackPath):
                InsertIntoQueue(trackPath);
                break;
            case HotkeyAction.RemoveFromQueue when IsQueued(trackPath):
                QueueRemoveRequested?.Invoke(trackPath);
                break;
        }
    }

    private void InsertIntoQueue(string trackPath)
    {
        LibraryTrack? track = _libraryState.Tracks
            .Concat(_libraryState.ExternalTracks)
            .FirstOrDefault(item => string.Equals(item.FilePath, trackPath, StringComparison.Ordinal));
        if (track is not null)
            QueueInsertRequested?.Invoke(ToPlaybackTrack(track));
    }

    private bool IsQueued(string trackPath) =>
        _playbackState.Queue.Any(track =>
            string.Equals(track.FilePath, trackPath, StringComparison.Ordinal));

    private void UpdateOrderButton(PlaybackState state)
    {
        bool shuffle = state.Order == PlaybackOrder.Shuffle;
        _orderButton.SetSymbol(
            shuffle ? AppSymbols.Shuffle : AppSymbols.PlaylistOrder,
            shuffle ? UiText.ShuffleOrder : UiText.PlaylistOrder);
    }

    private static string BuildQueueSignature(PlaybackState state) =>
        string.Join("\n", state.Queue.Select(track => track.FilePath));

    private static void SetShortcutHint(NSMenuItem item, HotkeyGesture gesture)
    {
        item.KeyEquivalent = gesture.KeyEquivalent;
        item.KeyEquivalentModifierMask = gesture.Modifiers;
    }

    private static Track ToPlaybackTrack(LibraryTrack track) =>
        new(
            track.FilePath,
            track.Title,
            track.Artist,
            track.Album,
            track.Duration);
}
