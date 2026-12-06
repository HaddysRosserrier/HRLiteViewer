using Core.Interfaces;
using Core.Utils;
using System.IO;

namespace Core.Model
{
    /// <summary>The supported images directly inside one folder (subfolders are not included).</summary>
    public sealed class ImageResource : IDisplayResource
    {
        private readonly List<string> _pages;

        public ImageResource(string folder, string? startFile = null)
            : this(folder, FolderScanner.GetImageFiles(folder), startFile)
        {
        }

        internal ImageResource(string folder, IReadOnlyList<string> pages, string? startFile)
        {
            SourcePath = PathHelper.Normalize(folder);
            _pages = pages.ToList();

            var name = Path.GetFileName(SourcePath);
            DisplayName = string.IsNullOrEmpty(name) ? SourcePath : name;

            var start = startFile is null ? -1 : IndexOf(startFile);
            Navigator = new PageNavigator(_pages.Count, Math.Max(0, start));
            ThumbnailPath = _pages.Count == 0 ? null : _pages[Navigator.Position];
        }

        public string SourcePath { get; }
        public string DisplayName { get; }
        public string? ThumbnailPath { get; }
        public bool SupportsBooklet => true;
        public IReadOnlyList<string> Pages => _pages;
        public PageNavigator Navigator { get; }

        public IReadOnlyList<string> VisiblePages => Navigator.VisiblePages.Select(i => _pages[i]).ToList();

        public bool TryGoTo(string path)
        {
            var index = IndexOf(path);
            if (index < 0)
                return false;

            Navigator.GoTo(index);
            return true;
        }

        private int IndexOf(string path) => _pages.FindIndex(p => PathHelper.PathsEqual(p, path));
    }
}
