namespace Flect.Font.Outline;

internal readonly record struct Vector(double X, double Y)
{
    public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y);
    public static Vector operator -(Vector a, Vector b) => new(a.X - b.X, a.Y - b.Y);
    public static Vector operator *(Vector a, double scale) => new(a.X * scale, a.Y * scale);
    public static Vector operator *(double scale, Vector a) => new(a.X * scale, a.Y * scale);

    public double Length => Math.Sqrt(X * X + Y * Y);

    public static double Cross(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;

    public static double Dot(Vector a, Vector b) => a.X * b.X + a.Y * b.Y;

    public static Vector Lerp(Vector a, Vector b, double t) => a + (b - a) * t;

    public static Vector Middle(Vector a, Vector b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);

    public Vector Round() => new(Math.Round(X, MidpointRounding.AwayFromZero), Math.Round(Y, MidpointRounding.AwayFromZero));

    public bool Near(Vector other, double tolerance = 1e-9) => Math.Abs(X - other.X) <= tolerance && Math.Abs(Y - other.Y) <= tolerance;
}
