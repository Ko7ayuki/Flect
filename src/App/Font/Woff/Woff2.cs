using System.Buffers.Binary;
using System.IO.Compression;
using Flect.Font.Glyphs;
using Flect.Font.Sfnt;
using Flect.Font.Tables;

namespace Flect.Font.Woff;

internal static class Woff2
{
    public const uint Signature = 0x774F4632;

    private const int HeaderSize = 48;
    private const int NullTransform = 0;
    private const int GlyfNullTransform = 3;
    private const int HmtxTransform = 1;
    private const int LosslessFlag = 0x0800;
    private const int FastQuality = 9;
    private const int BestQuality = 11;
    private const int BrotliWindow = 24;
    private const long MaxDecodedSize = 512L * 1024 * 1024;

    private sealed record Entry(string Tag, int Version, uint OriginalLength, uint StoredLength, bool Transformed);

    public static SfntFont Decode(byte[] data)
    {
        var reader = new FontReader(data);
        if (reader.U32() != Signature) throw FontError.Damaged();

        var flavor = reader.U32();
        if (flavor == FontCollection.Signature) throw FontError.Unsupported("msg.fontWebCollection");
        if (!SfntFont.IsSfntVersion(flavor)) throw FontError.Damaged();

        reader.U32();
        int count = reader.U16();
        reader.U16();
        reader.U32();
        var compressedLength = reader.U32();
        reader.Skip(HeaderSize - 24);

        var entries = new List<Entry>(count);
        long decodedLength = 0;
        for (int index = 0; index < count; index++)
        {
            int flags = reader.U8();
            var tagIndex = flags & 0x3F;
            var tag = tagIndex == Woff2Tags.Arbitrary ? SfntFont.Tag(reader.U32()) : Woff2Tags.Name(tagIndex);
            var version = flags >> 6;
            var original = Woff2Numbers.ReadBase128(reader);
            var transformed = tag is "glyf" or "loca" ? version != GlyfNullTransform : version != NullTransform;
            var stored = transformed ? Woff2Numbers.ReadBase128(reader) : original;
            if (transformed && tag != "glyf" && tag != "loca" && !(tag == "hmtx" && version == HmtxTransform)) throw FontError.Damaged();
            if (transformed && tag == "loca" && stored != 0) throw FontError.Damaged();
            entries.Add(new Entry(tag, version, original, stored, transformed));
            decodedLength += stored;
        }

        if (decodedLength > MaxDecodedSize || compressedLength > (uint)reader.Remaining) throw FontError.Damaged();
        var stream = Inflate(reader.Bytes((int)compressedLength), (int)decodedLength);

        var font = new SfntFont { Version = flavor == SfntFont.AppleVersion ? SfntFont.TrueTypeVersion : flavor };
        var slices = new Dictionary<string, (int Offset, int Length)>(StringComparer.Ordinal);
        var position = 0;
        foreach (var entry in entries)
        {
            slices[entry.Tag] = (position, (int)entry.StoredLength);
            position += (int)entry.StoredLength;
        }

        foreach (var entry in entries.Where(entry => !entry.Transformed))
        {
            var (offset, length) = slices[entry.Tag];
            font.Tables[entry.Tag] = stream.AsSpan(offset, length).ToArray();
        }

        var glyfEntry = entries.FirstOrDefault(entry => entry.Tag == "glyf");
        var locaEntry = entries.FirstOrDefault(entry => entry.Tag == "loca");
        if (glyfEntry is not null && glyfEntry.Transformed)
        {
            if (locaEntry is null || !locaEntry.Transformed) throw FontError.Damaged();
            var (offset, length) = slices["glyf"];
            var (glyphs, indexFormat) = Woff2Glyf.Reconstruct(new FontReader(stream, offset, length));
            var (glyf, loca) = GlyfTable.Join(glyphs, indexFormat);
            font.Tables["glyf"] = glyf;
            font.Tables["loca"] = loca;
        }

        var hmtxEntry = entries.FirstOrDefault(entry => entry.Tag == "hmtx");
        if (hmtxEntry is not null && hmtxEntry.Transformed)
        {
            var (offset, length) = slices["hmtx"];
            font.Tables["hmtx"] = ReconstructMetrics(font, new FontReader(stream, offset, length));
        }

        return font;
    }

