using Core.Interfaces;
using System.Windows;
using System.Windows.Controls;

namespace Core.Model
{
    internal class ImageViewer(Image image, FrameworkElement host) : IViewer
    {
        public Task<bool> Display(string path)
        {
            host.Visibility = Visibility.Visible;

            // Assign even when null so a failed load never leaves the previous picture on screen.
            var bitmap = ImageLoader.TryLoad(path);
            image.Source = bitmap;
            return Task.FromResult(bitmap is not null);
        }

        public void Off()
        {
            host.Visibility = Visibility.Collapsed;
            image.Source = null;
        }
    }
}
