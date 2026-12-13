using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Core.Model
{
    /// <summary>
    /// Mouse zoom for the WPF page views (images, PDF pages, booklet spreads):
    /// wheel zooms at the cursor, double-click zooms in on a point / back to fit,
    /// drag pans (left button when not drawing; right or middle button always).
    /// </summary>
    internal sealed class ZoomController
    {
        private readonly FrameworkElement _viewport;
        private readonly MatrixTransform _transform = new();
        private Point? _panFrom;
        private MouseButton _panButton;

        public ZoomController(FrameworkElement viewport, UIElement surface)
        {
            _viewport = viewport;
            surface.RenderTransform = _transform;

            viewport.PreviewMouseWheel += OnWheel;
            viewport.PreviewMouseDown += OnMouseDown;
            viewport.PreviewMouseMove += OnMouseMove;
            viewport.PreviewMouseUp += OnMouseUp;
            viewport.LostMouseCapture += (_, _) => _panFrom = null;
            viewport.SizeChanged += (_, _) => Reset();
        }

        /// <summary>When false (pen mode), left-drag and double-click belong to the drawing surface.</summary>
        public bool LeftButtonGestures { get; set; } = true;

        /// <summary>When false, nothing is zoomable (e.g. the WebView2 is showing, which zooms by itself).</summary>
        public bool IsEnabled { get; set; } = true;

        public double Scale => ZoomMath.ScaleOf(_transform.Matrix);

        public void Reset() => Set(Matrix.Identity);

        private Size ViewportSize => new(_viewport.ActualWidth, _viewport.ActualHeight);

        private void Set(Matrix m)
        {
            _transform.Matrix = m;
            _viewport.Cursor = !IsEnabled || !LeftButtonGestures ? null : ZoomMath.ScaleOf(m) > 1 ? Cursors.SizeAll : null;
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (!IsEnabled)
                return;

            var factor = e.Delta > 0 ? ZoomMath.WheelStep : 1 / ZoomMath.WheelStep;
            Set(ZoomMath.ZoomAt(_transform.Matrix, e.GetPosition(_viewport), factor, ViewportSize));
            e.Handled = true;
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!IsEnabled)
                return;

            var left = e.ChangedButton == MouseButton.Left;
            if (left && !LeftButtonGestures)
                return;

            if (left && e.ClickCount == 2)
            {
                Set(ZoomMath.Toggle(_transform.Matrix, e.GetPosition(_viewport), ViewportSize));
                e.Handled = true;
                return;
            }

            if (Scale > 1 && (left || e.ChangedButton is MouseButton.Right or MouseButton.Middle))
            {
                _panFrom = e.GetPosition(_viewport);
                _panButton = e.ChangedButton;
                _viewport.CaptureMouse();
                e.Handled = true;
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_panFrom is not { } from)
                return;

            var now = e.GetPosition(_viewport);
            Set(ZoomMath.Pan(_transform.Matrix, now - from, ViewportSize));
            _panFrom = now;
            e.Handled = true;
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_panFrom is null || e.ChangedButton != _panButton)
                return;

            _panFrom = null;
            _viewport.ReleaseMouseCapture();
            e.Handled = true;
        }
    }
}
