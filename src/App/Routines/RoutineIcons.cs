using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IconPath = System.Windows.Shapes.Path;

namespace Flect.Routines;

internal static class RoutineIcons
{
    private static readonly Dictionary<string, string> Shapes = new(StringComparer.Ordinal)
    {
        ["image"] = "M 2.5 3.8 C 2.5 3.08 3.08 2.5 3.8 2.5 H 12.2 C 12.92 2.5 13.5 3.08 13.5 3.8 V 12.2 C 13.5 12.92 12.92 13.5 12.2 13.5 H 3.8 C 3.08 13.5 2.5 12.92 2.5 12.2 Z M 3.6 11.2 L 6.8 7.2 L 9.4 10.1 L 12.4 6.6 M 9.7 4.9 A 1.1 1.1 0 1 0 11.9 4.9 A 1.1 1.1 0 1 0 9.7 4.9 Z",
        ["video"] = "M 2 4.6 C 2 3.97 2.5 3.5 3.15 3.5 H 12.85 C 13.5 3.5 14 3.97 14 4.6 V 11.4 C 14 12.03 13.5 12.5 12.85 12.5 H 3.15 C 2.5 12.5 2 12.03 2 11.4 Z M 6.6 6.2 L 9.9 8 L 6.6 9.8 Z",
        ["audio"] = "M 6 11.6 V 3.6 L 13 2.2 V 10.2 M 2.8 11.6 A 1.6 1.6 0 1 0 6 11.6 A 1.6 1.6 0 1 0 2.8 11.6 Z M 9.8 10.2 A 1.6 1.6 0 1 0 13 10.2 A 1.6 1.6 0 1 0 9.8 10.2 Z",
        ["text"] = "M 3.72 2.6 H 9.2 C 9.53 2.6 9.85 2.73 10.08 2.96 L 13.04 5.92 C 13.27 6.15 13.4 6.47 13.4 6.8 V 12.28 C 13.4 12.95 12.85 13.5 12.18 13.5 H 3.72 C 3.05 13.5 2.5 12.95 2.5 12.28 V 3.82 C 2.5 3.15 3.05 2.6 3.72 2.6 Z M 9.2 2.6 V 5.92 H 13.4 M 5 8.9 H 11 M 5 10.9 H 8.8",
        ["pdf"] = "M 3.72 2.6 H 9.2 C 9.53 2.6 9.85 2.73 10.08 2.96 L 13.04 5.92 C 13.27 6.15 13.4 6.47 13.4 6.8 V 12.28 C 13.4 12.95 12.85 13.5 12.18 13.5 H 3.72 C 3.05 13.5 2.5 12.95 2.5 12.28 V 3.82 C 2.5 3.15 3.05 2.6 3.72 2.6 Z M 9.2 2.6 V 5.92 H 13.4 M 4.8 11.4 V 8.2 H 6 C 6.6 8.2 7 8.6 7 9.1 C 7 9.6 6.6 10 6 10 H 4.8 M 8.4 11.4 V 8.2 H 9.2 C 10 8.2 10.6 8.9 10.6 9.8 C 10.6 10.7 10 11.4 9.2 11.4 Z",
        ["font"] = "M 1.8 13.2 L 5.6 2.8 L 9.4 13.2 M 3.1 9.6 H 8.1 M 14.4 8.7 V 13.2 M 10 10.9 A 2.2 2.2 0 1 0 14.4 10.9 A 2.2 2.2 0 1 0 10 10.9 Z",
        ["convert"] = "M 2.8 5.4 H 12.6 M 10.2 3 L 12.6 5.4 L 10.2 7.8 M 13.2 10.6 H 3.4 M 5.8 8.2 L 3.4 10.6 L 5.8 13",
        ["compress"] = "M 8 1.8 V 6.2 M 5.6 3.9 L 8 6.2 L 10.4 3.9 M 8 14.2 V 9.8 M 5.6 12.1 L 8 9.8 L 10.4 12.1 M 2.6 8 H 13.4",
        ["resize"] = "M 9.6 2.6 H 13.4 V 6.4 M 13.4 2.6 L 8.8 7.2 M 6.4 13.4 H 2.6 V 9.6 M 2.6 13.4 L 7.2 8.8",
        ["rotate"] = "M 12.8 8.6 A 4.8 4.8 0 1 1 10.9 4.2 M 11.4 1.8 V 4.6 H 8.6",
        ["trim"] = "M 2.3 4.4 A 1.9 1.9 0 1 0 6.1 4.4 A 1.9 1.9 0 1 0 2.3 4.4 Z M 2.3 11.6 A 1.9 1.9 0 1 0 6.1 11.6 A 1.9 1.9 0 1 0 2.3 11.6 Z M 5.8 5.6 L 13.6 12 M 5.8 10.4 L 13.6 4",
        ["extract"] = "M 5 11.6 V 3.6 L 10.5 2.4 V 9.8 M 1.8 11.6 A 1.6 1.6 0 1 0 5 11.6 A 1.6 1.6 0 1 0 1.8 11.6 Z M 7.3 9.8 A 1.6 1.6 0 1 0 10.5 9.8 A 1.6 1.6 0 1 0 7.3 9.8 Z M 13 6.4 V 13.4 M 11.2 11.6 L 13 13.4 L 14.8 11.6",
        ["thumbnail"] = "M 3.6 3.4 H 12.4 C 13.06 3.4 13.6 3.94 13.6 4.6 V 11.4 C 13.6 12.06 13.06 12.6 12.4 12.6 H 3.6 C 2.94 12.6 2.4 12.06 2.4 11.4 V 4.6 C 2.4 3.94 2.94 3.4 3.6 3.4 Z M 2.4 10.4 L 6 7.2 L 8.6 9.6 L 10.4 8 L 13.6 10.6 M 5.4 1.6 V 3.4 M 10.6 1.6 V 3.4",
        ["subtitles"] = "M 3.4 3.4 H 12.6 C 13.37 3.4 14 4.03 14 4.8 V 11.2 C 14 11.97 13.37 12.6 12.6 12.6 H 3.4 C 2.63 12.6 2 11.97 2 11.2 V 4.8 C 2 4.03 2.63 3.4 3.4 3.4 Z M 4.4 8.8 H 8.4 M 10 8.8 H 11.6 M 4.4 10.6 H 6.4 M 8 10.6 H 11.6",
        ["strip"] = "M 2.6 8.4 V 3.4 C 2.6 2.96 2.96 2.6 3.4 2.6 H 8.4 L 13.4 7.6 L 7.6 13.4 Z M 5 5.4 A 0.4 0.4 0 1 0 5.8 5.4 A 0.4 0.4 0 1 0 5 5.4 Z M 10 10.4 L 13.4 13.8 M 13.4 10.4 L 10 13.8",
        ["cutout"] = "M 5.6 5.6 A 2.4 2.4 0 1 0 10.4 5.6 A 2.4 2.4 0 1 0 5.6 5.6 Z M 3.6 13.4 C 3.8 10.8 5.6 9.4 8 9.4 C 10.4 9.4 12.2 10.8 12.4 13.4 M 1.8 3.4 V 1.8 H 3.4 M 12.6 1.8 H 14.2 V 3.4 M 5.4 1.8 H 6.6 M 9.4 1.8 H 10.6",
        ["ocr"] = "M 3 4.2 H 7.6 M 3 6.5 H 5.9 M 6.7 10 A 3.3 3.3 0 1 0 13.3 10 A 3.3 3.3 0 1 0 6.7 10 Z M 12.4 12.4 L 14.6 14.6",
        ["encode"] = "M 1.8 12.4 L 4.8 3.6 L 7.8 12.4 M 2.9 9.4 H 6.7 M 9.6 6.2 H 14.2 M 11.9 4.4 V 12.4 M 10.2 9.2 C 11 10.6 12.6 11.6 14.2 11.8",
        ["lineEndings"] = "M 13 3.2 V 8.6 H 4 M 6.6 6 L 4 8.6 L 6.6 11.2",
        ["pretty"] = "M 5.4 2.6 C 4.2 2.6 3.8 3.2 3.8 4.2 V 6.6 C 3.8 7.4 3.2 8 2.4 8 C 3.2 8 3.8 8.6 3.8 9.4 V 11.8 C 3.8 12.8 4.2 13.4 5.4 13.4 M 10.6 2.6 C 11.8 2.6 12.2 3.2 12.2 4.2 V 6.6 C 12.2 7.4 12.8 8 13.6 8 C 12.8 8 12.2 8.6 12.2 9.4 V 11.8 C 12.2 12.8 11.8 13.4 10.6 13.4",
        ["sort"] = "M 2.6 4 H 9.6 M 2.6 8 H 7.6 M 2.6 12 H 5.6 M 12 3 V 13 M 10 11 L 12 13 L 14 11",
        ["split"] = "M 2.4 8 H 7 L 10.6 4.2 H 13.6 M 7 8 L 10.6 11.8 H 13.6 M 11.8 2.4 L 13.6 4.2 L 11.8 6 M 11.8 10 L 13.6 11.8 L 11.8 13.6",
        ["hand"] = "M 5 8 V 3.6 C 5 3 5.4 2.6 6 2.6 C 6.6 2.6 7 3 7 3.6 V 7.4 M 7 6.6 V 2.6 C 7 2 7.4 1.6 8 1.6 C 8.6 1.6 9 2 9 2.6 V 7.2 M 9 3.4 C 9 2.8 9.4 2.4 10 2.4 C 10.6 2.4 11 2.8 11 3.4 V 8.2 M 11 5.2 C 11 4.6 11.4 4.2 12 4.2 C 12.6 4.2 13 4.6 13 5.2 V 9.6 C 13 12.2 11.2 14.2 8.6 14.2 C 6.8 14.2 5.6 13.4 4.6 11.8 L 3 9.2 C 2.6 8.6 2.8 8 3.3 7.7 C 3.8 7.4 4.4 7.6 4.7 8.1 L 5 8.6",
        ["stop"] = "M 2.4 8 A 5.6 5.6 0 1 0 13.6 8 A 5.6 5.6 0 1 0 2.4 8 Z M 5.8 8 H 10.2",
        ["warning"] = "M 8 2.2 L 14.2 13.2 H 1.8 Z M 8 6.4 V 9.4 M 8 11.3 V 11.4",
        ["arrow"] = "M 1 6 H 18 M 14 2 L 18 6 L 14 10",
    };

    private static readonly Dictionary<string, Geometry> Cache = new(StringComparer.Ordinal);

    public static string ForKind(RoutineKind kind) => RoutinePlan.KindTag(kind);

    public static FrameworkElement Create(string key, double size, string brushKey, double thickness)
    {
        var path = new IconPath
        {
            Width = 16,
            Height = 16,
            Stretch = Stretch.None,
            Data = Shape(key),
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        };
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brushKey);
        return new Viewbox { Width = size, Height = size, Child = path, Stretch = Stretch.Uniform };
    }

    public static FrameworkElement Arrow()
    {
        var path = new IconPath
        {
            Width = 19,
            Height = 12,
            Stretch = Stretch.None,
            Data = Shape("arrow"),
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Opacity = 0.7,
        };
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Brush.TextMuted");
        return path;
    }

    private static Geometry Shape(string key)
    {
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var geometry = Geometry.Parse(Shapes.TryGetValue(key, out var data) ? data : Shapes["convert"]);
        geometry.Freeze();
        Cache[key] = geometry;
        return geometry;
    }
}
