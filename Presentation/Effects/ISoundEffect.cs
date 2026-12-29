namespace SoundBar.Presentation.Effects;

internal interface ISoundEffect
{
    SoundEffectType Type { get; }

    bool IsAnimating { get; }

    void Reset();

    void Update(SoundEffectUpdateContext context);

    void DrawOuter(SoundEffectRenderContext context);

    void Draw(SoundEffectRenderContext context);
}
