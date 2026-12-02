using Flect.Font.Sfnt;

namespace Flect.Font.Glyphs;

internal sealed class SimpleGlyph
{
    private const int OnCurvePoint = 0x01;
    private const int XShortVector = 0x02;
    private const int YShortVector = 0x04;
    private const int RepeatFlag = 0x08;
    private const int XSameOrPositive = 0x10;
    private const int YSameOrPositive = 0x20;
    private const int OverlapSimple = 0x40;

    public required int[] EndPoints { get; init; }
    public required int[] X { get; init; }
    public required int[] Y { get; init; }
    public required bool[] OnCurve { get; init; }
    public byte[] Instructions { get; init; } = [];
    public bool Overlap { get; init; }

    public int PointCount => X.Length;

    public Bounds ComputeBounds() => Bounds.Of(X, Y);

    public static SimpleGlyph Parse(byte[] data)
    {
        var reader = new FontReader(data);
        int contours = reader.I16();
        if (contours < 0) throw FontError.Damaged();
        reader.Skip(8);

        var ends = new int[contours];
        for (int index = 0; index < contours; index++)
        {
            ends[index] = reader.U16();
            if (index > 0 && ends[index] < ends[index - 1]) throw FontError.Damaged();
        }

        var count = contours == 0 ? 0 : ends[^1] + 1;
        var instructions = reader.Array(reader.U16());

        var flags = new byte[count];
        for (int index = 0; index < count;)
        {
            var flag = reader.U8();
            flags[index++] = flag;
            if ((flag & RepeatFlag) == 0) continue;
            int repeat = reader.U8();
            if (index + repeat > count) throw FontError.Damaged();
            for (int copy = 0; copy < repeat; copy++) flags[index++] = flag;
        }

        var xs = new int[count];
        var x = 0;
        for (int index = 0; index < count; index++)
        {
            var flag = flags[index];
            if ((flag & XShortVector) != 0)
            {
                int delta = reader.U8();
                x += (flag & XSameOrPositive) != 0 ? delta : -delta;
            }
            else if ((flag & XSameOrPositive) == 0)
            {
                x += reader.I16();
            }
            xs[index] = x;
        }

        var ys = new int[count];
        var y = 0;
        for (int index = 0; index < count; index++)
        {
            var flag = flags[index];
            if ((flag & YShortVector) != 0)
            {
                int delta = reader.U8();
                y += (flag & YSameOrPositive) != 0 ? delta : -delta;
            }
            else if ((flag & YSameOrPositive) == 0)
            {
                y += reader.I16();
            }
            ys[index] = y;
        }

        return new SimpleGlyph
        {
            EndPoints = ends,
            X = xs,
            Y = ys,
            OnCurve = flags.Select(flag => (flag & OnCurvePoint) != 0).ToArray(),
            Instructions = instructions,
            Overlap = count > 0 && (flags[0] & OverlapSimple) != 0,
        };
    }

    public byte[] Encode() => Encode(ComputeBounds());

    public byte[] Encode(Bounds bounds)
    {
        if (EndPoints.Length == 0) return [];

        var writer = new FontWriter(16 + PointCount * 5 + Instructions.Length);
        writer.I16(EndPoints.Length);
        writer.I16(bounds.XMin);
        writer.I16(bounds.YMin);
        writer.I16(bounds.XMax);
        writer.I16(bounds.YMax);
        foreach (var end in EndPoints) writer.U16(end);
        writer.U16(Instructions.Length);
        writer.Bytes(Instructions);

        var flags = new byte[PointCount];
        var xs = new FontWriter(PointCount * 2);
        var ys = new FontWriter(PointCount * 2);
        int lastX = 0, lastY = 0;
        for (int index = 0; index < PointCount; index++)
        {
            var flag = OnCurve[index] ? OnCurvePoint : 0;
            if (index == 0 && Overlap) flag |= OverlapSimple;
            flag |= Delta(xs, X[index] - lastX, XShortVector, XSameOrPositive);
            flag |= Delta(ys, Y[index] - lastY, YShortVector, YSameOrPositive);
            flags[index] = (byte)flag;
            lastX = X[index];
            lastY = Y[index];
        }

        for (int index = 0; index < flags.Length;)
        {
            var flag = flags[index];
            var run = 1;
            while (index + run < flags.Length && flags[index + run] == flag && run < 256) run++;
            if (run > 2)
            {
                writer.U8(flag | RepeatFlag);
                writer.U8(run - 1);
                index += run;
            }
            else
            {
                writer.U8(flag);
                index++;
            }
        }

        writer.Bytes(xs.Written);
        writer.Bytes(ys.Written);
        return writer.ToArray();
    }

    private static int Delta(FontWriter target, int delta, int shortFlag, int sameFlag)
    {
        if (delta == 0) return sameFlag;
        if (delta is >= -255 and <= 255)
        {
            target.U8(Math.Abs(delta));
            return delta > 0 ? shortFlag | sameFlag : shortFlag;
        }
        target.I16(delta);
        return 0;
    }
}
