using SoundBar.Presentation.App;

namespace SoundBar;

[Register(nameof(AppDelegate))]
internal sealed class AppDelegate : NSApplicationDelegate
{
    private AppCoordinator? _coordinator;

    public override void DidFinishLaunching(NSNotification notification)
    {
        _coordinator = CompositionRoot.CreateAppCoordinator();
    }

    public override void WillTerminate(NSNotification notification)
    {
        _coordinator?.Dispose();
        _coordinator = null;
    }
}
