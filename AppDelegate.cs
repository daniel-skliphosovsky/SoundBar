using AppKit;
using Foundation;

[Register(nameof(AppDelegate))]
internal sealed class AppDelegate : NSApplicationDelegate
{
    private NSStatusItem? _statusItem;

    public override void DidFinishLaunching(NSNotification notification)
    {
        _statusItem = NSStatusBar.SystemStatusBar.CreateStatusItem(NSStatusItemLength.Variable);
        _statusItem.Button!.Title = "SoundBar";

        var menu = new NSMenu();
        menu.AddItem(new NSMenuItem("SoundBar is running") { Enabled = false });
        menu.AddItem(NSMenuItem.SeparatorItem);
        menu.AddItem(new NSMenuItem("Quit SoundBar", "q", (_, _) =>
            NSApplication.SharedApplication.Terminate(this)));
        _statusItem.Menu = menu;
    }

    public override void WillTerminate(NSNotification notification)
    {
        if (_statusItem is not null)
            NSStatusBar.SystemStatusBar.RemoveStatusItem(_statusItem);
    }
}
