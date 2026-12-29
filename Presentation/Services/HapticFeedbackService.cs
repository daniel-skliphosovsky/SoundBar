namespace SoundBar.Presentation.Services;

internal static class HapticFeedbackService
{
    public static void PerformHoverFeedback()
    {
        try
        {
            NSHapticFeedbackManager.DefaultPerformer.PerformFeedback(
                NSHapticFeedbackPattern.LevelChange,
                NSHapticFeedbackPerformanceTime.Now);
        }
        catch
        {
            // Haptics are best-effort and are unavailable on some Macs.
        }
    }
}
