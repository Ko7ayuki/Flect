using Flect.Font.Sfnt;

namespace Flect.Font.Woff;

internal static class Woff2Numbers
{
    private const int WordCode = 253;
    private const int OneMoreByteCode2 = 254;
    private const int OneMoreByteCode1 = 255;
    private const int LowestUCode = 253;

    public static uint ReadBase128(FontReader reader)
    {
        uint value = 0;
        for (int index = 0; index < 5; index++)
        {
            var current = reader.U8();
            if (index == 0 && current == 0x80) throw FontError.Damaged();
            if ((value & 0xFE000000) != 0) throw FontError.Damaged();
            value = value << 7 | (uint)(current & 0x7F);
            if ((current & 0x80) == 0) return value;
        }
        throw FontError.Damaged();
    }

    public static void WriteBase128(FontWriter writer, uint value)
    {
        var size = 1;
        for (var rest = value >> 7; rest != 0; rest >>= 7) size++;
        for (int index = size - 1; index >= 0; index--)
        {
            var part = (int)(value >> (7 * index)) & 0x7F;
            writer.U8(index > 0 ? part | 0x80 : part);
        }
    }

    public static int Read255(FontReader reader)
    {
        int code = reader.U8();
        return code switch
        {
            WordCode => reader.U16(),
            OneMoreByteCode1 => reader.U8() + LowestUCode,
            OneMoreByteCode2 => reader.U8() + LowestUCode * 2,
            _ => code,
        };
    }

    public static void Write255(FontWriter writer, int value)
    {
        if (value < LowestUCode)
        {
            writer.U8(value);
        }
        else if (value < LowestUCode * 2)
        {
            writer.U8(OneMoreByteCode1);
            writer.U8(value - LowestUCode);
        }
        else if (value < LowestUCode * 3)
        {
            writer.U8(OneMoreByteCode2);
            writer.U8(value - LowestUCode * 2);
        }
        else
        {
            writer.U8(WordCode);
            writer.U16(value);
        }
    }
}
