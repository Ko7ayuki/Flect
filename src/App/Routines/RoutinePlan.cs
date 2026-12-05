using System.Globalization;

namespace Flect.Routines;

internal sealed record PlanWalk(IReadOnlyList<ChainState> Before, IReadOnlyList<bool> Valid, ChainState Final)
{
    public bool AllValid => Valid.All(valid => valid);

    public int InvalidCount => Valid.Count(valid => !valid);
}

internal static class RoutinePlan
{
    private const string Separator = " → ";

    public static ChainState Start(RoutineKind kind, IEnumerable<string> extensions) =>
        new(kind, RoutineFormats.Labels(kind, extensions));

    public static PlanWalk Walk(RoutineKind kind, IEnumerable<string> extensions, IReadOnlyList<RoutineStep> steps)
    {
        var state = Start(kind, extensions);
        var before = new List<ChainState>();
        var valid = new List<bool>();

        foreach (var step in steps)
        {
            before.Add(state);
            var operation = Operations.Find(step.Action);
            valid.Add(operation is not null && operation.Fits(state, step));
            if (operation is null || state.Ended) continue;
            state = operation.Next(state, step);
        }
        return new PlanWalk(before, valid, state);
    }

    public static List<RoutineStep> Steps(Routine routine) => routine.Steps.Select(RoutineStep.Parse).ToList();

    public static bool IsRunnable(Routine routine)
    {
        if (routine.Extensions.Count == 0 || routine.Steps.Count == 0) return false;
        return Walk(routine.Kind, routine.Extensions, Steps(routine)).AllValid;
    }

    public static bool IsManual(IEnumerable<RoutineStep> steps) =>
        steps.Any(step => Operations.Find(step.Action)?.IsManual(step) == true);

    public static string AutoName(IEnumerable<RoutineStep> steps) =>
        string.Join(Separator, steps.Select(step => Operations.Find(step.Action)?.Label ?? step.Action));

    public static string DisplayName(Routine routine)
    {
        var name = routine.Name.Trim();
        if (name.Length > 0) return name;

        var automatic = AutoName(Steps(routine));
        return automatic.Length > 0 ? automatic : Loc.T("menu.routine");
    }

    public static string KindName(RoutineKind kind) => kind switch
    {
        RoutineKind.Video => Loc.T("menu.video"),
        RoutineKind.Audio => Loc.T("menu.audio"),
        RoutineKind.Text => Loc.T("menu.text"),
        RoutineKind.Pdf => Loc.T("menu.pdf"),
        RoutineKind.Font => Loc.T("menu.font"),
        _ => Loc.T("menu.image"),
    };

    public static string KindTag(RoutineKind kind) => kind switch
    {
        RoutineKind.Video => "video",
        RoutineKind.Audio => "audio",
        RoutineKind.Text => "text",
        RoutineKind.Pdf => "pdf",
        RoutineKind.Font => "font",
        _ => "image",
    };

    public static string Describe(Operation operation, RoutineStep step, ChainState before, long discordBytes)
    {
        switch (operation.Parameter)
        {
            case StepParameter.Target:
                return Loc.F("settings.routine.to", Operations.TargetLabel(operation.Action, step["to"]));

            case StepParameter.Bytes:
                return Bytes(step["bytes"]);

            case StepParameter.VideoBytes:
                return string.Equals(step["preset"], "discord", StringComparison.OrdinalIgnoreCase)
                    ? Loc.F("settings.routine.discord", Size(discordBytes))
                    : Bytes(step["bytes"]);

            case StepParameter.Scale:
                if (PixelSize(step) is { } size) return size;
                if (string.Equals(step["scale"], "custom", StringComparison.OrdinalIgnoreCase)) return Loc.T("settings.routine.ask");
                return Number(step["scale"]) + "%";

            case StepParameter.Angle:
                return Number(step["deg"]) + "°";
        }

        if (operation.Manual) return Loc.T("settings.routine.manual");

        var after = operation.Next(before, step);
        if (after.Ended || after.Kind == before.Kind) return string.Empty;
        return Loc.F("settings.routine.becomes", KindName(after.Kind));
    }

    private static string Bytes(string? value)
    {
        if (string.Equals(value, "custom", StringComparison.OrdinalIgnoreCase)) return Loc.T("settings.routine.ask");
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bytes) && bytes > 0
            ? Size(bytes)
            : string.Empty;
    }

    public static string Size(long bytes) =>
        System.Text.RegularExpressions.Regex.Replace(Flect.Display.Format.Bytes(bytes), @"(\.\d*?)0+(?= )", "$1")
            .Replace(". ", " ", StringComparison.Ordinal);

    private static string? PixelSize(RoutineStep step)
    {
        var width = step["w"];
        var height = step["h"];
        if (string.IsNullOrEmpty(width) && string.IsNullOrEmpty(height)) return null;

        static string Side(string? value) =>
            string.IsNullOrEmpty(value) || value == "0" ? Loc.T("settings.routine.auto") : value;
        return $"{Side(width)} × {Side(height)} px";
    }

    private static string Number(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("0.##", CultureInfo.CurrentCulture)
            : value ?? string.Empty;
}
