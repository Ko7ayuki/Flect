using System.Buffers.Binary;

namespace Flect.Font.Sfnt;

internal sealed class SfntFont
{
    public const uint TrueTypeVersion = 0x00010000;
    public const uint AppleVersion = 0x74727565;
    public const uint CffVersion = 0x4F54544F;

    private const uint ChecksumMagic = 0xB1B0AFBA;

    public uint Version { get; set; } = TrueTypeVersion;

    public SortedDictionary<string, byte[]> Tables { get; } = new(StringComparer.Ordinal);

    public bool Has(string tag) => Tables.ContainsKey(tag);

    public byte[]? Find(string tag) => Tables.TryGetValue(tag, out var table) ? table : null;

    public byte[] Get(string tag) => Find(tag) ?? throw FontError.Damaged();

    public void Set(string tag, byte[] data) => Tables[tag] = data;

    public void Remove(params string[] tags)
    {
        foreach (var tag in tags) Tables.Remove(tag);
    }

    public bool HasTrueTypeOutlines => Has("glyf") && Has("loca");

    public bool HasCffOutlines => Has("CFF ");

    public bool IsVariable => Has("fvar") || Has("gvar") || Has("CFF2");

    public int GlyphCount
    {
        get
        {
            var maxp = Get("maxp");
            if (maxp.Length < 6) throw FontError.Damaged();
            return BinaryPrimitives.ReadUInt16BigEndian(maxp.AsSpan(4));
        }
    }

    public int UnitsPerEm
    {
        get
        {
            var head = Get("head");
            if (head.Length < 54) throw FontError.Damaged();
            int units = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(18));
            return units is >= 16 and <= 16384 ? units : 1000;
        }
    }

    public SfntFont Clone()
    {
        var copy = new SfntFont { Version = Version };
        foreach (var (tag, data) in Tables) copy.Tables[tag] = data;
        return copy;
    }

    public static bool IsSfntVersion(uint version) => version is TrueTypeVersion or AppleVersion or CffVersion;

    public static SfntFont Read(byte[] data, int offset = 0)
    {
        var reader = new FontReader(data, offset);
        var version = reader.U32();
        if (!IsSfntVersion(version)) throw FontError.Damaged();

        int count = reader.U16();
        reader.Skip(6);

        var font = new SfntFont { Version = version == AppleVersion ? TrueTypeVersion : version };
        for (int index = 0; index < count; index++)
        {
            var tag = Tag(reader.U32());
            reader.U32();
            var start = reader.U32();
            var length = reader.U32();
            if ((ulong)start + length > (ulong)data.Length) throw FontError.Damaged();
            font.Tables[tag] = data.AsSpan((int)start, (int)length).ToArray();
        }
        return font;
    }

    public byte[] Write()
    {
        var tags = Tables.Keys.ToList();
        var count = tags.Count;
        var (searchRange, entrySelector, rangeShift) = SearchParameters(count, 16);

        var writer = new FontWriter(12 + 16 * count + Tables.Values.Sum(table => table.Length + 3));
        writer.U32(Version);
        writer.U16(count);
        writer.U16(searchRange);
        writer.U16(entrySelector);
        writer.U16(rangeShift);

        var directory = writer.Length;
        writer.Zeros(16 * count);

        var headOffset = -1;
        for (int index = 0; index < count; index++)
        {
            var tag = tags[index];
            var data = Tables[tag];
            if (tag == "head" && data.Length >= 12)
            {
                data = (byte[])data.Clone();
                data.AsSpan(8, 4).Clear();
            }

            var start = writer.Length;
            if (tag == "head") headOffset = start;
            writer.Bytes(data);
            writer.Align(4);

            var entry = directory + 16 * index;
            writer.SetU32(entry, TagValue(tag));
            writer.SetU32(entry + 4, Checksum(data));
            writer.SetU32(entry + 8, (uint)start);
            writer.SetU32(entry + 12, (uint)data.Length);
        }

        var bytes = writer.ToArray();
        if (headOffset >= 0 && Tables["head"].Length >= 12)
        {
            var adjustment = unchecked(ChecksumMagic - Checksum(bytes));
            BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(headOffset + 8), adjustment);
        }
        return bytes;
    }

    public static SfntFont Normalize(SfntFont font) => Read(font.Write());

    public static uint Checksum(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        var whole = data.Length & ~3;
        for (int index = 0; index < whole; index += 4)
        {
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(data[index..]));
        }
        if (whole < data.Length)
        {
            Span<byte> tail = stackalloc byte[4];
            tail.Clear();
            data[whole..].CopyTo(tail);
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(tail));
        }
        return sum;
    }

    public static (int SearchRange, int EntrySelector, int RangeShift) SearchParameters(int count, int unit)
    {
        var selector = 0;
        while (1 << (selector + 1) <= count) selector++;
        var range = count == 0 ? 0 : (1 << selector) * unit;
        return (range, count == 0 ? 0 : selector, count * unit - range);
    }

    public static string Tag(uint value) => string.Create(4, value, static (span, tag) =>
    {
        span[0] = (char)(byte)(tag >> 24);
        span[1] = (char)(byte)(tag >> 16);
        span[2] = (char)(byte)(tag >> 8);
        span[3] = (char)(byte)tag;
    });

    public static uint TagValue(string tag)
    {
        if (tag.Length != 4) throw FontError.Damaged();
        return (uint)((byte)tag[0] << 24 | (byte)tag[1] << 16 | (byte)tag[2] << 8 | (byte)tag[3]);
    }
}
