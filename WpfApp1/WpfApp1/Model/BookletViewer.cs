using AnimatedImage.Wpf;
using Core.Interfaces;
using Core.Utils;
using System.Windows;
using System.Windows.Controls;

namespace Core.Model
{
    /// <summary>Two WPF images side by side, meeting at the spine like an open book.</summary>
    internal class BookletViewer(FrameworkElement host, Image leftImage, Image rightImage) : IBookletViewer
    {
        public Task<SpreadResult> Display(string leftPage, string rightPage)
        {
            host.Visibility = Visibility.Visible;
            var leftOk = Load(leftImage, leftPage);
            var rightOk = Load(rightImage, rightPage);
            return Task.FromResult(new SpreadResult(leftOk, rightOk));
        }

        public void Off()
        {
            host.Visibility = Visibility.Collapsed;
            Clear(leftImage);
            Clear(rightImage);
        }

        private static bool Load(Image image, string path)
        {
            Clear(image);

            if (SupportedFormats.IsGif(path) && ImageLoader.TryLoadAnimated(path) is { } animated)
            {
                try
                {
                    ImageBehavior.SetAnimatedSource(image, animated);
                    return true;
                }
                catch (Exception)
                {
                    // Fall back to the first frame below.
                    Clear(image);
                }
            }

            var bitmap = ImageLoader.TryLoad(path);
            image.Source = bitmap;
            return bitmap is not null;
        }

        private static void Clear(Image image)
        {
            ImageBehavior.SetAnimatedSource(image, null!);
            image.Source = null;
        }
    }
}