    public static byte[] Encode(SfntFont source, Woff2Compression compression = Woff2Compression.Fast)
    {
        var font = source.Clone();
        font.Remove("DSIG");
        SetLosslessFlag(font);

        byte[]? glyfData = null;
        byte[]? hmtxData = null;
        if (font.HasTrueTypeOutlines)
        {
            var glyphs = GlyfTable.Split(font);
            var format = GlyfTable.ChooseFormat(glyphs);
            if (format != GlyfTable.IndexFormat(font)) SetIndexFormat(font, format);
            var (glyf, loca) = GlyfTable.Join(glyphs, format);
            font.Tables["glyf"] = glyf;
            font.Tables["loca"] = loca;
            glyfData = Woff2Glyf.Transform(glyphs, format);
            hmtxData = TransformMetrics(font, glyphs);
        }

        font = SfntFont.Normalize(font);

        var order = font.Tables.Keys.Where(tag => tag != "loca").ToList();
        if (font.Has("loca"))
        {
            var glyfIndex = order.IndexOf("glyf");
            order.Insert(glyfIndex < 0 ? order.Count : glyfIndex + 1, "loca");
        }

        var directory = new FontWriter(order.Count * 10);
        var stream = new MemoryStream();
        foreach (var tag in order)
        {
            var table = font.Tables[tag];
            var tagIndex = Woff2Tags.IndexOf(tag);

            byte[]? payload = tag switch
            {
                "glyf" => glyfData,
                "loca" when glyfData is not null => [],
                "hmtx" => hmtxData,
                _ => null,
            };

            int version = tag switch
            {
                "glyf" or "loca" => payload is null ? GlyfNullTransform : NullTransform,
                "hmtx" => payload is null ? NullTransform : HmtxTransform,
                _ => NullTransform,
            };

            directory.U8(tagIndex | version << 6);
            if (tagIndex == Woff2Tags.Arbitrary) directory.U32(SfntFont.TagValue(tag));
            Woff2Numbers.WriteBase128(directory, (uint)table.Length);
            if (payload is not null) Woff2Numbers.WriteBase128(directory, (uint)payload.Length);
            stream.Write(payload ?? table);
        }

        var compressed = Deflate(stream.ToArray(), compression == Woff2Compression.Best ? BestQuality : FastQuality);
        var totalSfntSize = 12 + 16 * font.Tables.Count + font.Tables.Values.Sum(table => (table.Length + 3L) & ~3L);

        var length = (HeaderSize + directory.Length + compressed.Length + 3) & ~3;
        var writer = new FontWriter(length);
        writer.U32(Signature);
        writer.U32(font.Version);
        writer.U32((uint)length);
        writer.U16(order.Count);
        writer.U16(0);
        writer.U32((uint)totalSfntSize);
        writer.U32((uint)compressed.Length);
        writer.U16(1);
        writer.U16(0);
        writer.Zeros(20);
        writer.Bytes(directory.Written);
        writer.Bytes(compressed);
        writer.Align(4);
        return writer.ToArray();
    }

    private static byte[]? TransformMetrics(SfntFont font, IReadOnlyList<byte[]> glyphs)
    {
        if (!font.Has("hmtx") || !font.Has("hhea")) return null;
        var metrics = HorizontalMetrics.Read(font);

        var proportional = true;
        var monospaced = true;
        for (int index = 0; index < metrics.Advances.Length; index++)
        {
            var xMin = index < glyphs.Count ? GlyfTable.StoredBounds(glyphs[index]).XMin : 0;
            if (metrics.Bearings[index] == xMin) continue;
            if (index < metrics.LongCount) proportional = false;
            else monospaced = false;
        }
        if (metrics.LongCount == metrics.Advances.Length) monospaced = false;
        if (!proportional && !monospaced) return null;

        var writer = new FontWriter(1 + metrics.Advances.Length * 4);
        writer.U8((proportional ? 1 : 0) | (monospaced ? 2 : 0));
        for (int index = 0; index < metrics.LongCount; index++) writer.U16(metrics.Advances[index]);
        if (!proportional)
        {
            for (int index = 0; index < metrics.LongCount; index++) writer.I16(metrics.Bearings[index]);
        }
        if (!monospaced)
        {
            for (int index = metrics.LongCount; index < metrics.Advances.Length; index++) writer.I16(metrics.Bearings[index]);
        }
        return writer.ToArray();
    }

    private static byte[] ReconstructMetrics(SfntFont font, FontReader reader)
    {
        int flags = reader.U8();
        if ((flags & 3) == 0 || (flags & ~3) != 0) throw FontError.Damaged();

        var count = font.GlyphCount;
        var longCount = HorizontalMetrics.LongMetricCount(font);
        if (longCount < 1 || longCount > count) throw FontError.Damaged();

        var glyphs = font.HasTrueTypeOutlines ? GlyfTable.Split(font) : throw FontError.Damaged();
        var advances = new int[count];
        var bearings = new int[count];
        for (int index = 0; index < longCount; index++) advances[index] = reader.U16();
        for (int index = longCount; index < count; index++) advances[index] = advances[longCount - 1];

        for (int index = 0; index < longCount; index++)
        {
            bearings[index] = (flags & 1) != 0 ? GlyfTable.StoredBounds(glyphs[index]).XMin : reader.I16();
        }
        for (int index = longCount; index < count; index++)
        {
            bearings[index] = (flags & 2) != 0 ? GlyfTable.StoredBounds(glyphs[index]).XMin : reader.I16();
        }

        return new HorizontalMetrics(advances, bearings, longCount).Encode();
    }

    private static void SetLosslessFlag(SfntFont font)
    {
        var head = (byte[])font.Get("head").Clone();
        if (head.Length < 54) throw FontError.Damaged();
        var flags = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(16));
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(16), (ushort)(flags | LosslessFlag));
        font.Tables["head"] = head;
    }

    private static void SetIndexFormat(SfntFont font, int format)
    {
        var head = (byte[])font.Get("head").Clone();
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), (short)format);
        font.Tables["head"] = head;
    }

    private static byte[] Inflate(ReadOnlySpan<byte> compressed, int expected)
    {
        var output = new byte[expected + 1];
        using var decoder = new BrotliDecoder();
        var status = decoder.Decompress(compressed, output, out var consumed, out var written);
        if (status != System.Buffers.OperationStatus.Done || consumed != compressed.Length || written != expected) throw FontError.Damaged();
        return output.AsSpan(0, expected).ToArray();
    }

    private static byte[] Deflate(byte[] data, int quality)
    {
        var output = new byte[BrotliEncoder.GetMaxCompressedLength(data.Length)];
        if (!BrotliEncoder.TryCompress(data, output, out var written, quality, BrotliWindow)) throw FontError.Damaged();
        return output.AsSpan(0, written).ToArray();
    }
}
