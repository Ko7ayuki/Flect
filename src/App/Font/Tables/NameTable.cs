using System.Text;
using Flect.Font.Sfnt;

namespace Flect.Font.Tables;

internal static class NameTable
{
    public const int Family = 1;
    public const int FullName = 4;
    public const int PostScriptName = 6;

    private const int EnglishUs = 0x409;

    public static string? Read(SfntFont font, int nameId)
    {
        var table = font.Find("name");
        if (table is null || table.Length < 6) return null;

        try
        {
            var reader = new FontReader(table);
            reader.U16();
            int count = reader.U16();
            int storage = reader.U16();

            string? best = null;
            var bestScore = -1;
            for (int index = 0; index < count; index++)
            {
                int platform = reader.U16();
                int encoding = reader.U16();
                int language = reader.U16();
                int id = reader.U16();
                int length = reader.U16();
                int offset = reader.U16();
                if (id != nameId || storage + offset + length > table.Length) continue;

                var score = (platform, encoding) switch
                {
                    (3, 1) or (3, 10) => language == EnglishUs ? 4 : 3,
                    (0, _) => 2,
                    (1, 0) => language == 0 ? 1 : 0,
                    _ => -1,
                };
                if (score <= bestScore) continue;

                var bytes = table.AsSpan(storage + offset, length);
                best = platform == 1 ? Encoding.Latin1.GetString(bytes) : Encoding.BigEndianUnicode.GetString(bytes);
                bestScore = score;
            }
            return best;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    public static string PostScript(SfntFont font)
    {
        var raw = Read(font, PostScriptName) ?? Read(font, FullName) ?? "Untitled";
        var builder = new StringBuilder();
        foreach (var c in raw)
        {
            if (c is > (char)32 and < (char)127 && "[](){}<>/%".IndexOf(c) < 0) builder.Append(c);
            if (builder.Length == 63) break;
        }
        return builder.Length > 0 ? builder.ToString() : "Untitled";
    }

    public static string? Ascii(string? text)
    {
        if (text is null) return null;
        var builder = new StringBuilder();
        foreach (var c in text)
        {
            if (c is >= (char)32 and < (char)127) builder.Append(c);
        }
        return builder.Length > 0 ? builder.ToString() : null;
    }
}
