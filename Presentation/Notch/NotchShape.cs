namespace SoundBar.Presentation.Notch;

internal static class NotchShape
{
    private static readonly nfloat FlareEpsilon = 0.01f;

    public static NSBezierPath CreatePath(CGRect shapeRect, nfloat flare, nfloat cornerRadius)
    {
        nfloat effectiveFlare = (nfloat)Math.Max(
            0,
            Math.Min((double)flare, (double)shapeRect.Width / 2));
        nfloat bodyLeft = shapeRect.X + effectiveFlare;
        nfloat bodyRight = shapeRect.X + shapeRect.Width - effectiveFlare;
        nfloat bodyWidth = bodyRight - bodyLeft;
        nfloat bottom = shapeRect.Y;
        nfloat top = shapeRect.Y + shapeRect.Height;
        nfloat bottomRadius = (nfloat)Math.Min(
            (double)cornerRadius,
            Math.Min((double)bodyWidth / 2, (double)shapeRect.Height / 2));
        NSBezierPath path = new NSBezierPath();

        path.MoveTo(new CGPoint(shapeRect.X, top));

        if (effectiveFlare > FlareEpsilon)
        {
            path.AppendPathWithArc(
                new CGPoint(shapeRect.X, top - effectiveFlare),
                effectiveFlare,
                90,
                0,
                clockwise: true);
        }

        path.LineTo(new CGPoint(bodyLeft, bottom + bottomRadius));
        path.AppendPathWithArc(
            new CGPoint(bodyLeft + bottomRadius, bottom + bottomRadius),
            bottomRadius,
            180,
            270,
            clockwise: false);
        path.LineTo(new CGPoint(bodyRight - bottomRadius, bottom));
        path.AppendPathWithArc(
            new CGPoint(bodyRight - bottomRadius, bottom + bottomRadius),
            bottomRadius,
            270,
            360,
            clockwise: false);
        path.LineTo(new CGPoint(bodyRight, top - effectiveFlare));

        if (effectiveFlare > FlareEpsilon)
        {
            path.AppendPathWithArc(
                new CGPoint(shapeRect.X + shapeRect.Width, top - effectiveFlare),
                effectiveFlare,
                180,
                90,
                clockwise: true);
        }

        path.LineTo(new CGPoint(shapeRect.X, top));
        path.ClosePath();
        return path;
    }
}
