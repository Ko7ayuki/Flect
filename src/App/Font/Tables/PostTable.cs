using System.Buffers.Binary;
using System.Text;
using Flect.Font.Sfnt;

namespace Flect.Font.Tables;

internal static class PostTable
{
    private const int HeaderSize = 32;
    private const uint Format1 = 0x00010000;
    private const uint Format2 = 0x00020000;
    private const uint Format3 = 0x00030000;

    public static readonly string[] MacintoshNames =
    [
        ".notdef", ".null", "nonmarkingreturn", "space", "exclam", "quotedbl", "numbersign", "dollar", "percent", "ampersand",
        "quotesingle", "parenleft", "parenright", "asterisk", "plus", "comma", "hyphen", "period", "slash", 
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "colon", "semicolon", "less", "equal", "greater", "question", "at", 
        "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m", "n", "o", "p", "q", "r", "s", "t", "u", "v", "w", "x", "y", "z",  
        "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X",
        "Y", "Z", "bracketleft", "backslash", "bracketright", "asciicircum", "underscore", "grave", "braceleft", "bar", "braceright", "asciitilde", 
        "Adieresis", "Aring","Ccedilla", "Eacute", "Ntilde", "Odieresis", "Udieresis", "aacute", "agrave", "acircumflex", "adieresis", "atilde",
        "aring", "ccedilla", "eacute", "egrave", "ecircumflex", "edieresis", "iacute", "igrave", "icircumflex", "idieresis",
        "ntilde", "oacute", "ograve", "ocircumflex", "odieresis", "otilde", "uacute", "ugrave", "ucircumflex", "udieresis",
        "dagger", "degree", "cent", "sterling", "section", "bullet", "paragraph", "germandbls", "registered", "copyright",
        "trademark", "acute", "dieresis", "notequal", "AE", "Oslash", "infinity", "plusminus", "lessequal", "greaterequal",
        "yen", "mu", "partialdiff", "summation", "product", "pi", "integral", "ordfeminine", "ordmasculine", "Omega",
        "ae", "oslash", "questiondown", "exclamdown", "logicalnot", "radical", "florin", "approxequal", "Delta", "guillemotleft",
        "guillemotright", "ellipsis", "nonbreakingspace", "Agrave", "Atilde", "Otilde", "OE", "oe", "endash", "emdash",
        "quotedblleft", "quotedblright", "quoteleft", "quoteright", "divide", "lozenge", "ydieresis", "Ydieresis", "fraction", "currency",
        "guilsinglleft", "guilsinglright", "fi", "fl", "daggerdbl", "periodcentered", "quotesinglbase", "quotedblbase", "perthousand", "Acircumflex",
        "Ecircumflex", "Aacute", "Edieresis", "Egrave", "Iacute", "Icircumflex", "Idieresis", "Igrave", "Oacute", "Ocircumflex",
        "apple", "Ograve", "Uacute", "Ucircumflex", "Ugrave", "dotlessi", "circumflex", "tilde", "macron", "breve",
        "dotaccent", "ring", "cedilla", "hungarumlaut", "ogonek", "caron", "Lslash", "lslash", "Scaron", "scaron",
        "Zcaron", "zcaron", "brokenbar", "Eth", "eth", "Yacute", "yacute", "Thorn", "thorn", "minus",
        "multiply", "onesuperior", "twosuperior", "threesuperior", "onehalf", "onequarter", "threequarters", "franc", "Gbreve", "gbreve",
        "Idotaccent", "Scedilla", "scedilla", "Cacute", "cacute", "Ccaron", "ccaron", "dcroat",
    ];

    public static string[]? ReadNames(SfntFont font)
    {
        var post = font.Find("post");
        if (post is null || post.Length < HeaderSize) return null;
        var count = font.GlyphCount;
        var version = BinaryPrimitives.ReadUInt32BigEndian(post);

        if (version == Format1)
        {
            return count <= MacintoshNames.Length ? MacintoshNames[..count] : null;
        }
        if (version != Format2) return null;

        var reader = new FontReader(post, HeaderSize);
        int stored = reader.U16();
        if (stored < count) return null;
        var indexes = new int[count];
        for (int index = 0; index < count; index++) indexes[index] = reader.U16();
        reader.Skip((stored - count) * 2);

        var custom = new List<string>();
        while (reader.Remaining > 0)
        {
            int length = reader.U8();
            if (length > reader.Remaining) break;
            custom.Add(Encoding.Latin1.GetString(reader.Bytes(length)));
        }

        var names = new string[count];
        for (int index = 0; index < count; index++)
        {
            var value = indexes[index];
            if (value < MacintoshNames.Length) names[index] = MacintoshNames[value];
            else if (value - MacintoshNames.Length < custom.Count) names[index] = custom[value - MacintoshNames.Length];
            else return null;
        }
        return names;
    }

    public static byte[] WithFormat3(byte[] post) => Header(post, Format3);

    public static byte[] WithNames(byte[] post, IReadOnlyList<string> names)
    {
        var header = Header(post, Format2);
        var standard = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int index = 0; index < MacintoshNames.Length; index++) standard[MacintoshNames[index]] = index;

        var writer = new FontWriter(HeaderSize + names.Count * 12);
        writer.Bytes(header);
        writer.U16(names.Count);

        var custom = new List<string>();
        var customIndexes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (standard.TryGetValue(name, out var index))
            {
                writer.U16(index);
                continue;
            }
            if (!customIndexes.TryGetValue(name, out var position))
            {
                position = custom.Count;
                custom.Add(name);
                customIndexes[name] = position;
            }
            writer.U16(MacintoshNames.Length + position);
        }

        foreach (var name in custom)
        {
            var bytes = Encoding.Latin1.GetBytes(name.Length > 255 ? name[..255] : name);
            writer.U8(bytes.Length);
            writer.Bytes(bytes);
        }
        return writer.ToArray();
    }

    public static double ItalicAngle(SfntFont font)
    {
        var post = font.Find("post");
        return post is { Length: >= HeaderSize } ? BinaryPrimitives.ReadInt32BigEndian(post.AsSpan(4)) / 65536.0 : 0;
    }

    public static bool IsFixedPitch(SfntFont font)
    {
        var post = font.Find("post");
        return post is { Length: >= HeaderSize } && BinaryPrimitives.ReadUInt32BigEndian(post.AsSpan(12)) != 0;
    }

    private static byte[] Header(byte[] post, uint version)
    {
        var header = new byte[HeaderSize];
        post.AsSpan(0, Math.Min(post.Length, HeaderSize)).CopyTo(header);
        BinaryPrimitives.WriteUInt32BigEndian(header, version);
        header.AsSpan(16, 16).Clear();
        return header;
    }
}
