using System.Text;
using Flect.Font.Sfnt;

namespace Flect.Font.Cff;

internal sealed record CffFontInfo(
    string PostScriptName,
    string? FullName,
    string? FamilyName,
    int UnitsPerEm,
    double ItalicAngle,
    bool FixedPitch,
    (int XMin, int YMin, int XMax, int YMax) Bounds,
    int DefaultWidth,
    int NominalWidth);

internal static class CffBuilder
{
    private const int IsFixedPitch = 1201;
    private const int ItalicAngle = 1202;

    public static byte[] Build(CffFontInfo info, IReadOnlyList<byte[]> charStrings, IReadOnlyList<string>? glyphNames)
    {
        var strings = new List<byte[]>();
        var custom = new Dictionary<string, int>(StringComparer.Ordinal);

        int Sid(string text)
        {
            var standard = CffStandardStrings.IndexOf(text);
            if (standard >= 0) return standard;
            if (custom.TryGetValue(text, out var existing)) return existing;
            var sid = CffStandardStrings.Count + strings.Count;
            strings.Add(Encoding.Latin1.GetBytes(text));
            custom[text] = sid;
            return sid;
        }

        var cid = glyphNames is null;
        var count = charStrings.Count;

        int? fullName = info.FullName is { Length: > 0 } full ? Sid(full) : null;
        int? familyName = info.FamilyName is { Length: > 0 } family ? Sid(family) : null;
        var registry = cid ? Sid("Adobe") : 0;
        var ordering = cid ? Sid("Identity") : 0;
        var fdName = cid ? Sid(info.PostScriptName + "-Identity") : 0;

        var charset = new FontWriter(count * 2 + 4);
        if (cid)
        {
            if (count > 1)
            {
                charset.U8(2);
                charset.U16(1);
                charset.U16(count - 2);
            }
            else
            {
                charset.U8(0);
            }
        }
        else
        {
            charset.U8(0);
            for (int index = 1; index < count; index++) charset.U16(Sid(glyphNames![index]));
        }

        var fdSelect = new FontWriter(8);
        if (cid)
        {
            fdSelect.U8(3);
            fdSelect.U16(1);
            fdSelect.U16(0);
            fdSelect.U8(0);
            fdSelect.U16(count);
        }

        var privateDict = new FontWriter(16);
        CffDict.WriteInteger(privateDict, info.DefaultWidth);
        CffDict.WriteOperator(privateDict, CffDict.DefaultWidthX);
        CffDict.WriteInteger(privateDict, info.NominalWidth);
        CffDict.WriteOperator(privateDict, CffDict.NominalWidthX);

        var nameIndex = new[] { Encoding.ASCII.GetBytes(info.PostScriptName) };

        byte[] TopDict(int charsetOffset, int fdSelectOffset, int charStringsOffset, int fdArrayOffset, int privateOffset)
        {
            var writer = new FontWriter(96);
            if (cid)
            {
                CffDict.WriteInteger(writer, registry);
                CffDict.WriteInteger(writer, ordering);
                CffDict.WriteInteger(writer, 0);
                CffDict.WriteOperator(writer, CffDict.Ros);
            }
            if (fullName is { } fullSid)
            {
                CffDict.WriteInteger(writer, fullSid);
                CffDict.WriteOperator(writer, CffDict.FullName);
            }
            if (familyName is { } familySid)
            {
                CffDict.WriteInteger(writer, familySid);
                CffDict.WriteOperator(writer, CffDict.FamilyName);
            }
            if (info.FixedPitch)
            {
                CffDict.WriteInteger(writer, 1);
                CffDict.WriteOperator(writer, IsFixedPitch);
            }
            if (Math.Abs(info.ItalicAngle) > 1e-9)
            {
                CffDict.WriteNumber(writer, info.ItalicAngle);
                CffDict.WriteOperator(writer, ItalicAngle);
            }
            if (info.UnitsPerEm != 1000)
            {
                var scale = 1.0 / info.UnitsPerEm;
                CffDict.WriteNumber(writer, scale);
                CffDict.WriteInteger(writer, 0);
                CffDict.WriteInteger(writer, 0);
                CffDict.WriteNumber(writer, scale);
                CffDict.WriteInteger(writer, 0);
                CffDict.WriteInteger(writer, 0);
                CffDict.WriteOperator(writer, CffDict.FontMatrix);
            }
            CffDict.WriteInteger(writer, info.Bounds.XMin);
            CffDict.WriteInteger(writer, info.Bounds.YMin);
            CffDict.WriteInteger(writer, info.Bounds.XMax);
            CffDict.WriteInteger(writer, info.Bounds.YMax);
            CffDict.WriteOperator(writer, CffDict.FontBBox);
            if (cid)
            {
                CffDict.WriteInteger(writer, count);
                CffDict.WriteOperator(writer, CffDict.CidCount);
            }
            CffDict.WriteFixedInteger(writer, charsetOffset);
            CffDict.WriteOperator(writer, CffDict.Charset);
            if (cid)
            {
                CffDict.WriteFixedInteger(writer, fdSelectOffset);
                CffDict.WriteOperator(writer, CffDict.FdSelect);
            }
            CffDict.WriteFixedInteger(writer, charStringsOffset);
            CffDict.WriteOperator(writer, CffDict.CharStrings);
            if (cid)
            {
                CffDict.WriteFixedInteger(writer, fdArrayOffset);
                CffDict.WriteOperator(writer, CffDict.FdArray);
            }
            else
            {
                CffDict.WriteFixedInteger(writer, privateDict.Length);
                CffDict.WriteFixedInteger(writer, privateOffset);
                CffDict.WriteOperator(writer, CffDict.Private);
            }
            return writer.ToArray();
        }

        byte[] FontDict(int privateOffset)
        {
            var writer = new FontWriter(24);
            CffDict.WriteInteger(writer, fdName);
            CffDict.WriteOperator(writer, CffDict.FontName);
            CffDict.WriteFixedInteger(writer, privateDict.Length);
            CffDict.WriteFixedInteger(writer, privateOffset);
            CffDict.WriteOperator(writer, CffDict.Private);
            return writer.ToArray();
        }

        var topSize = CffIndex.Size([TopDict(0, 0, 0, 0, 0)]);
        var start = 4 + CffIndex.Size(nameIndex) + topSize + CffIndex.Size(strings) + CffIndex.Size([]);
        var charsetOffset = start;
        var fdSelectOffset = charsetOffset + charset.Length;
        var charStringsOffset = fdSelectOffset + fdSelect.Length;
        var fdArrayOffset = charStringsOffset + CffIndex.Size(charStrings);
        var fdArraySize = cid ? CffIndex.Size([FontDict(0)]) : 0;
        var privateOffset = fdArrayOffset + fdArraySize;

        var output = new FontWriter(privateOffset + privateDict.Length);
        output.U8(1);
        output.U8(0);
        output.U8(4);
        output.U8(4);
        CffIndex.Write(output, nameIndex);
        CffIndex.Write(output, [TopDict(charsetOffset, fdSelectOffset, charStringsOffset, fdArrayOffset, privateOffset)]);
        CffIndex.Write(output, strings);
        CffIndex.Write(output, []);
        Expect(output, charsetOffset);
        output.Bytes(charset.Written);
        output.Bytes(fdSelect.Written);
        Expect(output, charStringsOffset);
        CffIndex.Write(output, charStrings);
        if (cid) CffIndex.Write(output, [FontDict(privateOffset)]);
        Expect(output, privateOffset);
        output.Bytes(privateDict.Written);
        return output.ToArray();
    }

    private static void Expect(FontWriter writer, int offset)
    {
        if (writer.Length != offset) throw new InvalidOperationException("CFF layout mismatch.");
    }
}
