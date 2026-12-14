using System.Globalization;

namespace Core.Model
{
    /// <summary>
    /// Identifies one page of a PDF as a page string, e.g. <c>C:\docs\a.pdf#page=3</c> (1-based in the text,
    /// 0-based in code), so PDF pages flow through the same page lists as image files.
    /// </summary>
    public static class PdfPageRef
    {
        private const string Marker = "#page=";

        public static string Create(string pdfPath, int index) =>
            pdfPath + Marker + (index + 1).ToString(CultureInfo.InvariantCulture);

        public static bool TryParse(string? page, out string pdfPath, out int index)
        {
            pdfPath = string.Empty;
            index = -1;
            if (string.IsNullOrEmpty(page))
                return false;

            // LastIndexOf: file names may themselves contain '#'.
            var at = page.LastIndexOf(Marker, StringComparison.Ordinal);
            if (at <= 0)
                return false;

            var path = page[..at];
            if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return false;

            if (!int.TryParse(page[(at + Marker.Length)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
                return false;

            pdfPath = path;
            index = number - 1;
            return true;
        }

        /// <summary>A short label for messages: "a.pdf p.3" for PDF pages, the file name otherwise.</summary>
        public static string DisplayName(string page) =>
            TryParse(page, out var path, out var index)
                ? $"{System.IO.Path.GetFileName(path)} p.{index + 1}"
                : System.IO.Path.GetFileName(page);
    }
}
