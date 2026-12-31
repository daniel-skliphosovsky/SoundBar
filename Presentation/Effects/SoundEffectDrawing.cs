using SoundBar.Presentation.Notch;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Effects;

internal static class SoundEffectDrawing
{
    internal static readonly nfloat ExpandedStageHeight = 54f;
    internal static readonly nfloat MinimumEffectScale = 0.78f;
    internal static readonly nfloat MaximumEffectScale = 1f;

    private static readonly CGColorSpace DeviceColorSpace = CGColorSpace.CreateDeviceRGB();
    internal static readonly CGGradient VerticalFade = new(
        DeviceColorSpace,
        new[]
        {
            AppColors.White(1f).CGColor,
            AppColors.White(0.45f).CGColor,
            AppColors.White(0f).CGColor
        },
        new nfloat[] { 0f, 0.38f, 1f });
    internal static readonly CGGradient WingFade = new(
        DeviceColorSpace,
        new[]
        {
            AppColors.White(1f).CGColor,
            AppColors.White(0.86f).CGColor,
            AppColors.White(0.3f).CGColor
        },
        new nfloat[] { 0f, 0.55f, 1f });

    internal static CGRect GetBodyRect(CGRect shapeRect, double expansion)
    {
        nfloat flare = NotchLayout.GetTopFlare(expansion);
        return new CGRect(
            shapeRect.X + flare,
            shapeRect.Y,
            Max(0, shapeRect.Width - flare * 2),
            shapeRect.Height);
    }

    internal static CGRect GetStageRect(CGRect shapeRect, double expansion)
    {
        nfloat progress = (nfloat)Math.Clamp(expansion, 0, 1);
        CGRect bodyRect = GetBodyRect(shapeRect, expansion);
        nfloat height = Min(shapeRect.Height, Lerp(shapeRect.Height, ExpandedStageHeight, progress));
        return new CGRect(bodyRect.X, shapeRect.Y, bodyRect.Width, Max(0, height));
    }

    internal static CGRect ExpandGradientRect(CGRect shapeRect)
    {
        nfloat margin = NotchLayout.EffectMargin;
        return new CGRect(
            shapeRect.X - margin,
            shapeRect.Y - margin,
            shapeRect.Width + margin * 2,
            shapeRect.Height + margin);
    }

    internal static CGPath CreateWallPath(CGRect shapeRect, double expansion, nfloat cornerRadius)
    {
        CGRect bodyRect = GetBodyRect(shapeRect, expansion);
        nfloat left = bodyRect.X;
        nfloat right = bodyRect.X + bodyRect.Width;
        nfloat bottom = shapeRect.Y;
        nfloat top = shapeRect.Y + shapeRect.Height;
        nfloat radius = Clamp(cornerRadius, 0, Min(bodyRect.Width / 2, shapeRect.Height / 2));
        CGPath path = new();
        path.MoveToPoint(left, top);
        path.AddLineToPoint(left, bottom + radius);
        path.AddArc(
            left + radius,
            bottom + radius,
            radius,
            MathF.PI,
            MathF.PI * 1.5f,
            clockwise: false);
        path.AddLineToPoint(right - radius, bottom);
        path.AddArc(
            right - radius,
            bottom + radius,
            radius,
            MathF.PI * 1.5f,
            MathF.PI * 2f,
            clockwise: false);
        path.AddLineToPoint(right, top);
        return path;
    }

    internal static void DrawFadingEdgeStroke(
        CGContext context,
        CGPath path,
        CGRect shapeRect,
        CGRect gradientRect,
        SoundEffectGradient gradient,
        nfloat lineWidth,
        nfloat alpha,
        CGGradient verticalFade)
    {
        if (alpha <= 0.003f || lineWidth <= 0.1f)
            return;

        context.SaveState();
        context.SetAlpha(Clamp(alpha, 0, 1));
        context.BeginTransparencyLayer();
        context.AddPath(path);
        context.SetLineWidth(lineWidth);
        context.SetLineJoin(CGLineJoin.Round);
        context.SetLineCap(CGLineCap.Butt);
        context.ReplacePathWithStrokedPath();
        context.Clip();
        gradient.Gradient.DrawInRect(gradientRect, 0);
        context.SetBlendMode(CGBlendMode.DestinationIn);
        context.DrawLinearGradient(
            verticalFade,
            new CGPoint(shapeRect.X, shapeRect.Y),
            new CGPoint(shapeRect.X, shapeRect.Y + shapeRect.Height),
            CGGradientDrawingOptions.DrawsBeforeStartLocation | CGGradientDrawingOptions.DrawsAfterEndLocation);
        context.EndTransparencyLayer();
        context.RestoreState();
    }

