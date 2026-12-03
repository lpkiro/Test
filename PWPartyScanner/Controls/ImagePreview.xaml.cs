using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PWPartyScanner.Controls;

public partial class ImagePreview : UserControl
{
    private double _zoom = 1;
    private Point? _dragStart;
    private double _horizontalStart;
    private double _verticalStart;

    public ImagePreview()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateImageSize();
    }

    private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateImageSize();

    private void UpdateImageSize()
    {
        var source = PreviewImage.Source;
        if (source is null || Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0) return;

        var fit = Math.Min(Viewport.ActualWidth / source.Width, Viewport.ActualHeight / source.Height);
        PreviewImage.Width = source.Width * fit * _zoom;
        PreviewImage.Height = source.Height * fit * _zoom;
        Viewport.Cursor = _zoom > 1 ? Cursors.SizeAll : Cursors.Arrow;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ChangeZoom(1.25);

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ChangeZoom(1 / 1.25);

    private void ChangeZoom(double factor)
    {
        var previousZoom = _zoom;
        _zoom = Math.Clamp(_zoom * factor, 1, 8);
        if (_zoom == previousZoom) return;

        var horizontalCenter = Viewport.HorizontalOffset + Viewport.ViewportWidth / 2;
        var verticalCenter = Viewport.VerticalOffset + Viewport.ViewportHeight / 2;
        UpdateImageSize();
        Viewport.UpdateLayout();
        Viewport.ScrollToHorizontalOffset(horizontalCenter * _zoom / previousZoom - Viewport.ViewportWidth / 2);
        Viewport.ScrollToVerticalOffset(verticalCenter * _zoom / previousZoom - Viewport.ViewportHeight / 2);
    }

    private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_zoom <= 1) return;
        _dragStart = e.GetPosition(Viewport);
        _horizontalStart = Viewport.HorizontalOffset;
        _verticalStart = Viewport.VerticalOffset;
        Viewport.CaptureMouse();
        e.Handled = true;
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is null || e.LeftButton != MouseButtonState.Pressed) return;
        var current = e.GetPosition(Viewport);
        Viewport.ScrollToHorizontalOffset(_horizontalStart + _dragStart.Value.X - current.X);
        Viewport.ScrollToVerticalOffset(_verticalStart + _dragStart.Value.Y - current.Y);
    }

    private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _dragStart = null;
        Viewport.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void Viewport_LostMouseCapture(object sender, MouseEventArgs e) => _dragStart = null;
}
