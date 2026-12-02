using System.Buffers.Binary;
using Flect.Font.Glyphs;
using Flect.Font.Sfnt;

namespace Flect.Font.Tables;

internal static class FontHeaders
{
    public static void UpdateHead(SfntFont font, Bounds? bounds, int? indexFormat)
    {
        var head = (byte[])font.Get("head").Clone();
        if (head.Length < 54) throw FontError.Damaged();
        var box = bounds ?? Bounds.Empty;
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(36), (short)box.XMin);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(38), (short)box.YMin);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(40), (short)box.XMax);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(42), (short)box.YMax);
        if (indexFormat is { } format) BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), (short)format);
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(52), 0);
        font.Set("head", head);
    }

    public static void UpdateHorizontal(SfntFont font, HorizontalMetrics metrics, IReadOnlyList<Bounds?> bounds)
    {
        font.Set("hmtx", metrics.Encode());

        var hhea = (byte[])font.Get("hhea").Clone();
        if (hhea.Length < 36) throw FontError.Damaged();

        int advanceMax = 0, minLeft = int.MaxValue, minRight = int.MaxValue, maxExtent = int.MinValue;
        for (int index = 0; index < metrics.Advances.Length; index++)
        {
            advanceMax = Math.Max(advanceMax, metrics.Advances[index]);
            if (bounds[index] is not { } box) continue;
            var width = box.XMax - box.XMin;
            minLeft = Math.Min(minLeft, metrics.Bearings[index]);
            minRight = Math.Min(minRight, metrics.Advances[index] - metrics.Bearings[index] - width);
            maxExtent = Math.Max(maxExtent, metrics.Bearings[index] + width);
        }
        if (minLeft == int.MaxValue) minLeft = minRight = maxExtent = 0;

        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(10), (ushort)Math.Min(advanceMax, ushort.MaxValue));
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(12), Clamp(minLeft));
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(14), Clamp(minRight));
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(16), Clamp(maxExtent));
        font.Set("hhea", hhea);
    }

    public static void UpdateVertical(SfntFont font, IReadOnlyList<int?> oldTop, IReadOnlyList<Bounds?> bounds)
    {
        if (!font.Has("vhea") || !font.Has("vmtx")) return;

        var metrics = HorizontalMetrics.Read(font, "vhea", "vmtx");
        var origins = VerticalOrigins(font);
        for (int index = 0; index < metrics.Bearings.Length; index++)
        {
            if (bounds[index] is not { } box) continue;
            double origin;
            if (origins is not null) origin = origins(index);
            else if (oldTop[index] is { } top) origin = metrics.Bearings[index] + top;
            else continue;
            metrics.Bearings[index] = Clamp((int)Math.Round(origin) - box.YMax);
        }
        font.Set("vmtx", metrics.Encode());

        var vhea = (byte[])font.Get("vhea").Clone();
        if (vhea.Length < 36) throw FontError.Damaged();
        int minTop = int.MaxValue, minBottom = int.MaxValue, maxExtent = int.MinValue;
        for (int index = 0; index < metrics.Bearings.Length; index++)
        {
            if (bounds[index] is not { } box) continue;
            var height = box.YMax - box.YMin;
            minTop = Math.Min(minTop, metrics.Bearings[index]);
            minBottom = Math.Min(minBottom, metrics.Advances[index] - metrics.Bearings[index] - height);
            maxExtent = Math.Max(maxExtent, metrics.Bearings[index] + height);
        }
        if (minTop == int.MaxValue) minTop = minBottom = maxExtent = 0;
        BinaryPrimitives.WriteInt16BigEndian(vhea.AsSpan(12), Clamp(minTop));
        BinaryPrimitives.WriteInt16BigEndian(vhea.AsSpan(14), Clamp(minBottom));
        BinaryPrimitives.WriteInt16BigEndian(vhea.AsSpan(16), Clamp(maxExtent));
        font.Set("vhea", vhea);
    }

    public static byte[] CffMaxp(int count)
    {
        var writer = new FontWriter(6);
        writer.U32(0x00005000);
        writer.U16(count);
        return writer.ToArray();
    }

    public static byte[] TrueTypeMaxp(int count, int maxPoints, int maxContours)
    {
        var writer = new FontWriter(32);
        writer.U32(0x00010000);
        writer.U16(count);
        writer.U16(maxPoints);
        writer.U16(maxContours);
        writer.U16(0);
        writer.U16(0);
        writer.U16(2);
        writer.Zeros(16);
        return writer.ToArray();
    }

    public static short Clamp(int value) => (short)Math.Clamp(value, short.MinValue, short.MaxValue);

    private static Func<int, double>? VerticalOrigins(SfntFont font)
    {
        var vorg = font.Find("VORG");
        if (vorg is null || vorg.Length < 8) return null;
        var reader = new FontReader(vorg);
        reader.U16();
        reader.U16();
        int fallback = reader.I16();
        int count = reader.U16();
        var map = new Dictionary<int, int>(count);
        for (int index = 0; index < count && reader.Remaining >= 4; index++) map[reader.U16()] = reader.I16();
        return glyph => map.TryGetValue(glyph, out var value) ? value : fallback;
    }
}
