using AnimatedImage.Wpf;
using Core.Interfaces;
using Core.Utils;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Core.Model
{
    /// <summary>Two WPF images side by side, meeting at the spine like an open book.</summary>
    internal class BookletViewer(FrameworkElement host, Image leftImage, Image rightImage) : IBookletViewer
    {
        private int _request;

        public async Task<SpreadResult> Display(string leftPage, string rightPage)
        {
            host.Visibility = Visibility.Visible;
            var request = ++_request;

            var left = LoadAsync(leftPage);
            var right = LoadAsync(rightPage);
            var (leftSource, rightSource) = (await left, await right);
            if (request != _request)
                return new SpreadResult(true, true);

            return new SpreadResult(Apply(leftImage, leftSource), Apply(rightImage, rightSource));
        }

        public void Off()
        {
            _request++;
            host.Visibility = Visibility.Collapsed;
            Clear(leftImage);
            Clear(rightImage);
        }

        private static async Task<(BitmapImage? Animated, BitmapSource? Still)> LoadAsync(string path)
        {
            if (SupportedFormats.IsGif(path) && ImageLoader.TryLoadAnimated(path) is { } animated)
                return (animated, null);

            return (null, await PageImage.LoadAsync(path));
        }

        private static bool Apply(Image image, (BitmapImage? Animated, BitmapSource? Still) source)
        {
            Clear(image);

            if (source.Animated is not null)
            {
                try
                {
                    ImageBehavior.SetAnimatedSource(image, source.Animated);
                    return true;
                }
                catch (Exception)
                {
                    // Fall back to the first frame below.
                    Clear(image);
                    source = (null, source.Animated);
                }
            }

            image.Source = source.Still;
            return source.Still is not null;
        }

        private static void Clear(Image image)
        {
            ImageBehavior.SetAnimatedSource(image, null!);
            image.Source = null;
        }
    }
}
