using System.Globalization;
using System.Windows.Media;

namespace Flect.Image;

internal static class ColorCode
{
    public static string Hex(Color color) =>
        string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}");

    public static string Rgb(Color color) =>
        string.Create(CultureInfo.InvariantCulture, $"{color.R}, {color.G}, {color.B}");

    public static string Rgba(Color color) =>
        string.Create(CultureInfo.InvariantCulture, $"{color.R}, {color.G}, {color.B}, {color.A}");

    public static string Position(int x, int y) =>
        string.Create(CultureInfo.InvariantCulture, $"X {x}, Y {y}");
}
