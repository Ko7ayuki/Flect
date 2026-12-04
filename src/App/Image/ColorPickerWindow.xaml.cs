using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Flect.Image;

public partial class ColorPickerWindow : Window
{
    private const double StageMargin = 16;
    private const double WheelStep = 1.25;
    private const double ButtonStep = 1.5;
    private const double MaxZoom = 64;

    private readonly PixelImage _image;
    private readonly DispatcherTimer _copiedTimer;

    private double _zoom = 1;
    private bool _fitting = true;
    private (int X, int Y)? _hovered;
    private (int X, int Y)? _selected;
    private Button? _copiedBox;

    private bool _panning;
    private Point _panOrigin;
    private double _panX;
    private double _panY;

    internal ColorPickerWindow(string path, PixelImage image, BitmapSource bitmap)
    {
        InitializeComponent();

        _image = image;
        Title = $"{Branding.Name} - {Loc.T("menu.image.colorPicker")}";
        NameText.Text = Path.GetFileName(path);
        InfoText.Text = string.Create(CultureInfo.InvariantCulture,
                                      $"{image.FormatName} · {image.Width} × {image.Height}");
        Picture.Source = bitmap;

        if (!image.SupportsAlpha)
        {
            NoAlphaText.Text = Loc.F("dialog.colorPicker.noAlpha", image.FormatName);
            NoAlphaText.Visibility = Visibility.Visible;
        }

        _copiedTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _copiedTimer.Tick += OnCopiedElapsed;

        ApplyZoom(1, null);
        ShowLens();
        ShowSelection();
    }

    private double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private double FitZoom()
    {
        var width = Scroller.ActualWidth - StageMargin * 2 - 1;
        var height = Scroller.ActualHeight - StageMargin * 2 - 1;
        if (width <= 0 || height <= 0) return 1;
        return Math.Min(width / _image.Width, height / _image.Height) * DpiScale;
    }

    private void Fit()
    {
        _fitting = true;
        ApplyZoom(FitZoom(), null);
    }

    private void ZoomBy(double factor, Point? anchor)
    {
        _fitting = false;
        ApplyZoom(_zoom * factor, anchor ?? new Point(Scroller.ViewportWidth / 2, Scroller.ViewportHeight / 2));
    }

    private void ApplyZoom(double zoom, Point? anchor)
    {
        var fit = FitZoom();
        zoom = Math.Clamp(zoom, Math.Min(fit, 1), Math.Max(MaxZoom, fit));

        Point? focus = null;
        if (anchor is Point viewport && Picture.ActualWidth > 0 && Picture.ActualHeight > 0)
        {
            var local = Scroller.TranslatePoint(viewport, Picture);
            focus = new Point(local.X / Picture.ActualWidth, local.Y / Picture.ActualHeight);
        }

        _zoom = zoom;
        var scale = _zoom / DpiScale;
        Picture.Width = _image.Width * scale;
        Picture.Height = _image.Height * scale;
        RenderOptions.SetBitmapScalingMode(Picture, _zoom >= 1
            ? BitmapScalingMode.NearestNeighbor
            : BitmapScalingMode.HighQuality);
        ZoomText.Text = string.Create(CultureInfo.InvariantCulture, $"{_zoom * 100:0}%");

        if (focus is not Point relative || anchor is not Point target) return;

        Scroller.UpdateLayout();
        var moved = Picture.TranslatePoint(
            new Point(relative.X * Picture.ActualWidth, relative.Y * Picture.ActualHeight), Scroller);
        Scroller.ScrollToHorizontalOffset(Scroller.HorizontalOffset + moved.X - target.X);
        Scroller.ScrollToVerticalOffset(Scroller.VerticalOffset + moved.Y - target.Y);
    }

    private (int X, int Y)? PixelAt(MouseEventArgs e)
    {
        if (Picture.ActualWidth <= 0 || Picture.ActualHeight <= 0) return null;

        var point = e.GetPosition(Picture);
        var x = (int)Math.Floor(point.X * _image.Width / Picture.ActualWidth);
        var y = (int)Math.Floor(point.Y * _image.Height / Picture.ActualHeight);
        if (x < 0 || y < 0 || x >= _image.Width || y >= _image.Height) return null;
        return (x, y);
    }

    private void OnPictureMove(object sender, MouseEventArgs e)
    {
        if (_panning) return;

        var pixel = PixelAt(e);
        if (pixel is { } picked && e.LeftButton == MouseButtonState.Pressed) Select(picked);
        if (pixel == _hovered) return;
        _hovered = pixel;
        ShowLens();
    }

    private void OnPictureLeave(object sender, MouseEventArgs e)
    {
        if (_hovered is null) return;
        _hovered = null;
        ShowLens();
    }

    private void OnPictureDown(object sender, MouseButtonEventArgs e)
    {
        if (PixelAt(e) is not { } pixel) return;
        Select(pixel);
        _hovered = pixel;
        ShowLens();
        e.Handled = true;
    }

    private void Select((int X, int Y) pixel)
    {
        if (_selected == pixel) return;
        _selected = pixel;
        ShowSelection();
    }

