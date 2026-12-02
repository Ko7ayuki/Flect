using System.Buffers.Binary;
using Flect.Font.Sfnt;
using Flect.Font.Woff;

namespace Flect.Font;

internal static class FontFile
{
    public static FontFormat? Parse(string? text) => text?.Trim().ToUpperInvariant() switch
    {
        "TTF" => FontFormat.Ttf,
        "OTF" => FontFormat.Otf,
        "WOFF" => FontFormat.Woff,
        "WOFF2" => FontFormat.Woff2,
        "TTC" => FontFormat.Ttc,
        "OTC" => FontFormat.Otc,
        _ => null,
    };

    public static string Name(FontFormat format) => format switch
    {
        FontFormat.Otf => "OTF",
        FontFormat.Woff => "WOFF",
        FontFormat.Woff2 => "WOFF2",
        FontFormat.Ttc => "TTC",
        FontFormat.Otc => "OTC",
        _ => "TTF",
    };

    public static string Extension(FontFormat format) => "." + Name(format).ToLowerInvariant();

    public static bool IsCollection(FontFormat format) => format is FontFormat.Ttc or FontFormat.Otc;

    public static SfntFont Load(byte[] data)
    {
        if (data.Length < 12) throw FontError.Damaged();
        if (FontCollection.IsCollection(data)) throw FontError.Unsupported("msg.fontIsCollection");
        return Decode(data);
    }

    public static List<SfntFont> LoadFaces(byte[] data)
    {
        if (data.Length < 12) throw FontError.Damaged();
        return FontCollection.IsCollection(data) ? FontCollection.Read(data) : [Decode(data)];
    }

    public static (byte[] Data, bool OutlinesConverted) Convert(byte[] data, FontFormat target, Woff2Compression compression, CancellationToken token)
    {
        if (IsCollection(target))
        {
            var (bytes, converted, _) = Collect(LoadFaces(data), target, token);
            return (bytes, converted);
        }
        return Encode(Load(data), target, compression, token);
    }

    public static (byte[] Data, bool OutlinesConverted) Encode(SfntFont font, FontFormat target, Woff2Compression compression, CancellationToken token)
    {
        switch (target)
        {
            case FontFormat.Woff:
                return (Woff1.Encode(font), false);

            case FontFormat.Woff2:
                return (Woff2.Encode(font, compression), false);

            case FontFormat.Otf:
                {
                    var converted = ToCffFlavor(font, token, out var changed);
                    return (converted.Write(), changed);
                }

            case FontFormat.Ttf:
                {
                    var converted = ToTrueTypeFlavor(font, token, out var changed);
                    return (converted.Write(), changed);
                }

            default:
                throw FontError.Unsupported("msg.fontUnknown");
        }
    }

    public static (byte[] Data, bool OutlinesConverted, int SharedTables) Collect(IReadOnlyList<SfntFont> faces, FontFormat target, CancellationToken token)
    {
        var converted = false;
        var prepared = new List<SfntFont>(faces.Count);
        foreach (var face in faces)
        {
            token.ThrowIfCancellationRequested();
            bool changed;
            var flavored = target == FontFormat.Otc ? ToCffFlavor(face, token, out changed) : ToTrueTypeFlavor(face, token, out changed);
            converted |= changed;
            flavored.Remove("DSIG");
            prepared.Add(SfntFont.Normalize(flavored));
        }
        var (data, shared) = FontCollection.Write(prepared);
        return (data, converted, shared);
    }

    public static FontFormat NativeFormat(SfntFont font) => font.HasCffOutlines || font.Has("CFF2") ? FontFormat.Otf : FontFormat.Ttf;

    private static SfntFont ToCffFlavor(SfntFont font, CancellationToken token, out bool converted)
    {
        converted = false;
        if (font.HasCffOutlines || font.Has("CFF2"))
        {
            var copy = font.Clone();
            copy.Version = SfntFont.CffVersion;
            return copy;
        }
        if (!font.HasTrueTypeOutlines) throw FontError.Unsupported("msg.fontNoOutlines");
        converted = true;
        return OutlineConverter.ToCff(font, token);
    }

    private static SfntFont ToTrueTypeFlavor(SfntFont font, CancellationToken token, out bool converted)
    {
        converted = false;
        if (font.HasTrueTypeOutlines || !(font.HasCffOutlines || font.Has("CFF2")))
        {
            var copy = font.Clone();
            copy.Version = SfntFont.TrueTypeVersion;
            return copy;
        }
        converted = true;
        return OutlineConverter.ToTrueType(font, token);
    }

    private static SfntFont Decode(byte[] data)
    {
        var signature = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (signature == Woff1.Signature) return Woff1.Decode(data);
        if (signature == Woff2.Signature) return Woff2.Decode(data);
        if (SfntFont.IsSfntVersion(signature)) return SfntFont.Read(data);
        throw FontError.Unsupported("msg.fontUnknown");
    }
}
