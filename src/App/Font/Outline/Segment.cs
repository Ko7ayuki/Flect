namespace Flect.Font.Outline;

internal readonly record struct Segment(bool Curve, Vector First, Vector Second, Vector End)
{
    public static Segment Line(Vector end) => new(false, end, end, end);

    public static Segment Cubic(Vector first, Vector second, Vector end) => new(true, first, second, end);
}
