
namespace Core.Interfaces
{
    public interface IViewer
    {
        /// <summary>Shows the file. Returns false if it could not be displayed (the viewer never throws).</summary>
        Task<bool> Display(string resource);

        void Off();
    }

    /// <summary>The WebView2-backed viewer (PDF, GIF, WebP, WebM).</summary>
    public interface IWebViewer : IViewer
    {
        /// <summary>Scrolls the current document to a fraction (0..1) of its height.</summary>
        Task ScrollToAsync(double fraction);
    }

    /// <summary>Result of showing a spread: whether each side could be displayed.</summary>
    public readonly record struct SpreadResult(bool LeftOk, bool RightOk);

    /// <summary>Shows two pages side by side.</summary>
    public interface IBookletViewer
    {
        Task<SpreadResult> Display(string leftPage, string rightPage);

        void Off();
    }
}
