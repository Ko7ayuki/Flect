using Flect.Font.Glyphs;

namespace Flect.Font.Outline;

internal static class QuadraticOutline
{
    public static List<Contour> ToContours(IReadOnlyList<Vector> points, IReadOnlyList<bool> onCurve, IReadOnlyList<int> ends)
    {
        var contours = new List<Contour>(ends.Count);
        var first = 0;
        foreach (var end in ends)
        {
            var contour = Convert(points, onCurve, first, end);
            if (contour is not null && contour.Segments.Count > 0) contours.Add(contour);
            first = end + 1;
        }
        return contours;
    }

    public static SimpleGlyph? ToGlyph(IEnumerable<Contour> contours, double tolerance)
    {
        var xs = new List<int>();
        var ys = new List<int>();
        var flags = new List<bool>();
        var ends = new List<int>();

        foreach (var contour in contours)
        {
            var points = new List<(Vector Point, bool OnCurve)> { (contour.Start, true) };
            var current = contour.Start;
            foreach (var segment in contour.Segments)
            {
                if (segment.Curve && !IsFlat(current, segment, tolerance))
                {
                    foreach (var control in CubicToQuadratic.Approximate(current, segment.First, segment.Second, segment.End, tolerance))
                    {
                        points.Add((control, false));
                    }
                }
                points.Add((segment.End, true));
                current = segment.End;
            }

            var rounded = new List<(int X, int Y, bool OnCurve)>(points.Count);
            foreach (var (point, on) in points)
            {
                var value = point.Round();
                var entry = ((int)value.X, (int)value.Y, on);
                if (on && rounded.Count > 0 && rounded[^1] == entry) continue;
                rounded.Add(entry);
            }
            if (rounded.Count > 1 && rounded[^1].OnCurve && rounded[^1].X == rounded[0].X && rounded[^1].Y == rounded[0].Y)
            {
                rounded.RemoveAt(rounded.Count - 1);
            }
            if (rounded.Count < 2) continue;

            foreach (var (x, y, on) in rounded)
            {
                xs.Add(x);
                ys.Add(y);
                flags.Add(on);
            }
            ends.Add(xs.Count - 1);
        }

        if (ends.Count == 0) return null;
        return new SimpleGlyph { EndPoints = [.. ends], X = [.. xs], Y = [.. ys], OnCurve = [.. flags] };
    }

    private static Contour? Convert(IReadOnlyList<Vector> points, IReadOnlyList<bool> onCurve, int first, int last)
    {
        var count = last - first + 1;
        if (count < 2) return null;

        var startOffset = -1;
        for (int index = 0; index < count; index++)
        {
            if (onCurve[first + index])
            {
                startOffset = index;
                break;
            }
        }

        Vector start;
        var sequence = new List<(Vector Point, bool OnCurve)>(count + 1);
        if (startOffset >= 0)
        {
            start = points[first + startOffset];
            for (int step = 1; step < count; step++)
            {
                var index = first + (startOffset + step) % count;
                sequence.Add((points[index], onCurve[index]));
            }
        }
        else
        {
            start = Vector.Middle(points[last], points[first]);
            for (int index = first; index <= last; index++) sequence.Add((points[index], false));
        }
        sequence.Add((start, true));

        var contour = new Contour(start);
        var previous = start;
        Vector? pending = null;
        foreach (var (point, on) in sequence)
        {
            if (on)
            {
                if (pending is { } control)
                {
                    contour.Segments.Add(Elevate(previous, control, point));
                }
                else if (!point.Near(previous))
                {
                    contour.Segments.Add(Segment.Line(point));
                }
                previous = point;
                pending = null;
            }
            else
            {
                if (pending is { } control)
                {
                    var middle = Vector.Middle(control, point);
                    contour.Segments.Add(Elevate(previous, control, middle));
                    previous = middle;
                }
                pending = point;
            }
        }
        return contour;
    }

    private static Segment Elevate(Vector start, Vector control, Vector end) =>
        Segment.Cubic(start + (control - start) * (2.0 / 3.0), end + (control - end) * (2.0 / 3.0), end);

    private static bool IsFlat(Vector start, Segment segment, double tolerance)
    {
        var chord = segment.End - start;
        var length = chord.Length;
        if (length < 1e-9) return (segment.First - start).Length <= tolerance && (segment.Second - start).Length <= tolerance;
        foreach (var control in new[] { segment.First, segment.Second })
        {
            var offset = control - start;
            if (Math.Abs(Vector.Cross(chord, offset)) / length > tolerance / 4) return false;
            var along = Vector.Dot(chord, offset) / length;
            if (along < 0 || along > length) return false;
        }
        return true;
    }
}
