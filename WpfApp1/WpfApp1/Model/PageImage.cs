using System.Windows.Media.Imaging;

namespace Core.Model
{
    /// <summary>Loads any displayable page (image file or PDF page) as a still bitmap. Never throws.</summary>
    internal static class PageImage
    {
        public static async Task<BitmapSource?> LoadAsync(string page)
        {
            if (PdfPageRef.TryParse(page, out var pdf, out var index))
                return await PdfRenderer.RenderAsync(pdf, index);

            return ImageLoader.TryLoad(page);
        }
    }
}
