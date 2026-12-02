using System.Buffers.Binary;

namespace Flect.Font.Sfnt;

internal sealed class FontReader
{
    private readonly byte[] _data;
    private readonly int _end;

    public FontReader(byte[] data, int start = 0, int? length = null)
    {
        _data = data;
        if (start < 0 || start > data.Length) throw FontError.Damaged();
        var end = length is { } count ? (long)start + count : data.Length;
        if (end > data.Length || end < start) throw FontError.Damaged();
        _end = (int)end;
        Position = start;
    }

    public byte[] Data => _data;

    public int Position { get; set; }

    public int End => _end;

    public int Remaining => _end - Position;

    public byte U8()
    {
        Need(1);
        return _data[Position++];
    }

    public sbyte I8() => (sbyte)U8();

    public ushort U16()
    {
        Need(2);
        var value = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(Position));
        Position += 2;
        return value;
    }

    public short I16() => (short)U16();

    public uint U24()
    {
        Need(3);
        var value = (uint)(_data[Position] << 16 | _data[Position + 1] << 8 | _data[Position + 2]);
        Position += 3;
        return value;
    }

    public uint U32()
    {
        Need(4);
        var value = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(Position));
        Position += 4;
        return value;
    }

    public int I32() => (int)U32();

    public uint Offset(int size) => size switch
    {
        1 => U8(),
        2 => U16(),
        3 => U24(),
        4 => U32(),
        _ => throw FontError.Damaged(),
    };

    public ReadOnlySpan<byte> Bytes(int count)
    {
        Need(count);
        var span = _data.AsSpan(Position, count);
        Position += count;
        return span;
    }

    public byte[] Array(int count) => Bytes(count).ToArray();

    public void Skip(int count)
    {
        Need(count);
        Position += count;
    }

    public FontReader Take(int count)
    {
        Need(count);
        var slice = new FontReader(_data, Position, count);
        Position += count;
        return slice;
    }

    public FontReader At(long offset, long length)
    {
        if (offset < 0 || length < 0 || offset + length > _data.Length) throw FontError.Damaged();
        return new FontReader(_data, (int)offset, (int)length);
    }

    private void Need(int count)
    {
        if (count < 0 || Position > _end - count) throw FontError.Damaged();
    }
}
