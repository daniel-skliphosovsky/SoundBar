using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

internal sealed class TrackInfoView : NSView
{
    private readonly NSTextField _titleLabel;
    private readonly NSTextField _subtitleLabel;
    private readonly nfloat _titleHeight;
    private readonly nfloat _subtitleHeight;
    private readonly nfloat _spacing;

    public TrackInfoView(
        nfloat titleHeight,
        nfloat subtitleHeight,
        nfloat spacing,
        NSFont titleFont,
        NSFont subtitleFont,
        NSTextAlignment alignment)
        : base(CGRect.Empty)
    {
        _titleHeight = titleHeight;
        _subtitleHeight = subtitleHeight;
        _spacing = spacing;

        _titleLabel = LabelFactory.Create(
            UiText.EmptyTitle,
            titleFont,
            AppColors.TextPrimary,
            alignment);
        _subtitleLabel = LabelFactory.Create(
            UiText.EmptySubtitle,
            subtitleFont,
            AppColors.TextSecondary,
            alignment);

        AddSubview(_titleLabel);
        AddSubview(_subtitleLabel);
    }

    public void Apply(string title, string subtitle)
    {
        LabelFactory.SetText(_titleLabel, title);
        LabelFactory.SetText(_subtitleLabel, subtitle);
    }

    public override void Layout()
    {
        base.Layout();

        CGRect bounds = Bounds;
        _subtitleLabel.Frame = new CGRect(0, 0, bounds.Width, _subtitleHeight);
        _titleLabel.Frame = new CGRect(
            0,
            _subtitleHeight + _spacing,
            bounds.Width,
            _titleHeight);
    }
}
