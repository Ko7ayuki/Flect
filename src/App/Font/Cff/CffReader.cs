using System.Text;
using Flect.Font.Outline;
using Flect.Font.Sfnt;

namespace Flect.Font.Cff;

internal sealed class CffReader
{
    private readonly CffIndex _charStrings;
    private readonly CffIndex _globalSubrs;
    private readonly CffIndex[] _localSubrs;
    private readonly byte[] _fdSelect;

    private CffReader(CffIndex charStrings, CffIndex globalSubrs, CffIndex[] localSubrs, byte[] fdSelect, string[]? names)
    {
        _charStrings = charStrings;
        _globalSubrs = globalSubrs;
        _localSubrs = localSubrs;
        _fdSelect = fdSelect;
        Names = names;
    }

    public int Count => _charStrings.Count;

    public string[]? Names { get; }

    public List<Contour> Outline(int glyph)
    {
        var fd = _fdSelect.Length == 0 ? 0 : _fdSelect[glyph];
        var subrs = fd < _localSubrs.Length ? _localSubrs[fd] : CffIndex.Empty;
        return CharStringInterpreter.Run(_charStrings[glyph], _globalSubrs, subrs).Contours;
    }

    public static CffReader Read(byte[] table)
    {
        var reader = new FontReader(table);
        int major = reader.U8();
        reader.U8();
        int headerSize = reader.U8();
        reader.U8();
        if (major != 1) throw FontError.Unsupported("msg.fontCff2Unsupported");
        reader.Position = headerSize;

        CffIndex.Read(reader);
        var topDicts = CffIndex.Read(reader);
        var strings = CffIndex.Read(reader);
        var globalSubrs = CffIndex.Read(reader);
        if (topDicts.Count < 1) throw FontError.Damaged();

        var top = CffDict.Parse(topDicts[0]);
        if (top.Integer(CffDict.CharstringType, 2) != 2) throw FontError.Unsupported("msg.fontCharStringUnsupported");

        var charStringsOffset = top.Integer(CffDict.CharStrings, -1);
        if (charStringsOffset <= 0) throw FontError.Damaged();
        var charStrings = CffIndex.Read(At(table, charStringsOffset));
        var count = charStrings.Count;
        var cid = top.Has(CffDict.Ros);
        CffIndex[] localSubrs;
        byte[] fdSelect;
        if (cid)
        {
            var fdArrayOffset = top.Integer(CffDict.FdArray, -1);
            var fdSelectOffset = top.Integer(CffDict.FdSelect, -1);
            if (fdArrayOffset <= 0 || fdSelectOffset <= 0) throw FontError.Damaged();
            var fdArray = CffIndex.Read(At(table, fdArrayOffset));
            localSubrs = new CffIndex[fdArray.Count];
            for (int index = 0; index < fdArray.Count; index++) localSubrs[index] = PrivateSubrs(table, CffDict.Parse(fdArray[index]));
            fdSelect = ReadFdSelect(At(table, fdSelectOffset), count, fdArray.Count);
        }
        else
        {
            localSubrs = [PrivateSubrs(table, top)];
            fdSelect = [];
        }

        var names = cid ? null : ReadNames(table, top.Integer(CffDict.Charset, 0), count, strings);
        return new CffReader(charStrings, globalSubrs, localSubrs, fdSelect, names);
    }

    private static CffIndex PrivateSubrs(byte[] table, CffDict dict)
    {
        if (dict.Get(CffDict.Private) is not [var size, var offset]) return CffIndex.Empty;
        var start = (int)offset;
        var length = (int)size;
        if (start < 0 || length < 0 || start + length > table.Length) throw FontError.Damaged();
        var privateDict = CffDict.Parse(table.AsSpan(start, length));
        var subrs = privateDict.Integer(CffDict.Subrs, 0);
        return subrs > 0 ? CffIndex.Read(At(table, start + subrs)) : CffIndex.Empty;
    }

    private static byte[] ReadFdSelect(FontReader reader, int count, int fdCount)
    {
        var result = new byte[count];
        int format = reader.U8();
        if (format == 0)
        {
            for (int index = 0; index < count; index++) result[index] = reader.U8();
        }
        else if (format == 3)
        {
            int ranges = reader.U16();
            int first = reader.U16();
            for (int range = 0; range < ranges; range++)
            {
                var fd = reader.U8();
                int next = reader.U16();
                for (int glyph = first; glyph < next && glyph < count; glyph++) result[glyph] = fd;
                first = next;
            }
        }
        else
        {
            throw FontError.Damaged();
        }

        foreach (var fd in result)
        {
            if (fd >= fdCount) throw FontError.Damaged();
        }
        return result;
    }

    private static string[]? ReadNames(byte[] table, int charsetOffset, int count, CffIndex strings)
    {
        if (count == 0) return [];
        var sids = new int[count];
        if (charsetOffset == 0)
        {
            for (int index = 1; index < count; index++) sids[index] = index;
        }
        else if (charsetOffset is 1 or 2)
        {
            return null;
        }
        else
        {
            var reader = At(table, charsetOffset);
            int format = reader.U8();
            if (format == 0)
            {
                for (int index = 1; index < count; index++) sids[index] = reader.U16();
            }
            else if (format is 1 or 2)
            {
                for (int index = 1; index < count;)
                {
                    int first = reader.U16();
                    int left = format == 1 ? reader.U8() : reader.U16();
                    for (int step = 0; step <= left && index < count; step++) sids[index++] = first + step;
                }
            }
            else
            {
                throw FontError.Damaged();
            }
        }

        var names = new string[count];
        for (int index = 0; index < count; index++)
        {
            var sid = sids[index];
            if (sid < CffStandardStrings.Count) names[index] = CffStandardStrings.All[sid];
            else if (sid - CffStandardStrings.Count < strings.Count) names[index] = Encoding.Latin1.GetString(strings[sid - CffStandardStrings.Count]);
            else return null;
        }
        return names;
    }

    private static FontReader At(byte[] table, int offset)
    {
        if (offset < 0 || offset >= table.Length) throw FontError.Damaged();
        return new FontReader(table, offset);
    }
}
