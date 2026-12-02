using Flect.Font.Sfnt;

namespace Flect.Font.Glyphs;

internal readonly record struct Component(int Flags, int Glyph, int Argument1, int Argument2, double A, double B, double C, double D)
{
    public const int ArgumentsAreWords = 0x0001;
    public const int ArgumentsAreOffsets = 0x0002;
    public const int HasScale = 0x0008;
    public const int MoreComponents = 0x0020;
    public const int HasXYScale = 0x0040;
    public const int HasTwoByTwo = 0x0080;
    public const int HasInstructions = 0x0100;
    public const int ScaledOffset = 0x0800;

    public bool IsOffset => (Flags & ArgumentsAreOffsets) != 0;

    public static Component Read(FontReader reader)
    {
        int flags = reader.U16();
        int glyph = reader.U16();
        int first, second;
        var signed = (flags & ArgumentsAreOffsets) != 0;
        if ((flags & ArgumentsAreWords) != 0)
        {
            first = signed ? reader.I16() : reader.U16();
            second = signed ? reader.I16() : reader.U16();
        }
        else
        {
            first = signed ? reader.I8() : reader.U8();
            second = signed ? reader.I8() : reader.U8();
        }

        double a = 1, b = 0, c = 0, d = 1;
        if ((flags & HasScale) != 0)
        {
            a = d = F2Dot14(reader);
        }
        else if ((flags & HasXYScale) != 0)
        {
            a = F2Dot14(reader);
            d = F2Dot14(reader);
        }
        else if ((flags & HasTwoByTwo) != 0)
        {
            a = F2Dot14(reader);
            b = F2Dot14(reader);
            c = F2Dot14(reader);
            d = F2Dot14(reader);
        }
        return new Component(flags, glyph, first, second, a, b, c, d);
    }

    public static (int Length, bool HasInstructions) Scan(FontReader reader)
    {
        var start = reader.Position;
        var instructions = false;
        Component component;
        do
        {
            component = Read(reader);
            instructions |= (component.Flags & HasInstructions) != 0;
        }
        while ((component.Flags & MoreComponents) != 0);
        return (reader.Position - start, instructions);
    }

    public static List<Component> ReadAll(byte[] glyph)
    {
        var reader = new FontReader(glyph);
        reader.Skip(10);
        var components = new List<Component>();
        Component component;
        do
        {
            component = Read(reader);
            components.Add(component);
        }
        while ((component.Flags & MoreComponents) != 0);
        return components;
    }

    private static double F2Dot14(FontReader reader) => reader.I16() / 16384.0;
}
