using Core.Model;

namespace Core.Interfaces
{
    /// <summary>An opened item in the side panel: an image folder or a PDF document.</summary>
    public interface IDisplayResource
    {
        /// <summary>Folder path for image sets, file path for documents. Used to avoid opening the same thing twice.</summary>
        string SourcePath { get; }

        string DisplayName { get; }

        /// <summary>Image to use as the side-panel thumbnail, or null when there is none.</summary>
        string? ThumbnailPath { get; }

        /// <summary>Whether two-page spreads make sense for this resource.</summary>
        bool SupportsBooklet { get; }

        IReadOnlyList<string> Pages { get; }

        PageNavigator Navigator { get; }

        /// <summary>File paths currently on screen (one, or two in booklet view).</summary>
        IReadOnlyList<string> VisiblePages { get; }

        /// <summary>Jumps to the page with this path. Returns false if it is not part of the resource.</summary>
        bool TryGoTo(string path);
    }
}
