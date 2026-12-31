using ObjCRuntime;
using SoundBar.Presentation.Player;
using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.StatusBar;

[Register(nameof(StatusBarController))]
internal sealed class StatusBarController : NSObject
{
    private const int MenuBarIconSize = 18;
    private static readonly NSEventMask DismissEventMask =
        NSEventMask.LeftMouseDown | NSEventMask.RightMouseDown | NSEventMask.OtherMouseDown;

    private readonly NSStatusItem _statusItem;
    private readonly NSPopover _popover;
    private NSImage? _menuBarIcon;
    private NSObject? _globalMouseMonitor;
    private NSObject? _localMouseMonitor;
    private NSObject? _resignObserver;
    private bool _disposed;

    public StatusBarController(MainPlayerView contentView)
    {
        _statusItem = NSStatusBar.SystemStatusBar.CreateStatusItem(NSStatusItemLength.Square);
        ConfigureStatusItem();

        NSViewController viewController = new NSViewController();
        viewController.View = contentView;
        viewController.PreferredContentSize = contentView.Bounds.Size;

        _popover = new NSPopover();
        _popover.ContentViewController = viewController;
        _popover.ContentSize = contentView.Bounds.Size;
        _popover.Behavior = NSPopoverBehavior.Transient;
        _popover.Animates = true;
        _popover.Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua);

        InstallDismissMonitors();
    }

    public event Action? PopoverWillShow;

    public bool IsPopoverOpen => _popover.Shown;

    public CGRect GetStatusItemScreenRect()
    {
        NSStatusBarButton? button = _statusItem.Button;
        if (button?.Window is null)
            return CGRect.Empty;

        CGRect rectInWindow = button.ConvertRectToView(button.Bounds, null);
        return button.Window.ConvertRectToScreen(rectInWindow);
    }

    public void ShowPopover()
    {
        if (_disposed || _popover.Shown)
            return;

        PopoverWillShow?.Invoke();
        NSApplication.SharedApplication.Activate();
        _popover.Show(_statusItem.Button.Bounds, _statusItem.Button, NSRectEdge.MinYEdge);
    }

    public void ClosePopover()
    {
        if (!_disposed && _popover.Shown)
            _popover.Close();
    }

    public void UpdateContentSize(CGSize size)
    {
        if (_disposed)
            return;

        if (_popover.ContentViewController is not null)
            _popover.ContentViewController.PreferredContentSize = size;

        _popover.ContentSize = size;
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            RemoveDismissMonitors();
            _popover.Close();
            _popover.Dispose();
            _statusItem.Visible = false;
            NSStatusBar.SystemStatusBar.RemoveStatusItem(_statusItem);
            _statusItem.Dispose();
            _menuBarIcon = null;
        }

        base.Dispose(disposing);
    }

    [Export(nameof(OnStatusItemPressed))]
    private void OnStatusItemPressed()
    {
        if (_popover.Shown)
            _popover.Close();
        else
            ShowPopover();
    }

    private void InstallDismissMonitors()
    {
        _globalMouseMonitor = NSEvent.AddGlobalMonitorForEventsMatchingMask(
            DismissEventMask,
            _ => ClosePopoverOnMainThread());
        _localMouseMonitor = NSEvent.AddLocalMonitorForEventsMatchingMask(
            DismissEventMask,
            OnLocalMouseDown);
        _resignObserver = NSNotificationCenter.DefaultCenter.AddObserver(
            NSApplication.DidResignActiveNotification,
            _ => ClosePopoverOnMainThread());
    }

    private void RemoveDismissMonitors()
    {
        if (_globalMouseMonitor is not null)
        {
            NSEvent.RemoveMonitor(_globalMouseMonitor);
            _globalMouseMonitor = null;
        }

        if (_localMouseMonitor is not null)
        {
            NSEvent.RemoveMonitor(_localMouseMonitor);
            _localMouseMonitor = null;
        }

        if (_resignObserver is not null)
        {
            NSNotificationCenter.DefaultCenter.RemoveObserver(_resignObserver);
            _resignObserver = null;
        }
    }

    private NSEvent OnLocalMouseDown(NSEvent theEvent)
    {
        if (!_disposed && _popover.Shown)
        {
            NSWindow? popoverWindow = _popover.ContentViewController?.View?.Window;
            NSWindow? statusButtonWindow = _statusItem.Button?.Window;
            if (theEvent.Window != popoverWindow && theEvent.Window != statusButtonWindow)
                ClosePopover();
        }

        return theEvent;
    }

    private void ClosePopoverOnMainThread()
    {
        if (_disposed || !_popover.Shown)
            return;

        if (NSThread.Current.IsMainThread)
            ClosePopover();
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(ClosePopover);
    }

    private void ConfigureStatusItem()
    {
        NSStatusBarButton? button = _statusItem.Button;

        string? iconPath = NSBundle.MainBundle.PathForResource(
            AppResources.MenuBarIconName,
            AppResources.ImageExtension);
        if (!string.IsNullOrEmpty(iconPath))
        {
            _menuBarIcon = new NSImage(iconPath);
            _menuBarIcon.Template = true;
            _menuBarIcon.Size = new CGSize(MenuBarIconSize, MenuBarIconSize);
            button.Image = _menuBarIcon;
            button.ImagePosition = NSCellImagePosition.ImageOnly;
            button.ImageScaling = NSImageScale.ProportionallyDown;
        }
        else
        {
            button.Title = AppResources.StatusFallbackGlyph;
        }

        button.ToolTip = UiText.AppName;
        ((NSView)button).AccessibilityLabel = UiText.AppName;
        button.Target = this;
        button.Action = new Selector(nameof(OnStatusItemPressed));
        _statusItem.Visible = true;
    }
}
