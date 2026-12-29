namespace SoundBar.Presentation.Effects;

internal readonly record struct SoundEffectUpdateContext(
    SoundEffectSignal Signal,
    float DeltaSeconds,
    float Expansion,
    bool IsPlaying,
    bool HasOnset,
    float OnsetStrength);
