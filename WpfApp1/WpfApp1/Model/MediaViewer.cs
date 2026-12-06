using Core.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Core.Model
{
    internal class MediaViewer(MediaElement viewer) : IViewer
    {
        public Task<bool> Display(string path)
        {
            try
            { 
                viewer.Visibility = Visibility.Visible;
                viewer.Source = new Uri(path);
                viewer.MediaEnded += GifPlayer_MediaEnded;
                viewer.Play();
                return Task.FromResult(true);
            }
            catch (Exception)
            {
                return Task.FromResult(false);
            }
        }

        public void Off()
        {
            viewer.Visibility = Visibility.Collapsed;
            viewer.LoadedBehavior = MediaState.Manual;
            viewer.Stop();

            viewer.MediaEnded -= GifPlayer_MediaEnded;
        }

        private void GifPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            viewer.Position = TimeSpan.FromMilliseconds(1);
            viewer.Play();
        }

    }
}
