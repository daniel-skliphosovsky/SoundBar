using System.Diagnostics;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Notch;

internal sealed class SnowEffect
{
    private const int FlakeCount = 64;
    private const double MaximumDeltaSeconds = 0.1;

    private readonly Snowflake[] _flakes = new Snowflake[FlakeCount];
    private long _lastTimestamp;
    private bool _enabled;

    public SnowEffect()
    {
        Random random = new(20261231);
        for (int index = 0; index < _flakes.Length; index++)
        {
            _flakes[index] = new Snowflake
            {
                BaseX = 0.04f + (float)random.NextDouble() * 0.92f,
                Y = (float)random.NextDouble(),
                FallSpeed = 0.045f + (float)random.NextDouble() * 0.075f,
                Sway = 0.012f + (float)random.NextDouble() * 0.025f,
                Phase = (float)(random.NextDouble() * Math.PI * 2),
                PhaseSpeed = 0.7f + (float)random.NextDouble() * 1.1f,
                Size = 1.1f + (float)random.NextDouble() * 1.9f,
                Alpha = 0.28f + (float)random.NextDouble() * 0.6f
            };
        }
    }

    public bool Enabled => _enabled;

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        _lastTimestamp = 0;
    }

    public bool Update()
    {
        if (!_enabled)
            return false;

        long now = Stopwatch.GetTimestamp();
        if (_lastTimestamp == 0)
        {
            _lastTimestamp = now;
            return true;
        }

        double deltaSeconds = Math.Clamp(
            (now - _lastTimestamp) / (double)Stopwatch.Frequency,
            0,
            MaximumDeltaSeconds);
        _lastTimestamp = now;
        float delta = (float)deltaSeconds;

        for (int index = 0; index < _flakes.Length; index++)
        {
            Snowflake flake = _flakes[index];
            flake.Phase += flake.PhaseSpeed * delta;
            flake.Y -= flake.FallSpeed * delta;
            if (flake.Y < -0.04f)
                flake.Y += 1.08f;
            _flakes[index] = flake;
        }

        return true;
    }

    public void Draw(CGRect rect)
    {
        if (!_enabled || rect.Width <= 0 || rect.Height <= 0)
            return;

        for (int index = 0; index < _flakes.Length; index++)
        {
            Snowflake flake = _flakes[index];
            double sway = Math.Sin(flake.Phase) * flake.Sway;
            nfloat x = rect.X + (flake.BaseX + (nfloat)sway) * rect.Width;
            nfloat y = rect.Y + flake.Y * rect.Height;
            nfloat size = flake.Size;
            CGRect flakeRect = new(
                x - size / 2,
                y - size / 2,
                size,
                size);

            AppColors.WithAlpha(AppColors.Snow, flake.Alpha).SetFill();
            NSBezierPath.FromOvalInRect(flakeRect).Fill();
        }
    }

    private struct Snowflake
    {
        public float BaseX;
        public float Y;
        public float FallSpeed;
        public float Sway;
        public float Phase;
        public float PhaseSpeed;
        public float Size;
        public float Alpha;
    }
}
