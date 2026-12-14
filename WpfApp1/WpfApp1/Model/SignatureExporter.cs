using System.IO;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;

namespace Core.Model
{
    /// <summary>A text box placed in edit mode. Position is the top-left of the first line, in page display units.</summary>
    public sealed record TextAnnotation(string Text, Point Origin, double FontSize, Color Color, string FontFamily = "Segoe UI");

    /// <summary>
    /// Writes a page plus pen strokes to a new file. Strokes are in the page's display coordinates
    /// (<paramref name="displaySize"/> wide/high), i.e. the coordinate space of the ink canvas over the page.
    /// </summary>
    internal static class SignatureExporter
    {
        static SignatureExporter()
        {
            // PDFsharp's core build has no font access by default; let it use the fonts installed on this PC.
            PdfSharp.Fonts.GlobalFontSettings.FontResolver ??= new InstalledFontResolver();
        }

        /// <summary>Flattens the strokes onto the image at its full pixel resolution.</summary>
        public static void SaveImage(BitmapSource source, Size displaySize, StrokeCollection strokes, IReadOnlyList<TextAnnotation> texts, string target)
        {
            var width = source.PixelWidth;
            var height = source.PixelHeight;
            var encoder = CreateEncoder(target);
            var opaque = encoder is JpegBitmapEncoder or BmpBitmapEncoder;

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bounds = new Rect(0, 0, width, height);
                if (opaque)
                    dc.DrawRectangle(Brushes.White, null, bounds); // JPEG/BMP have no alpha
                dc.DrawImage(source, bounds);
                dc.PushTransform(new ScaleTransform(width / displaySize.Width, height / displaySize.Height));
                strokes.Draw(dc);
                foreach (var text in texts)
                {
                    var formatted = new FormattedText(text.Text, System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight, new Typeface(text.FontFamily), text.FontSize,
                        new SolidColorBrush(text.Color), 1.0);
                    dc.DrawText(formatted, text.Origin);
                }
                dc.Pop();
            }

            var output = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            output.Render(visual);

            encoder.Frames.Add(BitmapFrame.Create(output));
            WriteAtomically(target, stream => encoder.Save(stream));
        }

        /// <summary>
        /// Copies the PDF and draws the strokes as vector lines onto one page, keeping the original
        /// content (text stays selectable). Throws if the PDF cannot be opened for editing.
        /// </summary>
        public static void SavePdf(string sourcePdf, int pageIndex, Size displaySize, StrokeCollection strokes, IReadOnlyList<TextAnnotation> texts, string target)
        {
            // Read into memory so saving over the source file works.
            using var input = new MemoryStream(File.ReadAllBytes(sourcePdf));
            using var document = PdfReader.Open(input, PdfDocumentOpenMode.Modify);
            var page = document.Pages[pageIndex];

            using (var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append))
            {
                var pageWidth = gfx.PageSize.Width;
                var pageHeight = gfx.PageSize.Height;
                var rotation = ((page.Rotate % 360) + 360) % 360;
                // Uniform scale from display units to points (holds for every rotation).
                var widthScale = Math.Sqrt(pageWidth * pageHeight / (displaySize.Width * displaySize.Height));

                XPoint ToPage(StylusPoint p)
                {
                    var (u, v) = ToUnrotated(p.X / displaySize.Width, p.Y / displaySize.Height, rotation);
                    return new XPoint(u * pageWidth, v * pageHeight);
                }

                foreach (var stroke in strokes)
                {
                    var a = stroke.DrawingAttributes;
                    var color = XColor.FromArgb(a.Color.A, a.Color.R, a.Color.G, a.Color.B);
                    var pen = new XPen(color, a.Width * widthScale)
                    {
                        LineCap = XLineCap.Round,
                        LineJoin = XLineJoin.Round
                    };

                    var points = (a.FitToCurve ? stroke.GetBezierStylusPoints() : stroke.StylusPoints)
                        .Select(ToPage)
                        .ToArray();

                    if (points.Length == 1)
                    {
                        var r = pen.Width / 2;
                        gfx.DrawEllipse(new XSolidBrush(color), points[0].X - r, points[0].Y - r, r * 2, r * 2);
                    }
                    else if (points.Length > 1)
                    {
                        gfx.DrawLines(pen, points);
                    }
                }

                foreach (var text in texts)
                {
                    var font = new XFont(text.FontFamily, text.FontSize * widthScale);
                    var brush = new XSolidBrush(XColor.FromArgb(text.Color.A, text.Color.R, text.Color.G, text.Color.B));
                    var origin = ToPage(new StylusPoint(text.Origin.X, text.Origin.Y));
                    var lineHeight = font.GetHeight();

                    // Real (selectable) text. On a rotated page, turn it back so it reads upright on screen.
                    var state = gfx.Save();
                    if (rotation != 0)
                        gfx.RotateAtTransform(-rotation, origin);
                    var lines = text.Text.Replace("\r\n", "\n").Split('\n');
                    for (var i = 0; i < lines.Length; i++)
                        gfx.DrawString(lines[i], font, brush, new XPoint(origin.X, origin.Y + i * lineHeight), XStringFormats.TopLeft);
                    gfx.Restore(state);
                }
            }

            WriteAtomically(target, stream => document.Save(stream));
            PdfRenderer.Forget(target);
        }

        /// <summary>
        /// Maps a point on the page as displayed (0..1, after the page's /Rotate is applied by the renderer)
        /// to the drawing space PDFsharp gives us, which ignores /Rotate. Rotation is clockwise.
        /// </summary>
        internal static (double U, double V) ToUnrotated(double x, double y, int rotation) => rotation switch
        {
            90 => (y, 1 - x),
            180 => (1 - x, 1 - y),
            270 => (1 - y, x),
            _ => (x, y)
        };

        private static BitmapEncoder CreateEncoder(string path) =>
            Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" or ".jfif" => new JpegBitmapEncoder { QualityLevel = 95 },
                ".bmp" => new BmpBitmapEncoder(),
                ".tif" or ".tiff" => new TiffBitmapEncoder(),
                _ => new PngBitmapEncoder()
            };

        /// <summary>Writes to a temp file first so a failed save never leaves a half-written target.</summary>
        private static void WriteAtomically(string target, Action<Stream> write)
        {
            var temp = target + ".tmp-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                    write(stream);
                File.Move(temp, target, overwrite: true);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
