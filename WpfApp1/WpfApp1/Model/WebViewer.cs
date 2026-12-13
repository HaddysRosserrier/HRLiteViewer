using Core.Interfaces;
using Core.Utils;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Windows;

namespace Core.Model
{
    /// <summary>
    /// Shows GIF/WebP/WebM in WebView2. The control is created on first use, not at startup:
    /// most sessions never need it, and creating it costs noticeable start-up time.
    /// </summary>
    internal class WebViewer(Func<WebView2> createControl) : IWebViewer
    {
        private WebView2? _control;
        private WebView2 viewer => _control ??= createControl();

        private Task? _initialization;
        private string? _expectedPath;
        private bool _hasContent;

        /// <summary>
        /// Raised when a file or folder is dropped onto the WebView2 surface. WebView2 is a native window, so WPF
        /// drag-and-drop events never reach it; instead it tries to navigate to the dropped file, which we cancel
        /// and hand back to the app.
        /// </summary>
        public event Action<string>? ExternalFileDropped;

        public async Task<bool> Display(string path)
        {
            try
            {
                viewer.Visibility = Visibility.Visible;
                await EnsureInitializedAsync();

                _expectedPath = PathHelper.Normalize(path);
                _hasContent = true;
                viewer.Source = PathHelper.ToFileUri(path);
                return true;
            }
            catch (Exception)
            {
                // Typically: the WebView2 runtime is not installed.
                return false;
            }
        }

        public void Off()
        {
            if (_control is null)
                return; // never shown

            viewer.Visibility = Visibility.Collapsed;

            // Stop anything still playing (e.g. a WebM with sound) once it is hidden.
            if (_hasContent && viewer.CoreWebView2 is not null)
            {
                _hasContent = false;
                _expectedPath = null;
                viewer.CoreWebView2.Navigate("about:blank");
            }
        }

        private Task EnsureInitializedAsync() => _initialization ??= InitializeAsync();

        private async Task InitializeAsync()
        {
            await viewer.EnsureCoreWebView2Async();
            viewer.CoreWebView2.NavigationStarting += OnNavigationStarting;
            // Same zoom gestures as the image view: wheel zooms at the cursor, double-click zooms in/out, drag pans.
            await viewer.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(ZoomScript);
        }

        private const string ZoomScript = """
            (() => {
              if (location.protocol !== 'file:') return;
              const MAX = 10, STEP = 1.2, DOUBLE = 2.5;
              let el = null, s = 1, tx = 0, ty = 0, drag = null, moved = false;
              const apply = () => {
                el.style.transformOrigin = '0 0';
                el.style.transform = `translate(${tx}px, ${ty}px) scale(${s})`;
                el.style.cursor = s > 1 ? 'grab' : 'zoom-in';
              };
              const zoomAt = (x, y, ns) => {
                ns = Math.min(MAX, Math.max(1, ns));
                if (ns === 1) { s = 1; tx = 0; ty = 0; apply(); return; }
                const r = el.getBoundingClientRect();
                const lx = (x - r.left) / s, ly = (y - r.top) / s;
                const left0 = r.left - tx, top0 = r.top - ty;
                tx = x - left0 - lx * ns; ty = y - top0 - ly * ns; s = ns;
                apply();
              };
              const init = () => {
                el = document.querySelector('img, video');
                if (!el) return;
                if (el.tagName === 'VIDEO') {
                  // Play videos on a loop by default, like the GIFs in the image view.
                  el.loop = true;
                  el.autoplay = true;
                  el.play().catch(() => {});
                }
                document.body.style.overflow = 'hidden';
                el.style.transition = 'none';
                apply();
                addEventListener('wheel', e => {
                  e.preventDefault();
                  zoomAt(e.clientX, e.clientY, e.deltaY < 0 ? s * STEP : s / STEP);
                }, { passive: false });
                addEventListener('dblclick', e => {
                  e.preventDefault(); e.stopPropagation();
                  zoomAt(e.clientX, e.clientY, s > 1 ? 1 : DOUBLE);
                }, true);
                // Chromium's image viewer toggles its own zoom on click; that would fight ours.
                addEventListener('click', e => { if (e.target === el) { e.preventDefault(); e.stopPropagation(); } }, true);
                addEventListener('mousedown', e => {
                  if (s > 1 && e.button === 0) { drag = { x: e.clientX, y: e.clientY }; moved = false; e.preventDefault(); }
                }, true);
                addEventListener('mousemove', e => {
                  if (!drag) return;
                  tx += e.clientX - drag.x; ty += e.clientY - drag.y;
                  drag = { x: e.clientX, y: e.clientY }; moved = true; apply();
                });
                addEventListener('mouseup', () => { drag = null; });
              };
              if (document.readyState === 'loading') addEventListener('DOMContentLoaded', init); else init();
            })();
            """;

        private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || !uri.IsFile)
                return;

            if (PathHelper.PathsEqual(uri.LocalPath, _expectedPath))
                return;

            e.Cancel = true;
            ExternalFileDropped?.Invoke(uri.LocalPath);
        }
    }
}
