using Flect.Font.Outline;

namespace Flect.Font.Glyphs;

internal sealed class Decomposer(IReadOnlyList<byte[]> glyphs)
{
    private const int MaxDepth = 32;

    private readonly Dictionary<int, Shape> _cache = [];

    internal sealed record Shape(Vector[] Points, bool[] OnCurve, int[] Ends)
    {
        public static readonly Shape Empty = new([], [], []);
    }

    public Shape Resolve(int glyph) => Resolve(glyph, 0);

    private Shape Resolve(int glyph, int depth)
    {
        if (glyph < 0 || glyph >= glyphs.Count || depth > MaxDepth) return Shape.Empty;
        if (_cache.TryGetValue(glyph, out var cached)) return cached;

        var data = glyphs[glyph];
        var contours = GlyfTable.Contours(data);
        Shape shape;
        if (contours > 0)
        {
            var simple = SimpleGlyph.Parse(data);
            var points = new Vector[simple.PointCount];
            for (int index = 0; index < points.Length; index++) points[index] = new Vector(simple.X[index], simple.Y[index]);
            shape = new Shape(points, simple.OnCurve, simple.EndPoints);
        }
        else if (contours < 0)
        {
            shape = Compose(data, depth);
        }
        else
        {
            shape = Shape.Empty;
        }

        _cache[glyph] = shape;
        return shape;
    }

    private Shape Compose(byte[] data, int depth)
    {
        var points = new List<Vector>();
        var onCurve = new List<bool>();
        var ends = new List<int>();

        foreach (var component in Component.ReadAll(data))
        {
            var child = Resolve(component.Glyph, depth + 1);
            if (child.Points.Length == 0) continue;

            var transformed = new Vector[child.Points.Length];
            for (int index = 0; index < transformed.Length; index++) transformed[index] = Apply(component, child.Points[index]);

            Vector offset;
            if (component.IsOffset)
            {
                offset = new Vector(component.Argument1, component.Argument2);
                if ((component.Flags & Component.ScaledOffset) != 0) offset = Apply(component, offset);
            }
            else
            {
                var parent = component.Argument1;
                var anchor = component.Argument2;
                if (parent >= points.Count || anchor >= transformed.Length) throw FontError.Damaged();
                offset = points[parent] - transformed[anchor];
            }

            var baseIndex = points.Count;
            foreach (var point in transformed) points.Add(point + offset);
            onCurve.AddRange(child.OnCurve);
            foreach (var end in child.Ends) ends.Add(end + baseIndex);
        }

        return new Shape([.. points], [.. onCurve], [.. ends]);
    }

    private static Vector Apply(Component component, Vector point) =>
        new(component.A * point.X + component.C * point.Y, component.B * point.X + component.D * point.Y);
}
