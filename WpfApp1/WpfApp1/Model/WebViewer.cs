using Core.Interfaces;
using Core.Utils;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Globalization;
using System.Windows;

namespace Core.Model
{
    internal class WebViewer(WebView2 viewer) : IWebViewer
    {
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
            viewer.Visibility = Visibility.Collapsed;

            // Stop anything still playing (e.g. a WebM with sound) once it is hidden.
            if (_hasContent && viewer.CoreWebView2 is not null)
            {
                _hasContent = false;
                _expectedPath = null;
                viewer.CoreWebView2.Navigate("about:blank");
            }
        }

        public async Task ScrollToAsync(double fraction)
        {
            if (viewer.CoreWebView2 is null)
                return;

            // Invariant culture: in many locales 0.9 would otherwise be written "0,9" and break the script.
            var value = fraction.ToString(CultureInfo.InvariantCulture);
            await viewer.ExecuteScriptAsync($"window.scrollTo(0, document.body.scrollHeight * {value});");
        }

        private Task EnsureInitializedAsync() => _initialization ??= InitializeAsync();

        private async Task InitializeAsync()
        {
            await viewer.EnsureCoreWebView2Async();
            viewer.CoreWebView2.NavigationStarting += OnNavigationStarting;
        }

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
