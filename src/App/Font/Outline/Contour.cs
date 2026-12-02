namespace Flect.Font.Outline;

internal sealed class Contour(Vector start)
{
    public Vector Start { get; } = start;

    public List<Segment> Segments { get; } = [];

    public Vector Last => Segments.Count == 0 ? Start : Segments[^1].End;

    public Contour Reversed()
    {
        var points = new List<Vector>(Segments.Count + 1) { Start };
        var segments = new List<Segment>(Segments);
        if (!Last.Near(Start)) segments.Add(Segment.Line(Start));
        foreach (var segment in segments) points.Add(segment.End);

        var reversed = new Contour(Start);
        for (int index = segments.Count - 1; index >= 0; index--)
        {
            var segment = segments[index];
            var target = points[index];
            reversed.Segments.Add(segment.Curve ? Segment.Cubic(segment.Second, segment.First, target) : Segment.Line(target));
        }
        return reversed;
    }

    public static (double XMin, double YMin, double XMax, double YMax)? Bounds(IEnumerable<Contour> contours)
    {
        double xMin = double.MaxValue, yMin = double.MaxValue, xMax = double.MinValue, yMax = double.MinValue;
        var any = false;

        void Include(Vector point)
        {
            any = true;
            xMin = Math.Min(xMin, point.X);
            yMin = Math.Min(yMin, point.Y);
            xMax = Math.Max(xMax, point.X);
            yMax = Math.Max(yMax, point.Y);
        }

        foreach (var contour in contours)
        {
            if (contour.Segments.Count == 0) continue;
            var current = contour.Start;
            Include(current);
            foreach (var segment in contour.Segments)
            {
                Include(segment.End);
                if (segment.Curve)
                {
                    foreach (var t in Extremes(current.X, segment.First.X, segment.Second.X, segment.End.X)) Include(Evaluate(current, segment, t));
                    foreach (var t in Extremes(current.Y, segment.First.Y, segment.Second.Y, segment.End.Y)) Include(Evaluate(current, segment, t));
                }
                current = segment.End;
            }
        }
        return any ? (xMin, yMin, xMax, yMax) : null;
    }

    public static Vector Evaluate(Vector start, Segment segment, double t)
    {
        var u = 1 - t;
        return start * (u * u * u) + segment.First * (3 * u * u * t) + segment.Second * (3 * u * t * t) + segment.End * (t * t * t);
    }

    private static IEnumerable<double> Extremes(double p0, double p1, double p2, double p3)
    {
        var d0 = p1 - p0;
        var d1 = p2 - p1;
        var d2 = p3 - p2;
        var a = d0 - 2 * d1 + d2;
        var b = 2 * (d1 - d0);
        var c = d0;

        if (Math.Abs(a) < 1e-12)
        {
            if (Math.Abs(b) > 1e-12)
            {
                var t = -c / b;
                if (t > 0 && t < 1) yield return t;
            }
            yield break;
        }

        var discriminant = b * b - 4 * a * c;
        if (discriminant < 0) yield break;
        var root = Math.Sqrt(discriminant);
        var first = (-b + root) / (2 * a);
        var second = (-b - root) / (2 * a);
        if (first > 0 && first < 1) yield return first;
        if (second > 0 && second < 1) yield return second;
    }
}
