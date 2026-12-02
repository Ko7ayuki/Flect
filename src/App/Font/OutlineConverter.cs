using Flect.Font.Cff;
using Flect.Font.Glyphs;
using Flect.Font.Outline;
using Flect.Font.Sfnt;
using Flect.Font.Tables;

namespace Flect.Font;

internal static class OutlineConverter
{
    private const int MaxCustomStrings = 64000;

    private static readonly string[] TrueTypeTables = ["glyf", "loca", "fpgm", "prep", "cvt ", "hdmx", "LTSH", "VDMX", "DSIG"];
    private static readonly string[] CffTables = ["CFF ", "VORG", "DSIG"];

    public static SfntFont ToCff(SfntFont source, CancellationToken token)
    {
        if (source.IsVariable) throw FontError.Unsupported("msg.fontVariableOutline");

        var font = source.Clone();
        var count = font.GlyphCount;
        var glyphs = GlyfTable.Split(font);
        var decomposer = new Decomposer(glyphs);
        var metrics = HorizontalMetrics.Read(font);

        var outlines = new List<Contour>[count];
        var bounds = new Bounds?[count];
        var oldTop = new int?[count];
        Bounds? total = null;
        for (int index = 0; index < count; index++)
        {
            if ((index & 255) == 0) token.ThrowIfCancellationRequested();
            if (glyphs[index].Length > 0) oldTop[index] = GlyfTable.StoredBounds(glyphs[index]).YMax;

            var shape = decomposer.Resolve(index);
            var contours = QuadraticOutline.ToContours(shape.Points, shape.OnCurve, shape.Ends)
                .Select(contour => Rounded(contour.Reversed()))
                .ToList();
            outlines[index] = contours;
            bounds[index] = Box(contours);
            if (bounds[index] is { } box) total = total?.Union(box) ?? box;
        }

        var advances = metrics.Advances;
        var defaultWidth = advances.Length == 0 ? 0 : advances.GroupBy(width => width).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key;
        var nominalWidth = defaultWidth;

        var charStrings = new byte[count][];
        for (int index = 0; index < count; index++)
        {
            if ((index & 255) == 0) token.ThrowIfCancellationRequested();
            int? width = advances[index] == defaultWidth ? null : advances[index] - nominalWidth;
            charStrings[index] = CharStringEncoder.Encode(outlines[index], width);
            metrics.Bearings[index] = bounds[index]?.XMin ?? 0;
        }

        var names = GlyphNames(PostTable.ReadNames(font), count);
        var info = new CffFontInfo(
            NameTable.PostScript(font),
            NameTable.Ascii(NameTable.Read(font, NameTable.FullName)),
            NameTable.Ascii(NameTable.Read(font, NameTable.Family)),
            font.UnitsPerEm,
            PostTable.ItalicAngle(font),
            PostTable.IsFixedPitch(font),
            total is { } all ? (all.XMin, all.YMin, all.XMax, all.YMax) : (0, 0, 0, 0),
            defaultWidth,
            nominalWidth);

        FontHeaders.UpdateHorizontal(font, metrics, bounds);
        FontHeaders.UpdateVertical(font, oldTop, bounds);
        FontHeaders.UpdateHead(font, total, null);

        font.Remove(TrueTypeTables);
        font.Set("CFF ", CffBuilder.Build(info, charStrings, names));
        font.Set("maxp", FontHeaders.CffMaxp(count));
        if (font.Find("post") is { } post) font.Set("post", PostTable.WithFormat3(post));
        font.Version = SfntFont.CffVersion;
        return font;
    }

    public static SfntFont ToTrueType(SfntFont source, CancellationToken token)
    {
        if (source.IsVariable) throw FontError.Unsupported("msg.fontVariableOutline");

        var font = source.Clone();
        var cff = CffReader.Read(font.Get("CFF "));
        var count = font.GlyphCount;
        if (cff.Count < count) throw FontError.Damaged();

        var tolerance = Math.Max(0.5, font.UnitsPerEm / 1000.0);
        var metrics = HorizontalMetrics.Read(font);
        var glyphs = new byte[count][];
        var bounds = new Bounds?[count];
        var oldTop = new int?[count];
        Bounds? total = null;
        int maxPoints = 0, maxContours = 0;

        for (int index = 0; index < count; index++)
        {
            if ((index & 255) == 0) token.ThrowIfCancellationRequested();
            var contours = cff.Outline(index);
            if (Contour.Bounds(contours) is { } tight) oldTop[index] = (int)Math.Ceiling(tight.YMax);

            var simple = QuadraticOutline.ToGlyph(contours.Select(contour => contour.Reversed()), tolerance);
            if (simple is null)
            {
                glyphs[index] = [];
                metrics.Bearings[index] = 0;
                continue;
            }

            var box = simple.ComputeBounds();
            glyphs[index] = simple.Encode(box);
            bounds[index] = box;
            total = total?.Union(box) ?? box;
            metrics.Bearings[index] = box.XMin;
            maxPoints = Math.Max(maxPoints, simple.PointCount);
            maxContours = Math.Max(maxContours, simple.EndPoints.Length);
        }

        var format = GlyfTable.ChooseFormat(glyphs);
        var (glyf, loca) = GlyfTable.Join(glyphs, format);

        FontHeaders.UpdateHorizontal(font, metrics, bounds);
        FontHeaders.UpdateVertical(font, oldTop, bounds);
        FontHeaders.UpdateHead(font, total, format);

        var names = cff.Names is { } cffNames ? GlyphNames(cffNames, count) : null;
        font.Remove(CffTables);
        font.Set("glyf", glyf);
        font.Set("loca", loca);
        font.Set("maxp", FontHeaders.TrueTypeMaxp(count, maxPoints, maxContours));
        if (font.Find("post") is { } post) font.Set("post", names is null ? PostTable.WithFormat3(post) : PostTable.WithNames(post, names));
        font.Version = SfntFont.TrueTypeVersion;
        return font;
    }

    private static Contour Rounded(Contour contour)
    {
        var rounded = new Contour(contour.Start.Round());
        foreach (var segment in contour.Segments)
        {
            rounded.Segments.Add(segment.Curve
                ? Segment.Cubic(segment.First.Round(), segment.Second.Round(), segment.End.Round())
                : Segment.Line(segment.End.Round()));
        }
        return rounded;
    }

    private static Bounds? Box(IReadOnlyList<Contour> contours)
    {
        if (Contour.Bounds(contours) is not { } tight) return null;
        return new Bounds((int)Math.Floor(tight.XMin), (int)Math.Floor(tight.YMin), (int)Math.Ceiling(tight.XMax), (int)Math.Ceiling(tight.YMax));
    }

    private static string[]? GlyphNames(string[]? source, int count)
    {
        if (source is null || source.Length < count || count > MaxCustomStrings) return null;

        var names = new string[count];
        var used = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < count; index++)
        {
            var name = index == 0 ? ".notdef" : Clean(source[index]) ?? $"glyph{index}";
            if (!used.Add(name))
            {
                var suffix = 1;
                while (!used.Add($"{name}.{suffix}")) suffix++;
                name = $"{name}.{suffix}";
            }
            names[index] = name;
        }
        return names;
    }

    private static string? Clean(string name)
    {
        if (name.Length == 0 || name.Length > 63) return null;
        foreach (var c in name)
        {
            if (c <= ' ' || c >= (char)127 || "[](){}<>/%".IndexOf(c) >= 0) return null;
        }
        return name;
    }
}
