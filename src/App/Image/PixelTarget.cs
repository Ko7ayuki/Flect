using System.Windows;

namespace Flect.Image;

internal sealed record PixelTarget(uint Width, uint Height, bool KeepAspect)
{
    private const uint Largest = 100000;

    public static PixelTarget? From(Request request)
    {
        var width = Read(request["w"]);
        var height = Read(request["h"]);
        if (width == 0 && height == 0) return null;

        var keep = !string.Equals(request["keep"], "0", StringComparison.Ordinal);
        return new PixelTarget(width, height, keep);
    }

    private static uint Read(string? text) =>
        uint.TryParse(text, System.Globalization.NumberStyles.None,
                      System.Globalization.CultureInfo.InvariantCulture, out var value) && value <= Largest
            ? value
            : 0;
}
