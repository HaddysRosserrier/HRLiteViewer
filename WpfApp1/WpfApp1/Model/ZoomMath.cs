using System.Windows;
using System.Windows.Media;

namespace Core.Model
{
    /// <summary>
    /// Pure zoom/pan arithmetic for a surface that fills a viewport. The matrix maps surface coordinates
    /// to viewport coordinates; the surface never shrinks below the viewport or leaves a gap at an edge.
    /// </summary>
    public static class ZoomMath
    {
        public const double MinScale = 1.0;
        public const double MaxScale = 10.0;
        public const double WheelStep = 1.2;
        public const double DoubleClickScale = 2.5;

        public static double ScaleOf(Matrix m) => m.M11;

        /// <summary>Scales by <paramref name="factor"/> keeping the viewport point <paramref name="at"/> fixed.</summary>
        public static Matrix ZoomAt(Matrix m, Point at, double factor, Size viewport)
        {
            var target = Math.Clamp(ScaleOf(m) * factor, MinScale, MaxScale);
            if (target <= MinScale)
                return Matrix.Identity;

            var applied = target / ScaleOf(m);
            m.ScaleAt(applied, applied, at.X, at.Y);
            return Clamp(m, viewport);
        }

        /// <summary>Double-click behaviour: zoom in on the point when at fit, otherwise back to fit.</summary>
        public static Matrix Toggle(Matrix m, Point at, Size viewport) =>
            ScaleOf(m) > MinScale ? Matrix.Identity : ZoomAt(m, at, DoubleClickScale, viewport);

        public static Matrix Pan(Matrix m, Vector delta, Size viewport)
        {
            if (ScaleOf(m) <= MinScale)
                return Matrix.Identity;

            m.Translate(delta.X, delta.Y);
            return Clamp(m, viewport);
        }

        /// <summary>Keeps the scaled surface covering the whole viewport.</summary>
        public static Matrix Clamp(Matrix m, Size viewport)
        {
            var s = ScaleOf(m);
            m.OffsetX = Math.Clamp(m.OffsetX, viewport.Width - viewport.Width * s, 0);
            m.OffsetY = Math.Clamp(m.OffsetY, viewport.Height - viewport.Height * s, 0);
            return m;
        }
    }
}
