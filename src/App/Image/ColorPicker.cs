using System.Windows.Media.Imaging;

namespace Flect.Image;

internal sealed class ColorPicker(Request request) : TaskBase(request)
{
    private PixelImage? _image;
    private BitmapSource? _bitmap;

    public override string Title => Loc.T("menu.image.colorPicker");

    public override bool ShowsProgress => false;

    public override async Task RunAsync(ITaskProgress progress)
    {
        var path = Request.Paths[0];
        try
        {
            (_image, _bitmap) = await Task.Run(() =>
            {
                var image = PixelImage.Load(path);
                return (image, image.ToBitmap());
            }, progress.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException(Loc.F("dialog.colorPicker.openFailed", ex.Message), ex);
        }
    }

    public override void Present()
    {
        if (_image is null || _bitmap is null) return;
        new ColorPickerWindow(Request.Paths[0], _image, _bitmap).Show();
    }
}
