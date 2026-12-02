using Flect.Font.Glyphs;
using Flect.Font.Sfnt;

namespace Flect.Font.Woff;

internal static class Woff2Glyf
{
    private const int OverlapOption = 0x0001;

    public static byte[] Transform(IReadOnlyList<byte[]> glyphs, int indexFormat)
    {
        var count = glyphs.Count;
        var contours = new FontWriter(count * 2);
        var points = new FontWriter();
        var flags = new FontWriter();
        var coordinates = new FontWriter();
        var composites = new FontWriter();
        var boxBitmap = new byte[((count + 31) >> 5) << 2];
        var boxes = new FontWriter();
        var instructions = new FontWriter();
        var overlap = new byte[(count + 7) >> 3];
        var anyOverlap = false;

        for (int index = 0; index < count; index++)
        {
            var glyph = glyphs[index];
            var contourCount = GlyfTable.Contours(glyph);

            if (contourCount == 0)
            {
                contours.I16(0);
                continue;
            }

            if (contourCount > 0)
            {
                var simple = SimpleGlyph.Parse(glyph);
                contours.I16(contourCount);

                var previous = -1;
                foreach (var end in simple.EndPoints)
                {
                    Woff2Numbers.Write255(points, end - previous);
                    previous = end;
                }

                int lastX = 0, lastY = 0;
                for (int point = 0; point < simple.PointCount; point++)
                {
                    WriteTriplet(flags, coordinates, simple.OnCurve[point], simple.X[point] - lastX, simple.Y[point] - lastY);
                    lastX = simple.X[point];
                    lastY = simple.Y[point];
                }

                Woff2Numbers.Write255(coordinates, simple.Instructions.Length);
                instructions.Bytes(simple.Instructions);

                var stored = GlyfTable.StoredBounds(glyph);
                if (stored != simple.ComputeBounds()) WriteBox(boxBitmap, boxes, index, stored);

                if (simple.Overlap)
                {
                    anyOverlap = true;
                    overlap[index >> 3] |= (byte)(0x80 >> (index & 7));
                }
                continue;
            }

            if (contourCount != -1) throw FontError.Damaged();
            contours.I16(-1);

            var reader = new FontReader(glyph, 10);
            var (length, hasInstructions) = Component.Scan(reader);
            composites.Bytes(glyph.AsSpan(10, length));
            if (hasInstructions)
            {
                int size = reader.U16();
                Woff2Numbers.Write255(coordinates, size);
                instructions.Bytes(reader.Bytes(size));
            }
            WriteBox(boxBitmap, boxes, index, GlyfTable.StoredBounds(glyph));
        }

        var output = new FontWriter(36 + contours.Length + points.Length + flags.Length + coordinates.Length + composites.Length + boxBitmap.Length + boxes.Length + instructions.Length + overlap.Length);
        output.U16(0);
        output.U16(anyOverlap ? OverlapOption : 0);
        output.U16(count);
        output.U16(indexFormat);
        output.U32((uint)contours.Length);
        output.U32((uint)points.Length);
        output.U32((uint)flags.Length);
        output.U32((uint)coordinates.Length);
        output.U32((uint)composites.Length);
        output.U32((uint)(boxBitmap.Length + boxes.Length));
        output.U32((uint)instructions.Length);
        output.Bytes(contours.Written);
        output.Bytes(points.Written);
        output.Bytes(flags.Written);
        output.Bytes(coordinates.Written);
        output.Bytes(composites.Written);
        output.Bytes(boxBitmap);
        output.Bytes(boxes.Written);
        output.Bytes(instructions.Written);
        if (anyOverlap) output.Bytes(overlap);
        return output.ToArray();
    }

    public static (byte[][] Glyphs, int IndexFormat) Reconstruct(FontReader reader)
    {
        reader.U16();
        int options = reader.U16();
        int count = reader.U16();
        int indexFormat = reader.U16();

        var sizes = new int[7];
        for (int index = 0; index < sizes.Length; index++)
        {
            var size = reader.U32();
            if (size > int.MaxValue) throw FontError.Damaged();
            sizes[index] = (int)size;
        }

        var contourStream = reader.Take(sizes[0]);
        var pointStream = reader.Take(sizes[1]);
        var flagStream = reader.Take(sizes[2]);
        var glyphStream = reader.Take(sizes[3]);
        var compositeStream = reader.Take(sizes[4]);
        var boxStream = reader.Take(sizes[5]);
        var instructionStream = reader.Take(sizes[6]);
        var overlap = (options & OverlapOption) != 0 ? reader.Array((count + 7) >> 3) : null;
        var boxBitmap = boxStream.Array(((count + 31) >> 5) << 2);

        var glyphs = new byte[count][];
        for (int index = 0; index < count; index++)
        {
            int contourCount = contourStream.I16();
            var hasBox = (boxBitmap[index >> 3] & (0x80 >> (index & 7))) != 0;

            if (contourCount == 0)
            {
                if (hasBox) throw FontError.Damaged();
                glyphs[index] = [];
                continue;
            }

            if (contourCount == -1)
            {
                if (!hasBox) throw FontError.Damaged();
                var box = ReadBox(boxStream);
                var start = compositeStream.Position;
                var (length, hasInstructions) = Component.Scan(compositeStream);

                var writer = new FontWriter(12 + length);
                writer.I16(-1);
                WriteBounds(writer, box);
                writer.Bytes(compositeStream.Data.AsSpan(start, length));
                if (hasInstructions)
                {
                    var size = Woff2Numbers.Read255(glyphStream);
                    writer.U16(size);
                    writer.Bytes(instructionStream.Bytes(size));
                }
                glyphs[index] = writer.ToArray();
                continue;
            }

            if (contourCount < 0) throw FontError.Damaged();

            var ends = new int[contourCount];
            var total = 0;
            for (int contour = 0; contour < contourCount; contour++)
            {
                total += Woff2Numbers.Read255(pointStream);
                if (total == 0 || total > 0xFFFF) throw FontError.Damaged();
                ends[contour] = total - 1;
            }

            var pointFlags = flagStream.Bytes(total);
            var xs = new int[total];
            var ys = new int[total];
            var onCurve = new bool[total];
            int x = 0, y = 0;
            for (int point = 0; point < total; point++)
            {
                var flag = pointFlags[point];
                onCurve[point] = (flag & 0x80) == 0;
                var (dx, dy) = ReadTriplet(glyphStream, flag & 0x7F);
                x += dx;
                y += dy;
                xs[point] = x;
                ys[point] = y;
            }

            var instructionLength = Woff2Numbers.Read255(glyphStream);
            var simple = new SimpleGlyph
            {
                EndPoints = ends,
                X = xs,
                Y = ys,
                OnCurve = onCurve,
                Instructions = instructionStream.Array(instructionLength),
                Overlap = overlap is not null && (overlap[index >> 3] & (0x80 >> (index & 7))) != 0,
            };
            glyphs[index] = simple.Encode(hasBox ? ReadBox(boxStream) : simple.ComputeBounds());
        }

        return (glyphs, indexFormat);
    }