    internal static void DrawRadialGlow(
        CGContext context,
        CGPoint center,
        nfloat radiusX,
        nfloat radiusY,
        NSColor color,
        float alpha)
    {
        if (alpha <= 0.004f || radiusX <= 0.5f || radiusY <= 0.5f)
            return;

        using CGGradient gradient = new(
            DeviceColorSpace,
            new[]
            {
                AppColors.WithAlpha(color, (nfloat)Math.Clamp(alpha, 0f, 1f)).CGColor,
                AppColors.WithAlpha(color, 0).CGColor
            },
            new nfloat[] { 0f, 1f });

        context.SaveState();
        context.TranslateCTM(center.X, center.Y);
        context.ScaleCTM(1, radiusY / radiusX);
        context.DrawRadialGradient(
            gradient,
            CGPoint.Empty,
            0,
            CGPoint.Empty,
            radiusX,
            CGGradientDrawingOptions.DrawsAfterEndLocation);
        context.RestoreState();
    }

    internal static void DrawBottomWash(
        CGRect shapeRect,
        double expansion,
        SoundEffectGradient gradient,
        float amount,
        nfloat maximumAlpha)
    {
        if (amount <= 0.01f)
            return;

        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        nfloat progress = (nfloat)Math.Clamp(expansion, 0, 1);
        nfloat washHeight = (nfloat)Math.Min(
            (double)shapeRect.Height,
            (double)Lerp((nfloat)12f, (nfloat)50f, progress));
        CGRect washRect = new(shapeRect.X, shapeRect.Y, shapeRect.Width, washHeight);

        graphicsContext.SaveGraphicsState();
        graphicsContext.CGContext.SetAlpha((nfloat)Math.Clamp(amount * maximumAlpha, 0f, 1f));
        gradient.FadeToClear.DrawInRect(washRect, 90);
        graphicsContext.RestoreGraphicsState();
    }

    internal static void DrawSoftStroke(
        NSBezierPath path,
        NSColor color,
        nfloat lineWidth,
        float alpha,
        nfloat blurRadius)
    {
        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        graphicsContext.SaveGraphicsState();

        NSColor strokeColor = AppColors.WithAlpha(color, (nfloat)Math.Clamp(alpha, 0f, 1f));
        if (blurRadius > 0)
        {
            NSShadow shadow = new()
            {
                ShadowBlurRadius = blurRadius,
                ShadowOffset = CGSize.Empty,
                ShadowColor = strokeColor
            };
            shadow.Set();
        }

        strokeColor.SetStroke();
        path.LineWidth = lineWidth;
        path.LineJoinStyle = NSLineJoinStyle.Round;
        path.LineCapStyle = NSLineCapStyle.Round;
        path.Stroke();
        graphicsContext.RestoreGraphicsState();
    }

    internal static void DrawGradientStroke(
        NSBezierPath path,
        CGRect gradientRect,
        SoundEffectGradient gradient,
        nfloat lineWidth,
        nfloat alpha) =>
        DrawGradientStroke(path.CGPath, gradientRect, gradient, lineWidth, alpha);

    internal static void DrawGradientStroke(
        CGPath path,
        CGRect gradientRect,
        SoundEffectGradient gradient,
        nfloat lineWidth,
        nfloat alpha)
    {
        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGContext context = graphicsContext.CGContext;
        context.SaveState();
        context.AddPath(path);
        context.SetLineWidth(lineWidth);
        context.SetLineJoin(CGLineJoin.Round);
        context.SetLineCap(CGLineCap.Round);
        context.ReplacePathWithStrokedPath();
        context.Clip();
        context.SetAlpha(Clamp(alpha, 0, 1));
        gradient.Gradient.DrawInRect(gradientRect, 0);
        context.RestoreState();
    }

    internal static nfloat GetSpreadScale(float intensity) =>
        Lerp(0.45f, 1f, (nfloat)Math.Clamp(intensity, 0f, 1f));

    internal static nfloat Lerp(nfloat from, nfloat to, nfloat progress) =>
        from + (to - from) * progress;

    internal static nfloat Clamp(nfloat value, nfloat min, nfloat max) =>
        value < min ? min : value > max ? max : value;

    internal static nfloat Min(nfloat left, nfloat right) =>
        left < right ? left : right;

    internal static nfloat Max(nfloat left, nfloat right) =>
        left > right ? left : right;
}
