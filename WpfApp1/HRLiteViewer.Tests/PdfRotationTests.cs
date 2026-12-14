using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Core.Model;
using PdfSharp.Pdf;

namespace HRLiteViewer.Tests;

/// <summary>Ink must land where it was drawn on screen, whatever the page's /Rotate flag.</summary>
public class PdfRotationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public async Task Ink_lands_where_it_was_drawn_on_rotated_pages(int rotate)
    {
        using var tmp = new TempFolder();
        var path = Path.Combine(tmp.Root, "r.pdf");
        using (var doc = new PdfDocument()) { var p = doc.AddPage(); p.Rotate = rotate; doc.Save(path); }
        var shown = (await PdfRenderer.RenderAsync(path, 0))!;
        var w = shown.PixelWidth; var h = shown.PixelHeight;
        // dot in top-left 10% of the displayed page
        var strokes = new StrokeCollection { new Stroke(new StylusPointCollection(new[] { new Point(0.1 * w, 0.1 * h), new Point(0.12 * w, 0.1 * h) })) { DrawingAttributes = new DrawingAttributes { Color = Colors.Red, Width = 20, Height = 20 } } };
        var target = Path.Combine(tmp.Root, "s.pdf");
        SignatureExporter.SavePdf(path, 0, new Size(w, h), strokes, Array.Empty<TextAnnotation>(), target);
        var b = new FormatConvertedBitmap((await PdfRenderer.RenderAsync(target, 0))!, PixelFormats.Bgra32, null, 0);
        var stride = b.PixelWidth * 4; var px = new byte[stride * b.PixelHeight]; b.CopyPixels(px, stride, 0);
        double sx = 0, sy = 0; int n = 0;
        for (int y = 0; y < b.PixelHeight; y++) for (int x = 0; x < b.PixelWidth; x++) { int i = y * stride + x * 4; if (px[i + 2] > 180 && px[i + 1] < 90) { sx += x; sy += y; n++; } }
        Assert.True(n > 0, "no ink on the page");
        Assert.Equal(0.11, sx / n / b.PixelWidth, 1);
        Assert.Equal(0.10, sy / n / b.PixelHeight, 1);
    }
}
