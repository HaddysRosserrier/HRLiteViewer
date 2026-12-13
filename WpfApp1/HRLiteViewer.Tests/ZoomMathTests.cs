using System.Windows;
using System.Windows.Media;
using Core.Model;

namespace HRLiteViewer.Tests;

public class ZoomMathTests
{
    private static readonly Size Viewport = new(800, 600);

    [Fact]
    public void Zooming_keeps_the_point_under_the_cursor_fixed()
    {
        var at = new Point(200, 150);

        var m = ZoomMath.ZoomAt(Matrix.Identity, at, 2, Viewport);

        Assert.Equal(2, ZoomMath.ScaleOf(m), 6);
        Assert.Equal(at, m.Transform(at));
    }

    [Fact]
    public void Scale_is_clamped_and_zooming_out_fully_resets()
    {
        var m = Matrix.Identity;
        for (var i = 0; i < 50; i++)
            m = ZoomMath.ZoomAt(m, new Point(400, 300), ZoomMath.WheelStep, Viewport);
        Assert.Equal(ZoomMath.MaxScale, ZoomMath.ScaleOf(m), 6);

        for (var i = 0; i < 50; i++)
            m = ZoomMath.ZoomAt(m, new Point(10, 10), 1 / ZoomMath.WheelStep, Viewport);
        Assert.Equal(Matrix.Identity, m);
    }

    [Fact]
    public void Double_click_zooms_in_then_back_to_fit()
    {
        var at = new Point(400, 300);

        var zoomed = ZoomMath.Toggle(Matrix.Identity, at, Viewport);
        Assert.Equal(ZoomMath.DoubleClickScale, ZoomMath.ScaleOf(zoomed), 6);
        Assert.Equal(at, zoomed.Transform(at));

        Assert.Equal(Matrix.Identity, ZoomMath.Toggle(zoomed, at, Viewport));
    }

    [Fact]
    public void Zooming_near_an_edge_never_leaves_a_gap()
    {
        // Zooming at the very corner would otherwise pull the surface away from the edge.
        var m = ZoomMath.ZoomAt(Matrix.Identity, new Point(0, 0), 3, Viewport);

        Assert.Equal(0, m.OffsetX);
        Assert.Equal(0, m.OffsetY);
    }

    [Fact]
    public void Panning_is_limited_to_the_surface_and_ignored_at_fit()
    {
        Assert.Equal(Matrix.Identity, ZoomMath.Pan(Matrix.Identity, new Vector(50, 50), Viewport));

        var m = ZoomMath.ZoomAt(Matrix.Identity, new Point(400, 300), 2, Viewport);
        m = ZoomMath.Pan(m, new Vector(10_000, -10_000), Viewport);

        Assert.Equal(0, m.OffsetX);                         // left edge at the viewport's left
        Assert.Equal(600 - 600 * 2, m.OffsetY, 6);          // bottom edge at the viewport's bottom
    }
}
