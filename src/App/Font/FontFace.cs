using System.Buffers.Binary;
using System.Globalization;
using Flect.Font.Sfnt;
using Flect.Font.Tables;

namespace Flect.Font;

internal sealed record FontFace(string Path, int Index, int Count, SfntFont Font)
{
    private const int TypographicFamily = 16;

    public string FullName => NameTable.Read(Font, NameTable.FullName) ?? System.IO.Path.GetFileNameWithoutExtension(Path);

    public string Family => NameTable.Read(Font, TypographicFamily) ?? NameTable.Read(Font, NameTable.Family) ?? System.IO.Path.GetFileNameWithoutExtension(Path);

    public string Label => Count > 1
        ? $"{FullName}  ({System.IO.Path.GetFileName(Path)} #{(Index + 1).ToString(CultureInfo.CurrentCulture)})"
        : $"{FullName}  ({System.IO.Path.GetFileName(Path)})";

    public int Weight => Os2(4, 400);

    public int Width => Os2(6, 5);

    public bool Italic => (Os2(62, 0) & 1) != 0;

    public static List<FontFace> Load(string path)
    {
        var faces = FontFile.LoadFaces(File.ReadAllBytes(path));
        return [.. faces.Select((font, index) => new FontFace(path, index, faces.Count, font))];
    }

    public static string FileName(SfntFont font, FontFaceNaming naming, string stem, int index)
    {
        var raw = naming switch
        {
            FontFaceNaming.PostScriptName => NameTable.Read(font, NameTable.PostScriptName),
            FontFaceNaming.FullName => NameTable.Read(font, NameTable.FullName),
            _ => null,
        };
        var clean = Clean(raw);
        return clean ?? $"{stem}-{(index + 1).ToString(CultureInfo.InvariantCulture)}";
    }

    public static string? Clean(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        var cleaned = new string([.. name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c)]).Trim().TrimEnd('.');
        return cleaned.Length == 0 ? null : cleaned.Length > 120 ? cleaned[..120] : cleaned;
    }

    private int Os2(int offset, int fallback)
    {
        var table = Font.Find("OS/2");
        return table is not null && table.Length >= offset + 2 ? BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(offset)) : fallback;
    }
}
