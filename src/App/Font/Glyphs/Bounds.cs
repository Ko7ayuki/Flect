namespace Flect.Font.Glyphs;

internal readonly record struct Bounds(int XMin, int YMin, int XMax, int YMax)
{
    public static readonly Bounds Empty = new(0, 0, 0, 0);

    public static Bounds Of(ReadOnlySpan<int> xs, ReadOnlySpan<int> ys)
    {
        if (xs.Length == 0) return Empty;
        int xMin = xs[0], xMax = xs[0], yMin = ys[0], yMax = ys[0];
        for (int index = 1; index < xs.Length; index++)
        {
            xMin = Math.Min(xMin, xs[index]);
            xMax = Math.Max(xMax, xs[index]);
            yMin = Math.Min(yMin, ys[index]);
            yMax = Math.Max(yMax, ys[index]);
        }
        return new Bounds(xMin, yMin, xMax, yMax);
    }

    public Bounds Union(Bounds other) => new(Math.Min(XMin, other.XMin), Math.Min(YMin, other.YMin), Math.Max(XMax, other.XMax), Math.Max(YMax, other.YMax));
}
