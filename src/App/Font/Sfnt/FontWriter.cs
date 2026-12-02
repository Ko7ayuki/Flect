using System.Buffers.Binary;

namespace Flect.Font.Sfnt;

internal sealed class FontWriter(int capacity = 256)
{
    private byte[] _buffer = new byte[Math.Max(16, capacity)];
    private int _length;

    public int Length => _length;

    public ReadOnlySpan<byte> Written => _buffer.AsSpan(0, _length);

    public void U8(int value)
    {
        Grow(1);
        _buffer[_length++] = (byte)value;
    }

    public void I8(int value) => U8((byte)(sbyte)value);

    public void U16(int value)
    {
        Grow(2);
        BinaryPrimitives.WriteUInt16BigEndian(_buffer.AsSpan(_length), (ushort)value);
        _length += 2;
    }

    public void I16(int value)
    {
        if (value is < short.MinValue or > short.MaxValue) throw FontError.Damaged();
        U16((ushort)(short)value);
    }

    public void U24(uint value)
    {
        Grow(3);
        _buffer[_length++] = (byte)(value >> 16);
        _buffer[_length++] = (byte)(value >> 8);
        _buffer[_length++] = (byte)value;
    }

    public void U32(uint value)
    {
        Grow(4);
        BinaryPrimitives.WriteUInt32BigEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    public void I32(int value) => U32((uint)value);

    public void Offset(uint value, int size)
    {
        switch (size)
        {
            case 1: U8((int)value); break;
            case 2: U16((int)value); break;
            case 3: U24(value); break;
            default: U32(value); break;
        }
    }

    public void Bytes(ReadOnlySpan<byte> data)
    {
        Grow(data.Length);
        data.CopyTo(_buffer.AsSpan(_length));
        _length += data.Length;
    }

    public void Zeros(int count)
    {
        Grow(count);
        _buffer.AsSpan(_length, count).Clear();
        _length += count;
    }

    public void Align(int boundary)
    {
        var remainder = _length % boundary;
        if (remainder != 0) Zeros(boundary - remainder);
    }

    public void SetU16(int at, int value) => BinaryPrimitives.WriteUInt16BigEndian(_buffer.AsSpan(at), (ushort)value);

    public void SetU32(int at, uint value) => BinaryPrimitives.WriteUInt32BigEndian(_buffer.AsSpan(at), value);

    public byte[] ToArray() => _buffer.AsSpan(0, _length).ToArray();

    private void Grow(int count)
    {
        if (_length + count <= _buffer.Length) return;
        var size = _buffer.Length;
        while (size < _length + count) size = checked(size * 2);
        Array.Resize(ref _buffer, size);
    }
}
