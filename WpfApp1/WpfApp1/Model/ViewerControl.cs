using Core.Enums;
using Core.Interfaces;
using Core.Utils;

namespace Core.Model
{
    /// <summary>
    /// Decides which viewer shows the current page(s) and applies navigation.
    /// Contains no WPF types, so it is fully unit-testable with fake viewers.
    /// </summary>
    internal class ViewerControl(IWebViewer webViewer, IViewer imageViewer, IBookletViewer bookletViewer)
    {
        public ViewEnum Current { get; private set; } = ViewEnum.None;

        /// <summary>Show two pages at a time for resources that support it.</summary>
        public bool IsBooklet { get; set; }

        /// <summary>Manga-style reading: the first page of a spread goes on the right.</summary>
        public bool IsRightToLeft { get; set; }

        /// <summary>Pages that could not be displayed by the last show/navigation.</summary>
        public IReadOnlyList<string> FailedPages { get; private set; } = Array.Empty<string>();

        public async Task<bool> ShowAsync(IDisplayResource? resource)
        {
            FailedPages = Array.Empty<string>();

            if (resource is null || resource.Pages.Count == 0)
            {
                SwitchTo(ViewEnum.None);
                return false;
            }

            resource.Navigator.IsBooklet = IsBooklet && resource.SupportsBooklet;
            var pages = resource.VisiblePages;

            if (pages.Count >= 2)
            {
                var (left, right) = IsRightToLeft ? (pages[1], pages[0]) : (pages[0], pages[1]);
                SwitchTo(ViewEnum.Booklet);
                var spread = await bookletViewer.Display(left, right);
                FailedPages = new[] { (spread.LeftOk, left), (spread.RightOk, right) }
                    .Where(x => !x.Item1).Select(x => x.Item2).ToList();
                return FailedPages.Count == 0;
            }

            var page = pages[0];
            bool ok;
            if (SupportedFormats.RequiresWebView(page))
            {
                SwitchTo(ViewEnum.PDF);
                ok = await webViewer.Display(page);
            }
            else
            {
                SwitchTo(ViewEnum.Image);
                ok = await imageViewer.Display(page);
            }

            if (!ok)
                FailedPages = new[] { page };
            return ok;
        }

        public Task<bool> NextAsync(IDisplayResource? resource) => NavigateAsync(resource, n => n.Next(), +1);

        public Task<bool> PrevAsync(IDisplayResource? resource) => NavigateAsync(resource, n => n.Prev(), -1);

        /// <summary>Moves a single page even in booklet view, to fix spreads that are paired the wrong way.</summary>
        public Task<bool> StepAsync(IDisplayResource? resource, int delta) => NavigateAsync(resource, n => n.Step(delta), 0);

        public Task<bool> FirstAsync(IDisplayResource? resource) => NavigateAsync(resource, n => n.First(), 0);

        public Task<bool> LastAsync(IDisplayResource? resource) => NavigateAsync(resource, n => n.Last(), 0);

        private async Task<bool> NavigateAsync(IDisplayResource? resource, Action<PageNavigator> move, int pdfScrollDirection)
        {
            if (resource is null)
                return false;

            if (resource is PdfResource pdf)
            {
                // A PDF is a single "page"; arrow keys scroll inside it instead.
                if (pdfScrollDirection != 0 && Current == ViewEnum.PDF)
                    await webViewer.ScrollToAsync(pdf.Scroll(pdfScrollDirection));
                return true;
            }

            resource.Navigator.IsBooklet = IsBooklet && resource.SupportsBooklet;
            move(resource.Navigator);
            return await ShowAsync(resource);
        }

        private void SwitchTo(ViewEnum target)
        {
            if (target != ViewEnum.PDF) webViewer.Off();
            if (target != ViewEnum.Image) imageViewer.Off();
            if (target != ViewEnum.Booklet) bookletViewer.Off();
            Current = target;
        }
    }
}
