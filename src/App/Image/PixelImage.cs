using System.Windows.Media;
using System.Windows.Media.Imaging;
using ImageMagick;

namespace Flect.Image;

internal sealed class PixelImage
{
    private const int Channels = 4;

    private readonly byte[] _bgra;

    private PixelImage(int width, int height, byte[] bgra, MagickFormat format)
    {
        Width = width;
        Height = height;
        _bgra = bgra;
        FormatName = NameOf(format);
        SupportsAlpha = ImageBatch.SupportsAlpha(format);
    }

    public int Width { get; }
    public int Height { get; }
    public string FormatName { get; }
    public bool SupportsAlpha { get; }

    public static PixelImage Load(string path)
    {
        var settings = new MagickReadSettings { BackgroundColor = MagickColors.None };
        using var frames = new MagickImageCollection(path, settings);
        if (frames.Count == 0) throw new InvalidDataException(Path.GetFileName(path));

        var format = frames[0].Format;
        IMagickImage<byte> chosen;
        if (frames.Count > 1 && format == MagickFormat.Gif)
        {
            frames.Coalesce();
            chosen = frames[0];
        }
        else
        {
            chosen = frames.OrderByDescending(frame => (long)frame.Width * frame.Height).First();
        }

        chosen.AutoOrient();
        if (chosen.ColorSpace is not (ColorSpace.sRGB or ColorSpace.Gray))
        {
            chosen.ColorSpace = ColorSpace.sRGB;
        }

        using var pixels = chosen.GetPixelsUnsafe();
        var bgra = pixels.ToByteArray(PixelMapping.BGRA)
            ?? throw new InvalidDataException(Path.GetFileName(path));

        return new PixelImage((int)chosen.Width, (int)chosen.Height, bgra, format);
    }

    public bool TryGet(int x, int y, out Color color)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            color = default;
            return false;
        }

        var offset = ((long)y * Width + x) * Channels;
        color = Color.FromArgb(_bgra[offset + 3], _bgra[offset + 2], _bgra[offset + 1], _bgra[offset]);
        return true;
    }

    public BitmapSource ToBitmap()
    {
        var bitmap = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, _bgra,
                                         Width * Channels);
        bitmap.Freeze();
        return bitmap;
    }

    private static string NameOf(MagickFormat format) => format switch
    {
        MagickFormat.Jpeg or MagickFormat.Jpg or MagickFormat.Jpe or MagickFormat.Pjpeg => "JPG",
        MagickFormat.Svg or MagickFormat.Svgz or MagickFormat.Msvg or MagickFormat.Rsvg => "SVG",
        MagickFormat.Heic or MagickFormat.Heif => "HEIC",
        _ => format.ToString().ToUpperInvariant(),
    };
}
