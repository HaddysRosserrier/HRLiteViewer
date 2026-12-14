using System.IO;

namespace Core.Utils
{
    /// <summary>
    /// Single source of truth for which file types the viewer understands and how they are rendered.
    /// </summary>
    public static class SupportedFormats
    {
        /// <summary>Formats that are browsed as pages of an image folder.</summary>
        public static readonly IReadOnlySet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".tif", ".tiff", ".avif", ".webp", ".webm", ".gif"
        };

        /// <summary>Document formats that open as a resource of their own.</summary>
        public static readonly IReadOnlySet<string> DocumentExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf"
        };

        /// <summary>Formats shown in the WebView2 control in single-page view (animated WebP, video). GIFs animate in the WPF view.</summary>
        private static readonly HashSet<string> WebViewExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".webp", ".webm"
        };

        public static bool IsImage(string? path) => HasExtension(path, ImageExtensions);

        public static bool IsPdf(string? path) => HasExtension(path, DocumentExtensions);

        public static bool IsSupported(string? path) => IsImage(path) || IsPdf(path);

        public static bool RequiresWebView(string? path) => HasExtension(path, WebViewExtensions);

        public static bool IsGif(string? path) =>
            !string.IsNullOrEmpty(path) && string.Equals(Path.GetExtension(path), ".gif", StringComparison.OrdinalIgnoreCase);

        /// <summary>Filter string for open-file dialogs, e.g. "Images and PDFs|*.jpg;*.png;...|All files|*.*".</summary>
        public static string DialogFilter
        {
            get
            {
                var patterns = string.Join(";", ImageExtensions.Concat(DocumentExtensions).Select(e => "*" + e));
                return $"Images and PDFs|{patterns}|All files|*.*";
            }
        }

        private static bool HasExtension(string? path, IReadOnlySet<string> set)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            var ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && set.Contains(ext);
        }
    }
}