    private static void WriteTriplet(FontWriter flags, FontWriter data, bool onCurve, int x, int y)
    {
        var absX = Math.Abs(x);
        var absY = Math.Abs(y);
        var onCurveBit = onCurve ? 0 : 0x80;
        var xSign = x < 0 ? 0 : 1;
        var ySign = y < 0 ? 0 : 1;
        var signs = xSign + 2 * ySign;

        if (x == 0 && absY < 1280)
        {
            flags.U8(onCurveBit + ((absY & 0xF00) >> 7) + ySign);
            data.U8(absY & 0xFF);
        }
        else if (y == 0 && absX < 1280)
        {
            flags.U8(onCurveBit + 10 + ((absX & 0xF00) >> 7) + xSign);
            data.U8(absX & 0xFF);
        }
        else if (absX < 65 && absY < 65)
        {
            flags.U8(onCurveBit + 20 + ((absX - 1) & 0x30) + (((absY - 1) & 0x30) >> 2) + signs);
            data.U8(((absX - 1) & 0xF) << 4 | ((absY - 1) & 0xF));
        }
        else if (absX < 769 && absY < 769)
        {
            flags.U8(onCurveBit + 84 + 12 * (((absX - 1) & 0x300) >> 8) + (((absY - 1) & 0x300) >> 6) + signs);
            data.U8((absX - 1) & 0xFF);
            data.U8((absY - 1) & 0xFF);
        }
        else if (absX < 4096 && absY < 4096)
        {
            flags.U8(onCurveBit + 120 + signs);
            data.U8(absX >> 4);
            data.U8((absX & 0xF) << 4 | absY >> 8);
            data.U8(absY & 0xFF);
        }
        else
        {
            if (absX > 0xFFFF || absY > 0xFFFF) throw FontError.Damaged();
            flags.U8(onCurveBit + 124 + signs);
            data.U8(absX >> 8);
            data.U8(absX & 0xFF);
            data.U8(absY >> 8);
            data.U8(absY & 0xFF);
        }
    }

    private static (int X, int Y) ReadTriplet(FontReader data, int flag)
    {
        if (flag < 10)
        {
            return (0, Signed(flag, ((flag & 14) << 7) + data.U8()));
        }
        if (flag < 20)
        {
            return (Signed(flag, (((flag - 10) & 14) << 7) + data.U8()), 0);
        }
        if (flag < 84)
        {
            var first = flag - 20;
            int second = data.U8();
            return (Signed(flag, 1 + (first & 0x30) + (second >> 4)), Signed(flag >> 1, 1 + ((first & 0x0C) << 2) + (second & 0x0F)));
        }
        if (flag < 120)
        {
            var first = flag - 84;
            int x = data.U8();
            int y = data.U8();
            return (Signed(flag, 1 + ((first / 12) << 8) + x), Signed(flag >> 1, 1 + (((first % 12) >> 2) << 8) + y));
        }
        if (flag < 124)
        {
            int a = data.U8();
            int b = data.U8();
            int c = data.U8();
            return (Signed(flag, (a << 4) + (b >> 4)), Signed(flag >> 1, ((b & 0x0F) << 8) + c));
        }
        {
            int a = data.U8();
            int b = data.U8();
            int c = data.U8();
            int d = data.U8();
            return (Signed(flag, (a << 8) + b), Signed(flag >> 1, (c << 8) + d));
        }
    }

    private static int Signed(int flag, int value) => (flag & 1) != 0 ? value : -value;

    private static void WriteBox(byte[] bitmap, FontWriter boxes, int index, Bounds bounds)
    {
        bitmap[index >> 3] |= (byte)(0x80 >> (index & 7));
        WriteBounds(boxes, bounds);
    }

    private static void WriteBounds(FontWriter writer, Bounds bounds)
    {
        writer.I16(bounds.XMin);
        writer.I16(bounds.YMin);
        writer.I16(bounds.XMax);
        writer.I16(bounds.YMax);
    }

    private static Bounds ReadBox(FontReader reader) => new(reader.I16(), reader.I16(), reader.I16(), reader.I16());
}