    private void ShowLens()
    {
        var focus = _hovered ?? _selected;
        if (focus is (int x, int y) && _image.TryGet(x, y, out var color))
        {
            Lens.Show(_image, x, y);
            Paint(HoverSwatch, HoverFill, color);
            HoverText.Text = ColorCode.Hex(color);
            HoverPosition.Text = ColorCode.Position(x, y);
            HoverPosition.Visibility = Visibility.Visible;
            return;
        }

        Lens.Clear();
        Paint(HoverSwatch, HoverFill, null);
        HoverText.Text = "-";
        HoverPosition.Text = string.Empty;
        HoverPosition.Visibility = Visibility.Collapsed;
    }

    private void ShowSelection()
    {
        if (_selected is (int x, int y) && _image.TryGet(x, y, out var color))
        {
            Paint(SelectedSwatch, SelectedFill, color);
            SelectedPosition.Text = ColorCode.Position(x, y);
            SelectedPosition.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
            HexBox.Tag = ColorCode.Hex(color);
            RgbBox.Tag = ColorCode.Rgb(color);
            RgbaBox.Tag = ColorCode.Rgba(color);
            HexRow.IsEnabled = RgbRow.IsEnabled = true;
            RgbaRow.IsEnabled = _image.SupportsAlpha;
        }
        else
        {
            Paint(SelectedSwatch, SelectedFill, null);
            SelectedPosition.Text = Loc.T("dialog.colorPicker.empty");
            SelectedPosition.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
            HexBox.Tag = RgbBox.Tag = RgbaBox.Tag = null;
            HexRow.IsEnabled = RgbRow.IsEnabled = RgbaRow.IsEnabled = false;
        }
        ShowCodes();
    }

    private void ShowCodes()
    {
        foreach (var box in new[] { HexBox, RgbBox, RgbaBox })
        {
            box.Content = box == _copiedBox ? Loc.T("common.copied") : box.Tag as string ?? "-";
        }
    }

    private static void Paint(Border swatch, Border fill, Color? color)
    {
        if (color is Color value)
        {
            swatch.ClearValue(Border.BackgroundProperty);
            fill.Background = new SolidColorBrush(value);
        }
        else
        {
            swatch.Background = Brushes.Transparent;
            fill.Background = null;
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (sender is not Button box || box.Tag is not string value || value.Length == 0) return;

        try
        {
            Clipboard.SetText(value);
        }
        catch (Exception)
        {
            Flect.Display.Notice.Error(Loc.T("common.copyFailed"));
            return;
        }

        _copiedBox = box;
        _copiedTimer.Stop();
        _copiedTimer.Start();
        ShowCodes();
    }

    private void OnCopiedElapsed(object? sender, EventArgs e)
    {
        _copiedTimer.Stop();
        _copiedBox = null;
        ShowCodes();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        ZoomBy(Math.Pow(WheelStep, e.Delta / 120.0), e.GetPosition(Scroller));
    }

    private void OnPanStart(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle) return;

        _panning = true;
        _panOrigin = e.GetPosition(Scroller);
        _panX = Scroller.HorizontalOffset;
        _panY = Scroller.VerticalOffset;
        Mouse.OverrideCursor = Cursors.SizeAll;
        Scroller.CaptureMouse();
        e.Handled = true;
    }

    private void OnPanMove(object sender, MouseEventArgs e)
    {
        if (!_panning) return;

        var point = e.GetPosition(Scroller);
        Scroller.ScrollToHorizontalOffset(_panX - (point.X - _panOrigin.X));
        Scroller.ScrollToVerticalOffset(_panY - (point.Y - _panOrigin.Y));
        e.Handled = true;
    }

    private void OnPanEnd(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || !_panning) return;
        Scroller.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void OnPanLost(object sender, MouseEventArgs e)
    {
        if (!_panning) return;
        _panning = false;
        Mouse.OverrideCursor = null;
    }

    private void OnViewportChanged(object sender, SizeChangedEventArgs e)
    {
        if (_fitting) Fit();
        else ApplyZoom(_zoom, null);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (_fitting) Fit();
        else ApplyZoom(_zoom, null);
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) => ZoomBy(ButtonStep, null);

    private void OnZoomOut(object sender, RoutedEventArgs e) => ZoomBy(1 / ButtonStep, null);

    private void OnFit(object sender, RoutedEventArgs e) => Fit();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var control = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        switch (e.Key)
        {
            case Key.Escape:
                Close();
                e.Handled = true;
                break;
            case Key.OemPlus or Key.Add:
                ZoomBy(ButtonStep, null);
                e.Handled = true;
                break;
            case Key.OemMinus or Key.Subtract:
                ZoomBy(1 / ButtonStep, null);
                e.Handled = true;
                break;
            case Key.D0 or Key.NumPad0 when control:
                Fit();
                e.Handled = true;
                break;
            case Key.D1 or Key.NumPad1 when control:
                _fitting = false;
                ApplyZoom(1, new Point(Scroller.ViewportWidth / 2, Scroller.ViewportHeight / 2));
                e.Handled = true;
                break;
        }
        base.OnKeyDown(e);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _copiedTimer.Stop();
        _copiedTimer.Tick -= OnCopiedElapsed;
        Mouse.OverrideCursor = null;
        Picture.Source = null;
    }
}
