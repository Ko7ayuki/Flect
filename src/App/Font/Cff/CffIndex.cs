using Flect.Font.Sfnt;

namespace Flect.Font.Cff;

internal sealed class CffIndex
{
    private readonly byte[] _data;
    private readonly int[] _offsets;

    private CffIndex(byte[] data, int[] offsets)
    {
        _data = data;
        _offsets = offsets;
    }

    public static readonly CffIndex Empty = new([], [0]);

    public int Count => _offsets.Length - 1;

    public ReadOnlySpan<byte> this[int index] => _data.AsSpan(_offsets[index], _offsets[index + 1] - _offsets[index]);

    public byte[] Array(int index) => this[index].ToArray();

    public static CffIndex Read(FontReader reader)
    {
        int count = reader.U16();
        if (count == 0) return Empty;

        int size = reader.U8();
        if (size is < 1 or > 4) throw FontError.Damaged();

        var raw = new uint[count + 1];
        for (int index = 0; index <= count; index++) raw[index] = reader.Offset(size);

        var dataStart = reader.Position - 1;
        var offsets = new int[count + 1];
        for (int index = 0; index <= count; index++)
        {
            if (raw[index] < 1 || (index > 0 && raw[index] < raw[index - 1])) throw FontError.Damaged();
            var absolute = dataStart + (long)raw[index];
            if (absolute > reader.End) throw FontError.Damaged();
            offsets[index] = (int)absolute;
        }

        reader.Position = offsets[count];
        return new CffIndex(reader.Data, offsets);
    }

    public static void Write(FontWriter writer, IReadOnlyList<byte[]> items)
    {
        writer.U16(items.Count);
        if (items.Count == 0) return;

        long total = 1;
        foreach (var item in items) total += item.Length;
        var size = total <= 0xFF ? 1 : total <= 0xFFFF ? 2 : total <= 0xFFFFFF ? 3 : 4;
        writer.U8(size);

        uint offset = 1;
        writer.Offset(offset, size);
        foreach (var item in items)
        {
            offset += (uint)item.Length;
            writer.Offset(offset, size);
        }
        foreach (var item in items) writer.Bytes(item);
    }

    public static int Size(IReadOnlyList<byte[]> items)
    {
        if (items.Count == 0) return 2;
        long total = 1;
        foreach (var item in items) total += item.Length;
        var size = total <= 0xFF ? 1 : total <= 0xFFFF ? 2 : total <= 0xFFFFFF ? 3 : 4;
        return (int)(3 + (items.Count + 1) * size + total - 1);
    }
}
