namespace Flect.Font;

internal sealed class Split(Request request) : Flect.Dispatch.Batch(request)
{
    private bool _noticeShown;

    public override string Title => Loc.T("menu.font.split");

    protected override async Task ProcessAsync(string path, ITaskProgress progress)
    {
        var settings = Preferences.Current.Font;
        var data = await File.ReadAllBytesAsync(path, progress.Token);
        var faces = await Task.Run(() => FontFile.LoadFaces(data), progress.Token);

        var stem = Path.GetFileNameWithoutExtension(path);
        var folder = Flect.Files.OutputName.DeriveDirectory(path);
        Directory.CreateDirectory(folder);

        var converted = false;
        try
        {
            for (int index = 0; index < faces.Count; index++)
            {
                progress.Token.ThrowIfCancellationRequested();
                var face = faces[index];
                var format = Target(settings.SplitFormat, face);
                var (bytes, changed) = await Task.Run(() => FontFile.Encode(face, format, settings.Woff2Compression, progress.Token), progress.Token);
                converted |= changed;

                var name = FontFace.FileName(face, settings.SplitNaming, stem, index);
                await File.WriteAllBytesAsync(Unique(folder, name, FontFile.Extension(format)), bytes, progress.Token);
            }
        }
        catch
        {
            try { Directory.Delete(folder, recursive: true); }
            catch (Exception) { }
            throw;
        }

        if (converted && !_noticeShown)
        {
            _noticeShown = true;
            progress.Info(Loc.T("msg.fontOutlinesConverted"));
        }
    }

    private static FontFormat Target(FontSplitFormat format, Flect.Font.Sfnt.SfntFont face) => format switch
    {
        FontSplitFormat.Ttf => FontFormat.Ttf,
        FontSplitFormat.Otf => FontFormat.Otf,
        FontSplitFormat.Woff => FontFormat.Woff,
        FontSplitFormat.Woff2 => FontFormat.Woff2,
        _ => FontFile.NativeFormat(face),
    };

    private static string Unique(string folder, string name, string extension)
    {
        var candidate = Path.Combine(folder, name + extension);
        for (int n = 2; File.Exists(candidate); n++) candidate = Path.Combine(folder, $"{name} ({n}){extension}");
        return candidate;
    }
}
