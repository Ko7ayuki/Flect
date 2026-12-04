using ImageMagick;
using Color = System.Windows.Media.Color;
using Drawables = ImageMagick.Drawing.Drawables;

namespace Evals.Image;

[Collection(Serial.Name)]
public sealed class ColorPickerTests
{
    [Fact]
    public async Task PngKeepsOpaqueAndTransparentPixels()
    {
        var folder = Paths.NewFolder("color-png");
        var input = await Fixtures.CopyAsync("alpha.png", folder);

        var image = PixelImage.Load(input);

        Assert.Equal((300, 200), (image.Width, image.Height));
        Assert.Equal("PNG", image.FormatName);
        Assert.True(image.SupportsAlpha);
        Assert.True(image.TryGet(150, 100, out var inside));
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), inside);
        Assert.True(image.TryGet(10, 10, out var outside));
        Assert.Equal(0, outside.A);
        Assert.False(image.TryGet(300, 0, out _));
        Assert.False(image.TryGet(0, 200, out _));
        Assert.False(image.TryGet(-1, 0, out _));
    }

    [Fact]
    public async Task JpegReportsNoAlpha()
    {
        var folder = Paths.NewFolder("color-jpg");
        var input = await Fixtures.CopyAsync("photo.jpg", folder);

        var image = PixelImage.Load(input);

        Assert.Equal("JPG", image.FormatName);
        Assert.False(image.SupportsAlpha);
        Assert.True(image.TryGet(200, 150, out var orange));
        Assert.Equal(255, orange.A);
        Assert.InRange(orange.R, 245, 255);
        Assert.InRange(orange.G, 155, 175);
        Assert.InRange(orange.B, 0, 12);
    }

    [Fact]
    public async Task JpegRenamedToPngStillReportsNoAlpha()
    {
        var folder = Paths.NewFolder("color-renamed");
        var input = await Fixtures.CopyAsync("photo.jpg", folder, "photo.png");

        var image = PixelImage.Load(input);

        Assert.False(image.SupportsAlpha);
    }

    [Fact]
    public async Task AnimatedGifShowsTheFirstFrame()
    {
        var folder = Paths.NewFolder("color-gif");
        var input = await Fixtures.CopyAsync("animated.gif", folder);

        var image = PixelImage.Load(input);

        Assert.True(image.SupportsAlpha);
        Assert.True(image.TryGet(60, 40, out var color));
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), color);
    }

    [Fact]
    public void IconUsesTheLargestFrame()
    {
        var folder = Paths.NewFolder("color-ico");
        var input = Path.Combine(folder, "sizes.ico");
        using (var frames = new MagickImageCollection())
        {
            frames.Add(new MagickImage(MagickColors.Blue, 16, 16));
            frames.Add(new MagickImage(MagickColors.Red, 48, 48));
            frames.Write(input, MagickFormat.Ico);
        }

        var image = PixelImage.Load(input);

        Assert.Equal((48, 48), (image.Width, image.Height));
        Assert.Equal("ICO", image.FormatName);
        Assert.True(image.TryGet(24, 24, out var color));
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), color);
    }

    [Fact]
    public void GrayscaleKeepsItsLevel()
    {
        var folder = Paths.NewFolder("color-gray");
        var input = Path.Combine(folder, "gray.png");
        using (var source = new MagickImage(new MagickColor(128, 128, 128), 20, 20))
        {
            source.ColorType = ColorType.Grayscale;
            source.Write(input, MagickFormat.Png8);
        }

        var image = PixelImage.Load(input);

        Assert.True(image.TryGet(5, 5, out var color));
        Assert.Equal(Color.FromArgb(255, 128, 128, 128), color);
    }

    [Fact]
    public void CmykIsConvertedToRgb()
    {
        var folder = Paths.NewFolder("color-cmyk");
        var input = Path.Combine(folder, "cmyk.jpg");
        using (var source = new MagickImage(MagickColors.Red, 20, 20))
        {
            source.ColorSpace = ColorSpace.CMYK;
            source.Quality = 100;
            source.Write(input, MagickFormat.Jpeg);
        }

        var image = PixelImage.Load(input);

        Assert.True(image.TryGet(5, 5, out var color));
        Assert.InRange(color.R, 240, 255);
        Assert.InRange(color.G, 0, 15);
        Assert.InRange(color.B, 0, 15);
    }

    [Fact]
    public void WebpKeepsItsTransparency()
    {
        var folder = Paths.NewFolder("color-webp");
        var input = Path.Combine(folder, "alpha.webp");
        using (var source = new MagickImage(MagickColors.Transparent, 40, 40))
        {
            new Drawables().FillColor(new MagickColor(0, 0, 255, 128)).Rectangle(10, 10, 29, 29).Draw(source);
            source.Settings.SetDefine(MagickFormat.WebP, "lossless", true);
            source.Write(input, MagickFormat.WebP);
        }

        var image = PixelImage.Load(input);

        Assert.Equal("WEBP", image.FormatName);
        Assert.True(image.SupportsAlpha);
        Assert.True(image.TryGet(0, 0, out var corner));
        Assert.Equal(0, corner.A);
        Assert.True(image.TryGet(20, 20, out var middle));
        Assert.Equal(Color.FromArgb(128, 0, 0, 255), middle);
    }

    [Fact]
    public void SvgKeepsItsTransparency()
    {
        var folder = Paths.NewFolder("color-svg");
        var input = Path.Combine(folder, "shape.svg");
        File.WriteAllText(input,
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"40\">" +
            "<rect x=\"10\" y=\"10\" width=\"20\" height=\"20\" fill=\"#00ff00\"/></svg>");

        var image = PixelImage.Load(input);

        Assert.Equal("SVG", image.FormatName);
        Assert.True(image.SupportsAlpha);
        Assert.Equal((40, 40), (image.Width, image.Height));
        Assert.True(image.TryGet(1, 1, out var corner));
        Assert.Equal(0, corner.A);
        Assert.True(image.TryGet(20, 20, out var middle));
        Assert.Equal(Color.FromArgb(255, 0, 255, 0), middle);
    }

    [Fact]
    public void CodesAreWrittenAsPlainNumbers()
    {
        var color = Color.FromArgb(128, 255, 128, 0);

        Assert.Equal("#FF8000", ColorCode.Hex(color));
        Assert.Equal("255, 128, 0", ColorCode.Rgb(color));
        Assert.Equal("255, 128, 0, 128", ColorCode.Rgba(color));
        Assert.Equal("X 12, Y 3", ColorCode.Position(12, 3));
    }

    [Fact]
    public void UnreadableFileFailsToLoad()
    {
        var folder = Paths.NewFolder("color-broken");
        var input = Path.Combine(folder, "broken.png");
        File.WriteAllBytes(input, [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02]);

        Assert.ThrowsAny<Exception>(() => PixelImage.Load(input));
    }
}
