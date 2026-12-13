using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Core.Model;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace HRLiteViewer.Tests;

/// <summary>Real files end to end: Windows PDF rendering, PDFsharp stamping, WPF image flattening.</summary>
public class SigningIntegrationTests : IDisposable
{
    private readonly TempFolder _tmp = new();

    public void Dispose() => _tmp.Dispose();

    private string CreatePdf(int pages)
    {
        var path = Path.Combine(_tmp.Root, "doc.pdf");
        using var doc = new PdfDocument();
        for (var i = 0; i < pages; i++)
            doc.AddPage(); // A4 portrait
        doc.Save(path);
        return path;
    }

    private static StrokeCollection DiagonalStroke(double w, double h) => new()
    {
        new Stroke(new StylusPointCollection(new[] { new Point(0.1 * w, 0.1 * h), new Point(0.5 * w, 0.5 * h), new Point(0.9 * w, 0.2 * h) }))
        {
            DrawingAttributes = new DrawingAttributes { Color = Colors.Red, Width = 4, Height = 4 }
        }
    };

    [Fact]
    public async Task Pdf_pages_are_counted_and_rendered_natively()
    {
        var pdf = CreatePdf(3);

        Assert.Equal(3, PdfRenderer.GetPageCount(pdf));
        Assert.Equal(3, new PdfResource(pdf).Pages.Count);

        var bitmap = await PdfRenderer.RenderAsync(pdf, 1);
        Assert.NotNull(bitmap);
        Assert.True(bitmap!.PixelHeight > bitmap.PixelWidth); // portrait
        Assert.Null(await PdfRenderer.RenderAsync(pdf, 7));
    }

    [Fact]
    public async Task Signed_pdf_keeps_every_page_and_adds_ink_to_one()
    {
        var pdf = CreatePdf(2);
        var target = Path.Combine(_tmp.Root, "doc-signed.pdf");

        SignatureExporter.SavePdf(pdf, 1, new Size(400, 566), DiagonalStroke(400, 566), Array.Empty<TextAnnotation>(), target);

        using (var signed = PdfReader.Open(target, PdfDocumentOpenMode.Import))
            Assert.Equal(2, signed.PageCount);

        // The stamped page now has red pixels; the untouched page doesn't.
        Assert.True(HasRedPixels((await PdfRenderer.RenderAsync(target, 1))!));
        Assert.False(HasRedPixels((await PdfRenderer.RenderAsync(target, 0))!));
    }

    [Fact]
    public void Saving_over_the_source_pdf_works()
    {
        var pdf = CreatePdf(1);

        SignatureExporter.SavePdf(pdf, 0, new Size(100, 141), DiagonalStroke(100, 141), Array.Empty<TextAnnotation>(), pdf);

        using var signed = PdfReader.Open(pdf, PdfDocumentOpenMode.Import);
        Assert.Equal(1, signed.PageCount);
        Assert.Single(Directory.GetFiles(_tmp.Root)); // no temp files left behind
    }

    [Theory]
    [InlineData("signed.png")]
    [InlineData("signed.jpg")]
    public void Signed_image_keeps_full_resolution(string name)
    {
        RunSta(() =>
        {
            var source = BitmapSource.Create(1000, 500, 96, 96, PixelFormats.Bgra32, null,
                Enumerable.Repeat((byte)255, 1000 * 500 * 4).ToArray(), 1000 * 4);
            var target = Path.Combine(_tmp.Root, name);

            // Displayed at a fifth of its size: strokes must scale up to the full image.
            SignatureExporter.SaveImage(source, new Size(200, 100), DiagonalStroke(200, 100), Array.Empty<TextAnnotation>(), target);

            var saved = BitmapFrame.Create(new Uri(target), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Assert.Equal(1000, saved.PixelWidth);
            Assert.Equal(500, saved.PixelHeight);
            Assert.True(HasRedPixels(saved));
        });
    }

    private static bool HasRedPixels(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        for (var i = 0; i < pixels.Length; i += 4)
            if (pixels[i + 2] > 180 && pixels[i + 1] < 90 && pixels[i] < 90)
                return true;
        return false;
    }

    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
            throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
