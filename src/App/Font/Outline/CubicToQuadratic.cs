namespace Flect.Font.Outline;

internal static class CubicToQuadratic
{
    private const int MaxPieces = 100;
    private const int MaxDepth = 16;

    public static IReadOnlyList<Vector> Approximate(Vector p0, Vector p1, Vector p2, Vector p3, double tolerance)
    {
        for (int pieces = 1; pieces < MaxPieces; pieces++)
        {
            var spline = TrySpline(p0, p1, p2, p3, pieces, tolerance);
            if (spline is not null) return spline;
        }
        return TrySpline(p0, p1, p2, p3, MaxPieces, double.MaxValue) ?? [Vector.Middle(p1, p2)];
    }

    private static Vector[]? TrySpline(Vector p0, Vector p1, Vector p2, Vector p3, int pieces, double tolerance)
    {
        if (pieces == 1)
        {
            var control = Intersect(p0, Tangent(p0, p1, p2), p3, Tangent(p3, p2, p1));
            if (control is not { } point) return null;
            return Fits(p0, point, p3, p0, p1, p2, p3, tolerance) ? [point] : null;
        }

        var parts = new (Vector A, Vector B, Vector C, Vector D)[pieces];
        for (int index = 0; index < pieces; index++) parts[index] = Piece(p0, p1, p2, p3, (double)index / pieces, (double)(index + 1) / pieces);

        var controls = new Vector[pieces];
        for (int index = 0; index < pieces; index++)
        {
            var (a, b, c, d) = parts[index];
            var fromStart = a + (b - a) * 1.5;
            var fromEnd = d + (c - d) * 1.5;
            controls[index] = Vector.Lerp(fromStart, fromEnd, (double)index / (pieces - 1));
        }

        var start = p0;
        for (int index = 0; index < pieces; index++)
        {
            var end = index == pieces - 1 ? p3 : Vector.Middle(controls[index], controls[index + 1]);
            var (a, b, c, d) = parts[index];
            if (!Fits(start, controls[index], end, a, b, c, d, tolerance)) return null;
            start = end;
        }
        return controls;
    }

    private static bool Fits(Vector start, Vector control, Vector end, Vector a, Vector b, Vector c, Vector d, double tolerance)
    {
        var d0 = start - a;
        var d3 = end - d;
        if (d0.Length > tolerance || d3.Length > tolerance) return false;
        var e1 = start + (control - start) * (2.0 / 3.0) - b;
        var e2 = end + (control - end) * (2.0 / 3.0) - c;
        return Inside(d0, e1, e2, d3, tolerance, 0);
    }

    private static bool Inside(Vector p0, Vector p1, Vector p2, Vector p3, double tolerance, int depth)
    {
        if (p1.Length <= tolerance && p2.Length <= tolerance) return true;
        var p01 = Vector.Middle(p0, p1);
        var p12 = Vector.Middle(p1, p2);
        var p23 = Vector.Middle(p2, p3);
        var left = Vector.Middle(p01, p12);
        var right = Vector.Middle(p12, p23);
        var middle = Vector.Middle(left, right);
        if (middle.Length > tolerance) return false;
        if (depth >= MaxDepth) return true;
        return Inside(p0, p01, left, middle, tolerance, depth + 1) && Inside(middle, right, p23, p3, tolerance, depth + 1);
    }

    private static (Vector A, Vector B, Vector C, Vector D) Piece(Vector p0, Vector p1, Vector p2, Vector p3, double from, double to)
    {
        var a = Point(p0, p1, p2, p3, from);
        var d = Point(p0, p1, p2, p3, to);
        var scale = (to - from) / 3;
        return (a, a + Derivative(p0, p1, p2, p3, from) * scale, d - Derivative(p0, p1, p2, p3, to) * scale, d);
    }

    private static Vector Point(Vector p0, Vector p1, Vector p2, Vector p3, double t)
    {
        var u = 1 - t;
        return p0 * (u * u * u) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * (t * t * t);
    }

    private static Vector Derivative(Vector p0, Vector p1, Vector p2, Vector p3, double t)
    {
        var u = 1 - t;
        return ((p1 - p0) * (u * u) + (p2 - p1) * (2 * u * t) + (p3 - p2) * (t * t)) * 3;
    }

    private static Vector Tangent(Vector from, Vector near, Vector far)
    {
        var direction = near - from;
        return direction.Length > 1e-9 ? direction : far - from;
    }

    private static Vector? Intersect(Vector a, Vector da, Vector b, Vector db)
    {
        var denominator = Vector.Cross(da, db);
        if (Math.Abs(denominator) < 1e-12 * Math.Max(1, da.Length * db.Length)) return null;
        var t = Vector.Cross(b - a, db) / denominator;
        return a + da * t;
    }
}
