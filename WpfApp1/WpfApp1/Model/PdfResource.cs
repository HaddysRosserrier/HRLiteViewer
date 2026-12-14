using Core.Interfaces;
using Core.Utils;
using System.IO;

namespace Core.Model
{
    /// <summary>A PDF document. Each page is a <see cref="PdfPageRef"/> rendered like an image page.</summary>
    public sealed class PdfResource : IDisplayResource
    {
        private readonly List<string> _pages;

        public PdfResource(string file) : this(file, PdfRenderer.GetPageCount(file))
        {
        }

        internal PdfResource(string file, int pageCount)
        {
            SourcePath = PathHelper.Normalize(file);
            DisplayName = Path.GetFileName(SourcePath);

            // If the page count can't be read, keep one page so the viewer reports the failure instead of an empty item.
            var count = Math.Max(1, pageCount);
            _pages = Enumerable.Range(0, count).Select(i => PdfPageRef.Create(SourcePath, i)).ToList();
            Navigator = new PageNavigator(_pages.Count);
        }

        public string SourcePath { get; }
        public string DisplayName { get; }
        public string? ThumbnailPath => _pages[0];
        public bool SupportsBooklet => true;
        public IReadOnlyList<string> Pages => _pages;
        public PageNavigator Navigator { get; }
        public IReadOnlyList<string> VisiblePages => Navigator.VisiblePages.Select(i => _pages[i]).ToList();

        public bool TryGoTo(string path)
        {
            if (PathHelper.PathsEqual(path, SourcePath))
            {
                Navigator.GoTo(0);
                return true;
            }

            if (PdfPageRef.TryParse(path, out var pdf, out var index) && PathHelper.PathsEqual(pdf, SourcePath) && index < _pages.Count)
            {
                Navigator.GoTo(index);
                return true;
            }

            return false;
        }
    }
}
