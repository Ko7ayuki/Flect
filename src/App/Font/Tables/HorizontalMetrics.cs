using System.Buffers.Binary;
using Flect.Font.Sfnt;

namespace Flect.Font.Tables;

internal sealed class HorizontalMetrics(int[] advances, int[] bearings, int longCount)
{
    public int[] Advances { get; } = advances;
    public int[] Bearings { get; } = bearings;
    public int LongCount { get; } = longCount;

    public static int LongMetricCount(SfntFont font) => LongMetricCount(font, "hhea");

    public static int LongMetricCount(SfntFont font, string header)
    {
        var table = font.Get(header);
        if (table.Length < 36) throw FontError.Damaged();
        return BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(34));
    }

    public static HorizontalMetrics Read(SfntFont font) => Read(font, "hhea", "hmtx");

    public static HorizontalMetrics Read(SfntFont font, string header, string metrics)
    {
        var count = font.GlyphCount;
        var longCount = Math.Min(LongMetricCount(font, header), count);
        if (longCount < 1 && count > 0) throw FontError.Damaged();

        var reader = new FontReader(font.Get(metrics));
        var advances = new int[count];
        var bearings = new int[count];
        for (int index = 0; index < longCount; index++)
        {
            advances[index] = reader.U16();
            bearings[index] = reader.I16();
        }
        for (int index = longCount; index < count; index++)
        {
            advances[index] = advances[longCount - 1];
            bearings[index] = reader.Remaining >= 2 ? reader.I16() : 0;
        }
        return new HorizontalMetrics(advances, bearings, longCount);
    }

    public byte[] Encode()
    {
        var writer = new FontWriter(LongCount * 4 + (Advances.Length - LongCount) * 2);
        for (int index = 0; index < LongCount; index++)
        {
            writer.U16(Advances[index]);
            writer.I16(Bearings[index]);
        }
        for (int index = LongCount; index < Advances.Length; index++) writer.I16(Bearings[index]);
        return writer.ToArray();
    }
}
