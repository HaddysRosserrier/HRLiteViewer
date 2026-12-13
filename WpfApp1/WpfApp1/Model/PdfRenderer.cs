using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;
using WinPdf = Windows.Data.Pdf;

namespace Core.Model
{
    /// <summary>
    /// Renders PDF pages to WPF bitmaps with the PDF engine built into Windows.
    /// Documents are loaded from memory, so the file is never locked (it can be overwritten by "Save as").
    /// Never throws.
    /// </summary>
    internal static class PdfRenderer
    {
        /// <summary>Render at this multiple of the page's 96-DPI size so zoomed-in text stays sharp.</summary>
        private const double RenderScale = 2.0;
        private const int MaxCachedDocuments = 4;

        private static readonly LinkedList<(string Path, WinPdf.PdfDocument Doc)> Cache = new();

        /// <summary>Number of pages, or 0 if the file cannot be read as a PDF.</summary>
        public static int GetPageCount(string path)
        {
            try
            {
                // Called synchronously from the UI thread: run the load on the thread pool, or its continuations
                // would wait for the (blocked) UI thread and deadlock.
                return (int)Task.Run(() => LoadAsync(path)).GetAwaiter().GetResult().PageCount;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static async Task<BitmapSource?> RenderAsync(string path, int index, double scale = RenderScale)
        {
            try
            {
                var doc = await LoadAsync(path);
                if (index < 0 || index >= doc.PageCount)
                    return null;

                using var page = doc.GetPage((uint)index);
                var options = new WinPdf.PdfPageRenderOptions
                {
                    DestinationWidth = (uint)Math.Max(1, Math.Round(page.Size.Width * scale)),
                    DestinationHeight = (uint)Math.Max(1, Math.Round(page.Size.Height * scale)),
                    BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255)
                };

                using var output = new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(output, options);

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = output.AsStream();
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Drops a cached document, e.g. after it was overwritten.</summary>
        public static void Forget(string path)
        {
            lock (Cache)
            for (var node = Cache.First; node is not null; node = node.Next)
            {
                if (Utils.PathHelper.PathsEqual(node.Value.Path, path))
                {
                    Cache.Remove(node);
                    return;
                }
            }
        }

        private static async Task<WinPdf.PdfDocument> LoadAsync(string path)
        {
            lock (Cache)
            {
                for (var node = Cache.First; node is not null; node = node.Next)
                {
                    if (Utils.PathHelper.PathsEqual(node.Value.Path, path))
                    {
                        Cache.Remove(node);
                        Cache.AddFirst(node);
                        return node.Value.Doc;
                    }
                }
            }

            var bytes = await File.ReadAllBytesAsync(path).ConfigureAwait(false);
            var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer()).AsTask().ConfigureAwait(false);
            stream.Seek(0);
            var doc = await WinPdf.PdfDocument.LoadFromStreamAsync(stream).AsTask().ConfigureAwait(false);

            lock (Cache)
            {
                Cache.AddFirst((path, doc));
                while (Cache.Count > MaxCachedDocuments)
                    Cache.RemoveLast();
            }
            return doc;
        }
    }
}
