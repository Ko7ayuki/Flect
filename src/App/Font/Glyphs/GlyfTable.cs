using System.Buffers.Binary;
using Flect.Font.Sfnt;

namespace Flect.Font.Glyphs;

internal static class GlyfTable
{
    public const int ShortFormat = 0;
    public const int LongFormat = 1;

    private const int ShortLimit = 0x1FFFE;

    public static int IndexFormat(SfntFont font)
    {
        var head = font.Get("head");
        if (head.Length < 54) throw FontError.Damaged();
        return BinaryPrimitives.ReadInt16BigEndian(head.AsSpan(50)) == 0 ? ShortFormat : LongFormat;
    }

    public static byte[][] Split(SfntFont font)
    {
        var glyf = font.Get("glyf");
        var loca = font.Get("loca");
        var count = font.GlyphCount;
        var format = IndexFormat(font);
        var unit = format == ShortFormat ? 2 : 4;
        if (loca.Length < (count + 1) * unit) throw FontError.Damaged();

        var glyphs = new byte[count][];
        for (int index = 0; index < count; index++)
        {
            long start = Offset(loca, format, index);
            long end = Offset(loca, format, index + 1);
            glyphs[index] = start < end && end <= glyf.Length ? glyf.AsSpan((int)start, (int)(end - start)).ToArray() : [];
        }
        return glyphs;
    }

    public static int ChooseFormat(IReadOnlyList<byte[]> glyphs)
    {
        long total = 0;
        foreach (var glyph in glyphs) total += (glyph.Length + 1) & ~1;
        return total <= ShortLimit ? ShortFormat : LongFormat;
    }

    public static (byte[] Glyf, byte[] Loca) Join(IReadOnlyList<byte[]> glyphs, int format)
    {
        var alignment = format == ShortFormat ? 2 : 4;
        var glyf = new FontWriter(glyphs.Sum(glyph => glyph.Length + alignment));
        var loca = new FontWriter((glyphs.Count + 1) * alignment);
        foreach (var glyph in glyphs)
        {
            WriteOffset(loca, format, glyf.Length);
            glyf.Bytes(glyph);
            glyf.Align(alignment);
        }
        WriteOffset(loca, format, glyf.Length);
        return (glyf.ToArray(), loca.ToArray());
    }

    public static int Contours(byte[] glyph) => glyph.Length < 10 ? 0 : BinaryPrimitives.ReadInt16BigEndian(glyph);

    public static Bounds StoredBounds(byte[] glyph)
    {
        if (glyph.Length < 10) return Bounds.Empty;
        var span = glyph.AsSpan();
        return new Bounds(
            BinaryPrimitives.ReadInt16BigEndian(span[2..]),
            BinaryPrimitives.ReadInt16BigEndian(span[4..]),
            BinaryPrimitives.ReadInt16BigEndian(span[6..]),
            BinaryPrimitives.ReadInt16BigEndian(span[8..]));
    }

    private static long Offset(byte[] loca, int format, int index) => format == ShortFormat
        ? BinaryPrimitives.ReadUInt16BigEndian(loca.AsSpan(index * 2)) * 2L
        : BinaryPrimitives.ReadUInt32BigEndian(loca.AsSpan(index * 4));

    private static void WriteOffset(FontWriter loca, int format, int offset)
    {
        if (format == ShortFormat)
        {
            if (offset > ShortLimit) throw FontError.Damaged();
            loca.U16(offset / 2);
        }
        else
        {
            loca.U32((uint)offset);
        }
    }
}
