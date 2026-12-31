namespace SoundBar.Presentation.Library;

internal static class LibraryMath
{
    public static nfloat Min(nfloat left, nfloat right) => left < right ? left : right;

    public static nfloat Max(nfloat left, nfloat right) => left > right ? left : right;

    public static nfloat Clamp(nfloat value, nfloat min, nfloat max) =>
        value < min ? min : value > max ? max : value;

    public static nfloat Abs(nfloat value) => value < 0 ? -value : value;

    public static int Clamp(int value, int min, int max) =>
        value < min ? min : value > max ? max : value;
}
