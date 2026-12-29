namespace SoundBar.Presentation.Effects;

internal sealed class SoundEffectCatalog
{
    private readonly Dictionary<SoundEffectType, ISoundEffect> _effects;

    public SoundEffectCatalog(IEnumerable<ISoundEffect> effects)
    {
        _effects = new Dictionary<SoundEffectType, ISoundEffect>();
        foreach (ISoundEffect effect in effects)
            _effects.Add(effect.Type, effect);
    }

    public IEnumerable<ISoundEffect> All => _effects.Values;

    public static SoundEffectCatalog CreateDefault() =>
        new(new ISoundEffect[]
        {
            new GlowEffect(),
            new PulseEffect(),
            new SpectrumEffect(),
            new RetroEffect(),
            new RippleEffect(),
            new LavaEffect()
        });

    public ISoundEffect Resolve(SoundEffectType type)
    {
        if (type == SoundEffectType.Off)
            throw new ArgumentException("Off is the absence of an effect and has no renderer.", nameof(type));

        if (_effects.TryGetValue(type, out ISoundEffect? effect))
            return effect;

        throw new InvalidOperationException($"No sound effect registered for {type}.");
    }
}
