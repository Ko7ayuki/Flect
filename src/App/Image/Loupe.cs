using System.Windows;
using System.Windows.Media;

namespace Flect.Image;

internal sealed class Loupe : FrameworkElement
{
    public const int Span = 11;

    private static readonly Brush LightCheck = Frozen(new SolidColorBrush(Colors.White));
    private static readonly Brush DarkCheck = Frozen(new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xD8)));
    private static readonly Pen OuterRing = Frozen(new Pen(new SolidColorBrush(Colors.Black), 1));
    private static readonly Pen InnerRing = Frozen(new Pen(new SolidColorBrush(Colors.White), 1));

    private readonly Color?[] _cells = new Color?[Span * Span];
    private bool _shown;

    public Loupe()
    {
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        SnapsToDevicePixels = true;
    }

    public void Show(PixelImage image, int x, int y)
    {
        var half = Span / 2;
        for (var row = 0; row < Span; row++)
        {
            for (var column = 0; column < Span; column++)
            {
                _cells[row * Span + column] =
                    image.TryGet(x - half + column, y - half + row, out var color) ? color : null;
            }
        }
        _shown = true;
        InvalidateVisual();
    }

    public void Clear()
    {
        if (!_shown) return;
        _shown = false;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        var size = Math.Min(ActualWidth, ActualHeight) / Span;
        var outside = TryFindResource("Brush.Window") as Brush ?? Brushes.Transparent;
        context.DrawRectangle(outside, null, new Rect(0, 0, size * Span, size * Span));
        if (!_shown || size <= 0) return;

        var half = size / 2;
        for (var index = 0; index < _cells.Length; index++)
        {
            if (_cells[index] is not Color color) continue;

            var cell = new Rect(index % Span * size, index / Span * size, size, size);
            if (color.A < 255)
            {
                context.DrawRectangle(LightCheck, null, cell);
                context.DrawRectangle(DarkCheck, null, new Rect(cell.X, cell.Y, half, half));
                context.DrawRectangle(DarkCheck, null, new Rect(cell.X + half, cell.Y + half, half, half));
            }
            context.DrawRectangle(Frozen(new SolidColorBrush(color)), null, cell);
        }

        var center = new Rect(Span / 2 * size, Span / 2 * size, size, size);
        context.DrawRectangle(null, OuterRing, Rect.Inflate(center, 1, 1));
        context.DrawRectangle(null, InnerRing, center);
    }

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
