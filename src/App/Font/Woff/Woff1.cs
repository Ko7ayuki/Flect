using System.IO.Compression;
using Flect.Font.Sfnt;

namespace Flect.Font.Woff;

internal static class Woff1
{
    public const uint Signature = 0x774F4646;

    private const int HeaderSize = 44;
    private const int EntrySize = 20;

    public static SfntFont Decode(byte[] data)
    {
        var reader = new FontReader(data);
        if (reader.U32() != Signature) throw FontError.Damaged();

        var flavor = reader.U32();
        if (flavor == FontCollection.Signature) throw FontError.Unsupported("msg.fontWebCollection");
        if (!SfntFont.IsSfntVersion(flavor)) throw FontError.Damaged();

        reader.U32();
        int count = reader.U16();
        reader.Skip(HeaderSize - 14);

        var font = new SfntFont { Version = flavor == SfntFont.AppleVersion ? SfntFont.TrueTypeVersion : flavor };
        for (int index = 0; index < count; index++)
        {
            var tag = SfntFont.Tag(reader.U32());
            var offset = reader.U32();
            var compressed = reader.U32();
            var original = reader.U32();
            reader.U32();

            if (compressed > original || (ulong)offset + compressed > (ulong)data.Length) throw FontError.Damaged();
            font.Tables[tag] = compressed == original
                ? data.AsSpan((int)offset, (int)original).ToArray()
                : Inflate(data, (int)offset, (int)compressed, (int)original);
        }
        return font;
    }

    public static byte[] Encode(SfntFont source)
    {
        var font = SfntFont.Normalize(source);
        var tags = font.Tables.Keys.ToList();
        var count = tags.Count;

        var writer = new FontWriter(HeaderSize + EntrySize * count + font.Tables.Values.Sum(table => table.Length + 3));
        writer.U32(Signature);
        writer.U32(font.Version);
        var lengthAt = writer.Length;
        writer.U32(0);
        writer.U16(count);
        writer.U16(0);
        writer.U32((uint)(12 + 16 * count + font.Tables.Values.Sum(table => (table.Length + 3L) & ~3L)));
        writer.U16(1);
        writer.U16(0);
        writer.Zeros(20);

        var directory = writer.Length;
        writer.Zeros(EntrySize * count);

        for (int index = 0; index < count; index++)
        {
            var table = font.Tables[tags[index]];
            var packed = Deflate(table);
            var stored = packed.Length < table.Length ? packed : table;

            var entry = directory + EntrySize * index;
            writer.SetU32(entry, SfntFont.TagValue(tags[index]));
            writer.SetU32(entry + 4, (uint)writer.Length);
            writer.SetU32(entry + 8, (uint)stored.Length);
            writer.SetU32(entry + 12, (uint)table.Length);
            writer.SetU32(entry + 16, SfntFont.Checksum(table));

            writer.Bytes(stored);
            writer.Align(4);
        }

        writer.SetU32(lengthAt, (uint)writer.Length);
        return writer.ToArray();
    }

    private static byte[] Inflate(byte[] data, int offset, int length, int expected)
    {
        try
        {
            using var input = new MemoryStream(data, offset, length, writable: false);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            var output = new byte[expected];
            zlib.ReadExactly(output);
            if (zlib.ReadByte() != -1) throw FontError.Damaged();
            return output;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw FontError.Damaged();
        }
    }

    private static byte[] Deflate(byte[] table)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(table);
        }
        return output.ToArray();
    }
}
