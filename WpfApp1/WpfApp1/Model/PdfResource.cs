using Core.Interfaces;
using Core.Utils;
using System.IO;

namespace Core.Model
{
    /// <summary>A single PDF file. It is one "page" to the app; scrolling happens inside the PDF viewer.</summary>
    public sealed class PdfResource : IDisplayResource
    {
        private const double ScrollStep = 0.9;

        public PdfResource(string file)
        {
            SourcePath = PathHelper.Normalize(file);
            DisplayName = Path.GetFileName(SourcePath);
            Pages = new[] { SourcePath };
            Navigator = new PageNavigator(1);
        }

        public string SourcePath { get; }
        public string DisplayName { get; }
        public string? ThumbnailPath => null;
        public bool SupportsBooklet => false;
        public IReadOnlyList<string> Pages { get; }
        public PageNavigator Navigator { get; }
        public IReadOnlyList<string> VisiblePages => Pages;

        /// <summary>Scroll position as a fraction of the document height, 0..1.</summary>
        public double ScrollPosition { get; private set; }

        public double Scroll(int direction)
        {
            ScrollPosition = Math.Clamp(ScrollPosition + Math.Sign(direction) * ScrollStep, 0.0, 1.0);
            return ScrollPosition;
        }

        public bool TryGoTo(string path) => PathHelper.PathsEqual(path, SourcePath);
    }
}
