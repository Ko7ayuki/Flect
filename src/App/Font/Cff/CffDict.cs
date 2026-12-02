using System.Globalization;
using System.Text;
using Flect.Font.Sfnt;

namespace Flect.Font.Cff;

internal sealed class CffDict
{
    public const int Version = 0;
    public const int Notice = 1;
    public const int FullName = 2;
    public const int FamilyName = 3;
    public const int Weight = 4;
    public const int FontBBox = 5;
    public const int Charset = 15;
    public const int Encoding = 16;
    public const int CharStrings = 17;
    public const int Private = 18;
    public const int Subrs = 19;
    public const int DefaultWidthX = 20;
    public const int NominalWidthX = 21;
    public const int CharstringType = 1206;
    public const int FontMatrix = 1207;
    public const int Ros = 1230;
    public const int CidCount = 1234;
    public const int FdArray = 1236;
    public const int FdSelect = 1237;
    public const int FontName = 1238;

    private readonly Dictionary<int, double[]> _entries = [];

    public static CffDict Parse(ReadOnlySpan<byte> data)
    {
        var dict = new CffDict();
        var operands = new List<double>();
        for (int index = 0; index < data.Length;)
        {
            int b0 = data[index];
            if (b0 <= 21)
            {
                var op = b0;
                index++;
                if (b0 == 12)
                {
                    if (index >= data.Length) throw FontError.Damaged();
                    op = 1200 + data[index++];
                }
                dict._entries[op] = [.. operands];
                operands.Clear();
            }
            else if (b0 == 28)
            {
                Need(data, index, 3);
                operands.Add((short)(data[index + 1] << 8 | data[index + 2]));
                index += 3;
            }
            else if (b0 == 29)
            {
                Need(data, index, 5);
                operands.Add(data[index + 1] << 24 | data[index + 2] << 16 | data[index + 3] << 8 | data[index + 4]);
                index += 5;
            }
            else if (b0 == 30)
            {
                index++;
                operands.Add(ReadReal(data, ref index));
            }
            else if (b0 is >= 32 and <= 246)
            {
                operands.Add(b0 - 139);
                index++;
            }
            else if (b0 is >= 247 and <= 250)
            {
                Need(data, index, 2);
                operands.Add((b0 - 247) * 256 + data[index + 1] + 108);
                index += 2;
            }
            else if (b0 is >= 251 and <= 254)
            {
                Need(data, index, 2);
                operands.Add(-(b0 - 251) * 256 - data[index + 1] - 108);
                index += 2;
            }
            else
            {
                throw FontError.Damaged();
            }
        }
        return dict;
    }

    public double[]? Get(int op) => _entries.TryGetValue(op, out var values) ? values : null;

    public bool Has(int op) => _entries.ContainsKey(op);

    public double Number(int op, double fallback) => Get(op) is [var value, ..] ? value : fallback;

    public int Integer(int op, int fallback) => (int)Number(op, fallback);

    public static void WriteInteger(FontWriter writer, int value)
    {
        if (value is >= -107 and <= 107)
        {
            writer.U8(value + 139);
        }
        else if (value is >= 108 and <= 1131)
        {
            value -= 108;
            writer.U8((value >> 8) + 247);
            writer.U8(value & 0xFF);
        }
        else if (value is >= -1131 and <= -108)
        {
            value = -value - 108;
            writer.U8((value >> 8) + 251);
            writer.U8(value & 0xFF);
        }
        else if (value is >= short.MinValue and <= short.MaxValue)
        {
            writer.U8(28);
            writer.U16((ushort)(short)value);
        }
        else
        {
            WriteFixedInteger(writer, value);
        }
    }

    public static void WriteFixedInteger(FontWriter writer, int value)
    {
        writer.U8(29);
        writer.I32(value);
    }

    public static void WriteNumber(FontWriter writer, double value)
    {
        if (Math.Abs(value - Math.Round(value)) < 1e-9 && Math.Abs(value) < int.MaxValue)
        {
            WriteInteger(writer, (int)Math.Round(value));
            return;
        }

        var text = value.ToString("R", CultureInfo.InvariantCulture).ToUpperInvariant();
        var nibbles = new List<int>();
        for (int index = 0; index < text.Length; index++)
        {
            var c = text[index];
            if (c is >= '0' and <= '9')
            {
                nibbles.Add(c - '0');
            }
            else if (c == '.')
            {
                nibbles.Add(0xA);
            }
            else if (c == '-')
            {
                nibbles.Add(0xE);
            }
            else if (c == 'E')
            {
                if (index + 1 < text.Length && text[index + 1] == '-')
                {
                    nibbles.Add(0xC);
                    index++;
                }
                else
                {
                    nibbles.Add(0xB);
                    if (index + 1 < text.Length && text[index + 1] == '+') index++;
                }
            }
        }
        nibbles.Add(0xF);
        if (nibbles.Count % 2 == 1) nibbles.Add(0xF);

        writer.U8(30);
        for (int index = 0; index < nibbles.Count; index += 2) writer.U8(nibbles[index] << 4 | nibbles[index + 1]);
    }

    public static void WriteOperator(FontWriter writer, int op)
    {
        if (op >= 1200)
        {
            writer.U8(12);
            writer.U8(op - 1200);
        }
        else
        {
            writer.U8(op);
        }
    }

    private static double ReadReal(ReadOnlySpan<byte> data, ref int index)
    {
        var text = new StringBuilder();
        while (true)
        {
            if (index >= data.Length) throw FontError.Damaged();
            int value = data[index++];
            foreach (var nibble in new[] { value >> 4, value & 0xF })
            {
                switch (nibble)
                {
                    case <= 9: text.Append((char)('0' + nibble)); break;
                    case 0xA: text.Append('.'); break;
                    case 0xB: text.Append('E'); break;
                    case 0xC: text.Append("E-"); break;
                    case 0xE: text.Append('-'); break;
                    case 0xF:
                        return double.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
                }
            }
        }
    }

    private static void Need(ReadOnlySpan<byte> data, int index, int count)
    {
        if (index + count > data.Length) throw FontError.Damaged();
    }
}
