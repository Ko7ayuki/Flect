namespace Flect.Font;

internal sealed class Combine(Request request) : TaskBase(request)
{
    private FontFormat _target = FontFormat.Ttc;
    private List<FontFace> _faces = [];
    private readonly List<string> _failures = [];
    private string? _output;

    public override string Title => Loc.T("menu.font.combine");

    public override string? Summary => _output is null
        ? null
        : Loc.F("msg.fontCombinedInto", Loc.N("count.fontFace", _faces.Count), Path.GetFileName(_output));

    public override bool Configure()
    {
        _target = FontFile.Parse(Request["to"]) == FontFormat.Otc ? FontFormat.Otc : FontFormat.Ttc;
        var settings = Preferences.Current.Font;

        var faces = new List<FontFace>();
        foreach (var path in Request.Paths)
        {
            try
            {
                faces.AddRange(FontFace.Load(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
            {
                _failures.Add($"{Path.GetFileName(path)} - {ex.Message}");
            }
        }

        faces = Order(faces, settings.CombineOrder);
        if (settings.ConfirmCombineOrder && faces.Count > 1)
        {
            var chosen = Flect.Pdf.Sequence.Ask(faces, face => (face.Label, face.Path), "dialog.fontOrder.title", "dialog.fontOrder.body", "menu.font.combine");
            if (chosen is null) return false;
            faces = [.. chosen];
        }

        _faces = faces;
        return true;
    }

    public override async Task RunAsync(ITaskProgress progress)
    {
        foreach (var failure in _failures) progress.Error(failure);
        if (_faces.Count == 0) return;

        progress.Indeterminate();
        progress.Status(Loc.T("msg.fontCombining"));

        var (bytes, converted, shared) = await Task.Run(() => FontFile.Collect([.. _faces.Select(face => face.Font)], _target, progress.Token), progress.Token);

        var first = _faces[0];
        var extension = FontFile.Extension(_target);
        var name = FontFace.Clean(first.Family) ?? Path.GetFileNameWithoutExtension(first.Path);
        var directory = Path.GetDirectoryName(first.Path) ?? Directory.GetCurrentDirectory();
        var output = Flect.Files.OutputName.Derive(Path.Combine(directory, name + extension), string.Empty, extension);

        using var working = new Flect.Files.TempFile(output);
        await File.WriteAllBytesAsync(output, bytes, progress.Token);
        working.Keep();
        _output = output;

        if (converted) progress.Info(Loc.T("msg.fontOutlinesConverted"));
        if (shared > 0) progress.Info(Loc.N("msg.fontSharedTables", shared));
    }

    internal static List<FontFace> Order(IEnumerable<FontFace> faces, FontFaceOrder order) => order switch
    {
        FontFaceOrder.FileName => [.. faces.OrderBy(face => Path.GetFileName(face.Path), Flect.Files.ExplorerSort.Instance).ThenBy(face => face.Index)],
        _ => [.. faces.OrderBy(face => face.Width).ThenBy(face => face.Weight).ThenBy(face => face.Italic).ThenBy(face => face.FullName, StringComparer.CurrentCultureIgnoreCase)],
    };
}
