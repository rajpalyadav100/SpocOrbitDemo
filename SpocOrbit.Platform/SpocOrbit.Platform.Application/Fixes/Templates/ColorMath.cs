using System.Globalization;

namespace SpocOrbit.Platform.Application.Fixes.Templates;

/// <summary>WCAG relative luminance / contrast ratio and a deterministic "nearest passing foreground" search.</summary>
public static class ColorMath
{
    public static bool TryParseHex(string hex, out (double R, double G, double B) rgb)
    {
        rgb = default;
        if (!ContentSafetyGuard.IsValidHexColor(hex)) return false;
        rgb = (
            int.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            int.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            int.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        return true;
    }

    public static string ToHex(double r, double g, double b) =>
        "#" + ((int)Math.Round(r)).ToString("x2", CultureInfo.InvariantCulture)
            + ((int)Math.Round(g)).ToString("x2", CultureInfo.InvariantCulture)
            + ((int)Math.Round(b)).ToString("x2", CultureInfo.InvariantCulture);

    private static double Channel(double value)
    {
        var c = value / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    public static double Luminance((double R, double G, double B) c) =>
        0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

    public static double Contrast((double R, double G, double B) a, (double R, double G, double B) b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>
    /// Moves the foreground toward black or white (whichever raises contrast against the background) in small steps
    /// until it meets <paramref name="required"/>. Keeps the hue by blending the original colour with the target, so
    /// the result is the closest passing colour along that line. Returns false if even pure black/white can't pass.
    /// </summary>
    public static bool TrySuggestForeground(string foregroundHex, string backgroundHex, double required,
        out string suggestedHex, out double achieved)
    {
        suggestedHex = foregroundHex;
        achieved = 0;
        if (!TryParseHex(foregroundHex, out var fg) || !TryParseHex(backgroundHex, out var bg)) return false;

        var towardBlack = Contrast((0, 0, 0), bg) >= Contrast((255, 255, 255), bg);
        var target = towardBlack ? (R: 0.0, G: 0.0, B: 0.0) : (R: 255.0, G: 255.0, B: 255.0);

        for (var step = 0; step <= 100; step++)
        {
            var t = step / 100.0;
            var candidate = (R: fg.R + (target.R - fg.R) * t, G: fg.G + (target.G - fg.G) * t, B: fg.B + (target.B - fg.B) * t);
            var hex = ToHex(candidate.R, candidate.G, candidate.B);
            TryParseHex(hex, out var rounded);
            var ratio = Contrast(rounded, bg);
            if (ratio >= required)
            {
                suggestedHex = hex;
                achieved = Math.Round(ratio, 2);
                return true;
            }
        }

        return false;
    }
}
