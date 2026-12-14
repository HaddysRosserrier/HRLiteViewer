using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Core.Model;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;

namespace HRLiteViewer.Tests;

/// <summary>Text boxes from edit mode end up where they were placed, upright, and (in PDFs) as real text.</summary>
public class TextAnnotationTests : IDisposable
{
    private readonly TempFolder _tmp = new();
    public void Dispose() => _tmp.Dispose();

    private static readonly System.Windows.Ink.StrokeCollection NoStrokes = new();

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public async Task Pdf_text_is_placed_where_typed_and_reads_upright(int rotate)
    {
        var path = Path.Combine(_tmp.Root, "r.pdf");
        using (var doc = new PdfDocument()) { doc.AddPage().Rotate = rotate; doc.Save(path); }
        var shown = (await PdfRenderer.RenderAsync(path, 0))!;
        double w = shown.PixelWidth, h = shown.PixelHeight;

        // Big red "WWWWWW" starting 10% in from the displayed top-left.
        var text = new TextAnnotation("WWWWWW", new Point(0.1 * w, 0.1 * h), h * 0.04, Colors.Red);
        var target = Path.Combine(_tmp.Root, "s.pdf");
        SignatureExporter.SavePdf(path, 0, new Size(w, h), NoStrokes, new[] { text }, target);

        var (left, top, right, bottom) = RedBounds((await PdfRenderer.RenderAsync(target, 0))!);
        Assert.Equal(0.10, left, 1);
        Assert.Equal(0.10, top, 1);
        // Upright: a row of letters is much wider than tall on screen.
        Assert.True((right - left) * w > 3 * (bottom - top) * h, $"text box {(right - left) * w:F0}x{(bottom - top) * h:F0} is not horizontal");
    }

    [Fact]
    public void Pdf_text_is_real_text_not_pixels()
    {
        var path = Path.Combine(_tmp.Root, "t.pdf");
        using (var doc = new PdfDocument()) { doc.AddPage(); doc.Save(path); }
        var target = Path.Combine(_tmp.Root, "t-signed.pdf");

        SignatureExporter.SavePdf(path, 0, new Size(612, 792), NoStrokes,
            new[] { new TextAnnotation("Approved\nJane", new Point(50, 50), 14, Colors.Black) }, target);

        using var signed = PdfReader.Open(target, PdfDocumentOpenMode.Import);
        var shown = string.Concat(Strings(ContentReader.ReadContent(signed.Pages[0])));
        Assert.Contains("Approved", shown);
        Assert.Contains("Jane", shown); // second line
    }

    [Fact]
    public void Image_text_is_drawn_at_full_resolution()
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var source = BitmapSource.Create(1000, 500, 96, 96, PixelFormats.Bgra32, null,
                    Enumerable.Repeat((byte)255, 1000 * 500 * 4).ToArray(), 1000 * 4);
                var target = Path.Combine(_tmp.Root, "t.png");

                // Shown at 200x100; text placed at (100, 50) = the image centre.
                SignatureExporter.SaveImage(source, new Size(200, 100), NoStrokes,
                    new[] { new TextAnnotation("WWW", new Point(100, 50), 10, Colors.Red) }, target);

                var saved = BitmapFrame.Create(new Uri(target), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                Assert.Equal(1000, saved.PixelWidth);
                var (left, top, _, _) = RedBounds(saved);
                Assert.Equal(0.5, left, 1);
                Assert.Equal(0.5, top, 1);
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static IEnumerable<string> Strings(CObject obj) => obj switch
    {
        CString s => new[] { s.Value },
        CSequence seq => seq.SelectMany(Strings),
        COperator op => op.Operands.SelectMany(Strings),
        _ => Enumerable.Empty<string>()
    };

    /// <summary>Bounds of the red pixels as fractions of the image (left, top, right, bottom).</summary>
    private static (double, double, double, double) RedBounds(BitmapSource bitmap)
    {
        var b = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var stride = b.PixelWidth * 4;
        var px = new byte[stride * b.PixelHeight];
        b.CopyPixels(px, stride, 0);
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (var y = 0; y < b.PixelHeight; y++)
            for (var x = 0; x < b.PixelWidth; x++)
            {
                var i = y * stride + x * 4;
                if (px[i + 2] > 180 && px[i + 1] < 100 && px[i] < 100)
                {
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
            }
        Assert.True(maxX >= 0, "no red text found");
        return ((double)minX / b.PixelWidth, (double)minY / b.PixelHeight, (double)maxX / b.PixelWidth, (double)maxY / b.PixelHeight);
    }
}
