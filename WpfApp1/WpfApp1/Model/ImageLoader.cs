using Core.Utils;
using System.IO;
using System.Windows.Media.Imaging;

namespace Core.Model
{
    /// <summary>Loads bitmaps defensively: never throws, never keeps the file locked.</summary>
    internal static class ImageLoader
    {
        public static BitmapSource? TryLoad(string path, int decodePixelWidth = 0)
        {
            return Load(path, decodePixelWidth, BitmapCreateOptions.None)
                // Some files carry broken colour profiles that make WIC throw; retry without the profile.
                ?? Load(path, decodePixelWidth, BitmapCreateOptions.IgnoreColorProfile);
        }

        /// <summary>A URI-backed bitmap, which AnimatedImage.Wpf needs to read every GIF frame.</summary>
        public static BitmapImage? TryLoadAnimated(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = PathHelper.ToFileUri(path);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static BitmapSource? Load(string path, int decodePixelWidth, BitmapCreateOptions options)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = options;
                if (decodePixelWidth > 0)
                    bmp.DecodePixelWidth = decodePixelWidth;
                bmp.StreamSource = stream;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
