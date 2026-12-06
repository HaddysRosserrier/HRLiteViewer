using System.IO;

namespace Core.Utils
{
    public static class PathHelper
    {
        /// <summary>
        /// Builds a file:// URI that survives characters which are legal in file names but special in
        /// URIs ('#', '%', '?', spaces, unicode). <c>new Uri(path)</c> can treat '#' as a fragment.
        /// </summary>
        public static Uri ToFileUri(string path)
        {
            var full = Path.GetFullPath(path);

            if (full.StartsWith(@"\\", StringComparison.Ordinal))
            {
                // UNC: \\server\share\dir\file -> file://server/share/dir/file
                var parts = full.TrimStart('\\').Split('\\');
                return new Uri("file://" + parts[0] + "/" + string.Join("/", parts.Skip(1).Select(Uri.EscapeDataString)));
            }

            var segments = full.Split('\\');
            // segments[0] is the drive, e.g. "C:"
            return new Uri("file:///" + segments[0] + "/" + string.Join("/", segments.Skip(1).Select(Uri.EscapeDataString)));
        }

        /// <summary>Normalises a path for comparison: full path, no trailing separator (except for roots).</summary>
        public static string Normalize(string path)
        {
            var full = Path.GetFullPath(path);
            var root = Path.GetPathRoot(full);
            if (!string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
                full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full;
        }

        public static bool PathsEqual(string? a, string? b)
        {
            if (a is null || b is null)
                return a is null && b is null;

            try
            {
                return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
