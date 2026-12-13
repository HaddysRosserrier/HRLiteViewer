using AnimatedImage.Wpf;
using Core.Interfaces;
using Core.Utils;
using System.Windows;
using System.Windows.Controls;

namespace Core.Model
{
    internal class ImageViewer(Image image, FrameworkElement host) : IViewer
    {
        // Rendering a PDF page is async; only the latest request may set the picture.
        private int _request;

        public async Task<bool> Display(string path)
        {
            host.Visibility = Visibility.Visible;
            var request = ++_request;
            Clear();

            // GIFs animate here (the Image repeats forever, whatever loop count the file has).
            if (SupportedFormats.IsGif(path) && ImageLoader.TryLoadAnimated(path) is { } animated)
            {
                try
                {
                    ImageBehavior.SetAnimatedSource(image, animated);
                    return true;
                }
                catch (Exception)
                {
                    Clear(); // fall back to the first frame below
                }
            }

            var bitmap = await PageImage.LoadAsync(path);
            if (request != _request)
                return true;

            // Assign even when null so a failed load never leaves the previous picture on screen.
            image.Source = bitmap;
            return bitmap is not null;
        }

        public void Off()
        {
            _request++;
            host.Visibility = Visibility.Collapsed;
            Clear();
        }

        private void Clear()
        {
            ImageBehavior.SetAnimatedSource(image, null!);
            image.Source = null;
        }
    }
}
