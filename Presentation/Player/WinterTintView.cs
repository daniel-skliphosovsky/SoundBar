using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(WinterTintView))]
internal sealed class WinterTintView : NSView
{
    public WinterTintView(CGRect frame)
        : base(frame)
    {
    }

    public override NSView? HitTest(CGPoint point) => null;

    public override void DrawRect(CGRect dirtyRect)
    {
        using NSGradient gradient = new(new[]
        {
            AppColors.WinterPanelBottom,
            AppColors.WinterPanelTop
        });
        gradient.DrawInRect(Bounds, 90);
    }
}
