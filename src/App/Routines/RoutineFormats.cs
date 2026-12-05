namespace Flect.Routines;

internal sealed record FormatEntry(string Label, IReadOnlyList<string> Extensions);

internal static class RoutineFormats
{
    private static readonly IReadOnlyList<FormatEntry> Image =
    [
        Entry("PNG"), Entry("JPG", "jpg", "jpeg"), Entry("WEBP"), Entry("AVIF"),
        Entry("HEIC", "heic", "heif"), Entry("ICO"), Entry("GIF"), Entry("BMP"), Entry("SVG"),
    ];

    private static readonly IReadOnlyList<FormatEntry> Video =
    [
        Entry("MP4"), Entry("MOV"), Entry("MKV"), Entry("M4A"), Entry("AVI"), Entry("WEBM"), Entry("FLV"),
    ];

    private static readonly IReadOnlyList<FormatEntry> Audio =
    [
        Entry("MP3"), Entry("WAV"), Entry("AIF"), Entry("AIFF"), Entry("AAC"), Entry("OGG"), Entry("WMA"),
    ];

    private static readonly IReadOnlyList<FormatEntry> Text =
    [
        Entry("TXT", "txt", "text"), Entry("MD", "md", "markdown"), Entry("LOG"), Entry("CSV"), Entry("TSV"),
        Entry("INI"), Entry("CFG", "cfg", "conf"), Entry("JSON"), Entry("XML"), Entry("YAML", "yaml", "yml"),
        Entry("TOML"), Entry("HTML", "html", "htm"), Entry("CSS"), Entry("JS", "js", "mjs", "cjs"),
        Entry("TS"), Entry("TSX"), Entry("JSX"), Entry("C"), Entry("H"), Entry("CPP"), Entry("HPP"),
        Entry("CC"), Entry("HH"), Entry("CS"), Entry("JAVA"), Entry("KT"), Entry("PY"), Entry("RB"),
        Entry("GO"), Entry("RS"), Entry("PHP"), Entry("PL"), Entry("LUA"), Entry("SH"), Entry("BASH"),
        Entry("BAT"), Entry("CMD"), Entry("PS1"), Entry("PSM1"), Entry("SQL"), Entry("SRT"), Entry("VTT"),
        Entry("ASC"), Entry("TEX"), Entry("RST"), Entry("ENV"), Entry("PROPS"), Entry("PROPERTIES"),
        Entry("GRADLE"), Entry("CMAKE"), Entry("M"), Entry("MM"), Entry("SWIFT"), Entry("VB"), Entry("R"),
        Entry("JL"),
    ];

    private static readonly IReadOnlyList<FormatEntry> Pdf = [Entry("PDF")];

    private static readonly IReadOnlyList<FormatEntry> Font =
    [
        Entry("TTF"), Entry("OTF"), Entry("WOFF"), Entry("WOFF2"), Entry("TTC"), Entry("OTC"),
    ];

    public static IReadOnlyList<FormatEntry> For(RoutineKind kind) => kind switch
    {
        RoutineKind.Video => Video,
        RoutineKind.Audio => Audio,
        RoutineKind.Text => Text,
        RoutineKind.Pdf => Pdf,
        RoutineKind.Font => Font,
        _ => Image,
    };

    public static IReadOnlySet<string> Labels(RoutineKind kind, IEnumerable<string> extensions)
    {
        var chosen = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        return For(kind).Where(entry => entry.Extensions.Any(chosen.Contains))
                        .Select(entry => entry.Label)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static List<string> Normalize(RoutineKind kind, IEnumerable<string> extensions)
    {
        var chosen = new HashSet<string>(extensions.Select(extension => extension.Trim().TrimStart('.')),
                                         StringComparer.OrdinalIgnoreCase);
        return For(kind).Where(entry => entry.Extensions.Any(chosen.Contains))
                        .SelectMany(entry => entry.Extensions)
                        .ToList();
    }

    private static FormatEntry Entry(string label, params string[] extensions) =>
        new(label, extensions.Length == 0 ? [label.ToLowerInvariant()] : extensions);
}
