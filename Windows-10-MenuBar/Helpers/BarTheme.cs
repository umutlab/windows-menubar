using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace Windows_10_MenuBar.Helpers;

public static class BarTheme
{
    public const string DarkText = "#1A1A1A";
    public const string LightText = "#FFFFFF";

    /// <summary>Bar rengi üzerinde okunabilen yazı rengi.</summary>
    public static string TextColorFor(string background)
    {
        if (!SettingsSanitizer.IsColor(background)) return LightText;
        var c = (Color)ColorConverter.ConvertFromString(background);
        double luminance = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        return luminance > 0.6 ? DarkText : LightText;
    }

    /// <summary>Açık tema saati mi? Açık başlangıç koyudan geç olabilir (gece yarısını aşan aralık).</summary>
    public static bool IsLightHour(int hour, int lightStart, int darkStart)
        => lightStart <= darkStart
            ? hour >= lightStart && hour < darkStart
            : hour >= lightStart || hour < darkStart;
}
