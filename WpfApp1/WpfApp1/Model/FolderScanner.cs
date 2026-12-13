using Core.Utils;
using System.IO;

namespace Core.Model
{
    public enum OpenTargetKind
    {
        ImageFolder,
        Pdf
    }

    /// <summary>Something to open: an image folder (optionally starting at a given file) or a PDF.</summary>
    public sealed record OpenTarget(OpenTargetKind Kind, string Path, string? StartFile = null);

    public sealed record ScanResult(IReadOnlyList<OpenTarget> Targets, int SkippedCount);

    /// <summary>
    /// Turns dropped/selected paths into things to open. Only the top level of a folder is read;
    /// subfolders are never scanned. Unsupported, missing or inaccessible items are skipped, never thrown.
    /// </summary>
    public static class FolderScanner
    {
        private static readonly EnumerationOptions TopLevelOnly = new()
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
            MatchCasing = MatchCasing.CaseInsensitive
        };

        /// <summary>Supported image files directly inside <paramref name="folder"/>, in natural order.</summary>
        public static IReadOnlyList<string> GetImageFiles(string folder) => GetFiles(folder, SupportedFormats.IsImage);

        /// <summary>PDF files directly inside <paramref name="folder"/>, in natural order.</summary>
        public static IReadOnlyList<string> GetPdfFiles(string folder) => GetFiles(folder, SupportedFormats.IsPdf);

        public static ScanResult Resolve(IEnumerable<string?>? paths)
        {
            var targets = new List<OpenTarget>();
            var seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenPdfs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var skipped = 0;

            foreach (var raw in paths ?? Enumerable.Empty<string?>())
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    skipped++;
                    continue;
                }

                string full;
                try
                {
                    full = PathHelper.Normalize(raw.Trim());
                }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
                {
                    skipped++;
                    continue;
                }

                if (Directory.Exists(full))
                {
                    var found = false;

                    if (GetImageFiles(full).Count > 0)
                    {
                        found = true;
                        if (seenFolders.Add(full))
                            targets.Add(new OpenTarget(OpenTargetKind.ImageFolder, full));
                    }

                    foreach (var pdf in GetPdfFiles(full))
                    {
                        found = true;
                        if (seenPdfs.Add(pdf))
                            targets.Add(new OpenTarget(OpenTargetKind.Pdf, pdf));
                    }

                    if (!found)
                        skipped++;
                }
                else if (File.Exists(full))
                {
                    if (SupportedFormats.IsPdf(full))
                    {
                        if (seenPdfs.Add(full))
                            targets.Add(new OpenTarget(OpenTargetKind.Pdf, full));
                    }
                    else if (SupportedFormats.IsImage(full) && Path.GetDirectoryName(full) is { } folder)
                    {
                        // Every dropped image gets its own entry (its folder, opened at that page), even when
                        // several come from the same folder, so far-apart pages can be compared with Up/Down.
                        // Only the exact same file listed twice in one drop is collapsed.
                        if (seenFiles.Add(full))
                            targets.Add(new OpenTarget(OpenTargetKind.ImageFolder, folder, full));
                    }
                    else
                    {
                        skipped++;
                    }
                }
                else
                {
                    skipped++;
                }
            }

            return new ScanResult(targets, skipped);
        }

        private static IReadOnlyList<string> GetFiles(string folder, Func<string, bool> filter)
        {
            try
            {
                return Directory.EnumerateFiles(folder, "*", TopLevelOnly)
                    .Where(filter)
                    .OrderBy(Path.GetFileName, NaturalFileNameComparer.Instance)
                    .ThenBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
            {
                return Array.Empty<string>();
            }
        }
    }
}
