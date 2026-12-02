namespace Flect.Font;

internal sealed class Convert(Request request) : Flect.Dispatch.Batch(request)
{
    private FontFormat _target = FontFormat.Ttf;
    private bool _noticeShown;

    public override string Title => Loc.T("menu.font.convert");

    public override bool Configure()
    {
        _target = FontFile.Parse(Request["to"]) ?? FontFormat.Ttf;
        return true;
    }

    protected override async Task ProcessAsync(string path, ITaskProgress progress)
    {
        var compression = Preferences.Current.Font.Woff2Compression;
        var data = await File.ReadAllBytesAsync(path, progress.Token);
        var (bytes, converted) = await Task.Run(() => FontFile.Convert(data, _target, compression, progress.Token), progress.Token);

        var output = Flect.Files.OutputName.Derive(path, string.Empty, FontFile.Extension(_target));
        using var working = new Flect.Files.TempFile(output);
        await File.WriteAllBytesAsync(output, bytes, progress.Token);
        working.Keep();

        if (converted && !_noticeShown)
        {
            _noticeShown = true;
            progress.Info(Loc.T("msg.fontOutlinesConverted"));
        }
    }
}
