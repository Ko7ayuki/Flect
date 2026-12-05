namespace Flect.Routines;

internal enum StepParameter { None, Target, Bytes, VideoBytes, Scale, Angle }

internal sealed record ChainState(RoutineKind Kind, IReadOnlySet<string> Formats, bool Ended = false)
{
    public string? Single => Formats.Count == 1 ? Formats.First() : null;

    public static ChainState Of(RoutineKind kind, params string[] formats) =>
        new(kind, formats.Where(format => format.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase));

    public ChainState End() => this with { Ended = true };
}

internal sealed class Operation
{
    public required string Action { get; init; }
    public required RoutineKind Input { get; init; }
    public required string LabelKey { get; init; }
    public required string Icon { get; init; }
    public StepParameter Parameter { get; init; }
    public bool Manual { get; init; }
    public bool MaySkip { get; init; }
    public Func<ChainState, IReadOnlyList<string>> Targets { get; init; } = _ => [];
    public Func<ChainState, bool> Accepts { get; init; } = _ => true;
    public Func<ChainState, RoutineStep, ChainState> Next { get; init; } = (state, _) => state;

    public string Label => Loc.T(LabelKey);

    public bool Fits(ChainState state, RoutineStep step)
    {
        if (state.Ended || state.Kind != Input || !Accepts(state)) return false;
        if (Parameter != StepParameter.Target) return true;
        return Targets(state).Contains(step["to"] ?? string.Empty, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsManual(RoutineStep step) =>
        Manual ||
        string.Equals(step["bytes"], "custom", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(step["scale"], "custom", StringComparison.OrdinalIgnoreCase);

    public RoutineStep Default(ChainState state)
    {
        var step = new RoutineStep(Action);
        switch (Parameter)
        {
            case StepParameter.Target:
                step["to"] = Targets(state).FirstOrDefault() ?? string.Empty;
                break;
            case StepParameter.Bytes:
                step["bytes"] = DefaultImageBytes.ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            case StepParameter.VideoBytes:
                step["preset"] = "discord";
                break;
            case StepParameter.Scale:
                step["scale"] = "50";
                break;
            case StepParameter.Angle:
                step["deg"] = "90";
                break;
        }
        return step;
    }

    private const long DefaultImageBytes = 1024 * 1024;
}

internal static class Operations
{
    private static readonly string[] ImageTargets = ["PNG", "JPG", "WEBP", "AVIF", "HEIC", "ICO", "GIF", "BMP", "SVG"];
    private static readonly string[] VideoTargets = ["MP4", "MOV", "MKV", "M4A", "AVI", "WEBM", "FLV", "GIF"];
    private static readonly string[] AudioTargets = ["MP3", "M4A", "WAV", "AIF", "AIFF", "AAC", "OGG", "WMA"];
    private static readonly string[] SingleFonts = ["TTF", "OTF", "WOFF", "WOFF2"];
    private static readonly string[] FontCollections = ["TTC", "OTC"];
    private static readonly string[] Encodings = ["UTF8", "UTF8BOM", "UTF16", "SJIS"];
    private static readonly string[] LineEndings = ["CRLF", "LF"];
    private static readonly string[] PdfTargets = ["PNG", "JPG", "TXT"];

    public static IReadOnlyList<Operation> All { get; } =
    [
        new()
        {
            Action = "image.convert", Input = RoutineKind.Image, LabelKey = "menu.image.convert", Icon = "convert",
            Parameter = StepParameter.Target, Targets = state => Except(ImageTargets, state),
            Next = (_, step) => ChainState.Of(RoutineKind.Image, To(step)),
        },
        new()
        {
            Action = "image.compress", Input = RoutineKind.Image, LabelKey = "menu.image.compress", Icon = "compress",
            Parameter = StepParameter.Bytes, MaySkip = true,
        },
        new()
        {
            Action = "image.resize", Input = RoutineKind.Image, LabelKey = "menu.image.resize", Icon = "resize",
            Parameter = StepParameter.Scale,
        },
        new()
        {
            Action = "image.rotate", Input = RoutineKind.Image, LabelKey = "menu.image.rotate", Icon = "rotate",
            Parameter = StepParameter.Angle,
        },
        new()
        {
            Action = "image.strip", Input = RoutineKind.Image, LabelKey = "menu.image.strip", Icon = "strip",
        },
        new()
        {
            Action = "image.chromakey", Input = RoutineKind.Image, LabelKey = "menu.image.chromakey", Icon = "cutout",
            Next = (_, _) => ChainState.Of(RoutineKind.Image, "PNG"),
        },
        new()
        {
            Action = "image.ocr", Input = RoutineKind.Image, LabelKey = "menu.image.ocr", Icon = "ocr",
            Next = (_, _) => ChainState.Of(RoutineKind.Text, "TXT"),
        },

        new()
        {
            Action = "video.compress", Input = RoutineKind.Video, LabelKey = "menu.video.compress", Icon = "compress",
            Parameter = StepParameter.VideoBytes, MaySkip = true,
            Next = (_, _) => ChainState.Of(RoutineKind.Video),
        },
        new()
        {
            Action = "video.trim", Input = RoutineKind.Video, LabelKey = "menu.video.trim", Icon = "trim",
            Manual = true,
        },
        new()
        {
            Action = "video.convert", Input = RoutineKind.Video, LabelKey = "menu.video.convert", Icon = "convert",
            Parameter = StepParameter.Target, Targets = state => Except(VideoTargets, state),
            Next = (_, step) => To(step) switch
            {
                "GIF" => ChainState.Of(RoutineKind.Image, "GIF"),
                "M4A" => ChainState.Of(RoutineKind.Audio, "M4A"),
                var target => ChainState.Of(RoutineKind.Video, target),
            },
        },
        new()
        {
            Action = "video.extractAudio", Input = RoutineKind.Video, LabelKey = "menu.video.extractAudio", Icon = "extract",
            Parameter = StepParameter.Target, Targets = _ => AudioTargets,
            Next = (_, step) => ChainState.Of(RoutineKind.Audio, To(step)),
        },
        new()
        {
            Action = "video.resize", Input = RoutineKind.Video, LabelKey = "menu.video.resize", Icon = "resize",
            Parameter = StepParameter.Scale,
        },
        new()
        {
            Action = "video.rotate", Input = RoutineKind.Video, LabelKey = "menu.video.rotate", Icon = "rotate",
            Parameter = StepParameter.Angle,
        },
        new()
        {
            Action = "video.thumbnail", Input = RoutineKind.Video, LabelKey = "menu.video.thumbnail", Icon = "thumbnail",
            Manual = true, Next = (_, _) => ChainState.Of(RoutineKind.Image),
        },
        new()
        {
            Action = "video.subtitles", Input = RoutineKind.Video, LabelKey = "menu.video.subtitles", Icon = "subtitles",
            Next = (_, _) => ChainState.Of(RoutineKind.Text),
        },

        new()
        {
            Action = "audio.convert", Input = RoutineKind.Audio, LabelKey = "menu.audio.convert", Icon = "convert",
            Parameter = StepParameter.Target, Targets = state => Except(AudioTargets, state),
            Next = (_, step) => ChainState.Of(RoutineKind.Audio, To(step)),
        },
        new()
        {
            Action = "audio.trim", Input = RoutineKind.Audio, LabelKey = "menu.audio.trim", Icon = "trim",
            Manual = true,
        },
        new()
        {
            Action = "audio.subtitles", Input = RoutineKind.Audio, LabelKey = "menu.audio.subtitles", Icon = "subtitles",
            Next = (_, _) => ChainState.Of(RoutineKind.Text),
        },

        new()
        {
            Action = "text.convert", Input = RoutineKind.Text, LabelKey = "menu.text.convert", Icon = "convert",
            Parameter = StepParameter.Target, Targets = TextTargets, Accepts = state => TextTargets(state).Count > 0,
            Next = (_, step) => ChainState.Of(RoutineKind.Text, To(step)),
        },
        new()
        {
            Action = "text.encode", Input = RoutineKind.Text, LabelKey = "menu.text.encode", Icon = "encode",
            Parameter = StepParameter.Target, Targets = _ => Encodings,
        },
        new()
        {
            Action = "text.lineEndings", Input = RoutineKind.Text, LabelKey = "menu.text.lineEndings", Icon = "lineEndings",
            Parameter = StepParameter.Target, Targets = _ => LineEndings,
        },
        new()
        {
            Action = "json.pretty", Input = RoutineKind.Text, LabelKey = "menu.json.pretty", Icon = "pretty",
            Accepts = AllJson,
        },
        new()
        {
            Action = "json.sort", Input = RoutineKind.Text, LabelKey = "menu.json.sort", Icon = "sort",
            Accepts = AllJson,
        },

        new()
        {
            Action = "pdf.convert", Input = RoutineKind.Pdf, LabelKey = "menu.pdf.convert", Icon = "convert",
            Parameter = StepParameter.Target, Targets = _ => PdfTargets,
            Next = (state, step) => To(step) == "TXT" ? ChainState.Of(RoutineKind.Text, "TXT") : state.End(),
        },

        new()
        {
            Action = "font.convert", Input = RoutineKind.Font, LabelKey = "menu.font.convert", Icon = "convert",
            Parameter = StepParameter.Target, Targets = FontTargets, Accepts = state => FontTargets(state).Count > 0,
            Next = (_, step) => ChainState.Of(RoutineKind.Font, To(step)),
        },
        new()
        {
            Action = "font.split", Input = RoutineKind.Font, LabelKey = "menu.font.split", Icon = "split",
            Accepts = state => state.Formats.Count > 0 && state.Formats.All(FontCollections.Contains),
            Next = (state, _) => state.End(),
        },
    ];

    public static Operation? Find(string action) =>
        All.FirstOrDefault(operation => string.Equals(operation.Action, action, StringComparison.OrdinalIgnoreCase));

    public static IEnumerable<Operation> For(ChainState state) =>
        state.Ended ? [] : All.Where(operation => operation.Input == state.Kind && operation.Accepts(state));

    public static string TargetLabel(string action, string? code) => (action, code?.ToUpperInvariant()) switch
    {
        ("text.encode", "UTF8") => "UTF-8",
        ("text.encode", "UTF8BOM") => "UTF-8 (BOM)",
        ("text.encode", "UTF16") => "UTF-16",
        ("text.encode", "SJIS") => "Shift_JIS",
        ("text.lineEndings", "CRLF") => "CRLF (Windows)",
        ("text.lineEndings", "LF") => "LF (Unix)",
        _ => code ?? string.Empty,
    };

    private static string To(RoutineStep step) => (step["to"] ?? string.Empty).ToUpperInvariant();

    private static IReadOnlyList<string> Except(IEnumerable<string> targets, ChainState state) =>
        targets.Where(target => !string.Equals(target, state.Single, StringComparison.OrdinalIgnoreCase)).ToList();

    private static bool AllJson(ChainState state) =>
        state.Formats.Count > 0 && state.Formats.All(format => string.Equals(format, "JSON", StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<string> TextTargets(ChainState state)
    {
        if (state.Formats.Count == 0) return ["TXT"];

        IEnumerable<string>? shared = null;
        foreach (var format in state.Formats)
        {
            var targets = TextTargetsFrom(format.ToUpperInvariant());
            shared = shared is null ? targets : shared.Intersect(targets);
        }
        return shared?.ToList() ?? [];
    }

    private static string[] TextTargetsFrom(string format) => format switch
    {
        "TXT" => [],
        "CSV" => ["TXT", "JSON", "XML", "HTML", "MD"],
        "JSON" => ["TXT", "CSV", "XML"],
        "XML" => ["TXT", "JSON"],
        "INI" or "CFG" => ["TXT", "JSON", "XML"],
        _ => ["TXT"],
    };

    private static IReadOnlyList<string> FontTargets(ChainState state)
    {
        if (state.Formats.Count == 0) return [];
        if (state.Formats.All(SingleFonts.Contains)) return Except(SingleFonts, state);
        if (state.Formats.All(FontCollections.Contains)) return Except(FontCollections, state);
        return [];
    }
}
