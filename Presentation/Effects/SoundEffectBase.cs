namespace SoundBar.Presentation.Effects;

internal abstract class SoundEffectBase : ISoundEffect
{
    protected SoundEffectBase(SoundEffectType type)
    {
        Type = type;
    }

    public SoundEffectType Type { get; }

    public virtual bool IsAnimating => false;

    public virtual void Reset()
    {
    }

    public virtual void Update(SoundEffectUpdateContext context)
    {
    }

    public virtual void DrawOuter(SoundEffectRenderContext context)
    {
    }

    public virtual void Draw(SoundEffectRenderContext context)
    {
    }
}
