using System.IO;
using System.Windows;
using System.Windows.Media;
using PdfSharp.Fonts;

namespace Core.Model
{
    /// <summary>
    /// Lets PDFsharp use any font installed on this PC (it ships without font access). WPF finds the
    /// font file for a family/style; PDFsharp gets its bytes and embeds the glyphs it uses.
    /// </summary>
    internal sealed class InstalledFontResolver : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
        {
            var key = $"{familyName}|{bold}|{italic}";
            return FindFile(familyName, bold, italic) is null
                ? FindFile("Arial", bold, italic) is null ? null : new FontResolverInfo($"Arial|{bold}|{italic}")
                : new FontResolverInfo(key);
        }

        public byte[]? GetFont(string faceName)
        {
            var parts = faceName.Split('|');
            var file = FindFile(parts[0], bool.Parse(parts[1]), bool.Parse(parts[2]));
            return file is null ? null : File.ReadAllBytes(file);
        }

        private static string? FindFile(string family, bool bold, bool italic)
        {
            var typeface = new Typeface(new FontFamily(family),
                italic ? FontStyles.Italic : FontStyles.Normal,
                bold ? FontWeights.Bold : FontWeights.Normal,
                FontStretches.Normal);

            // WPF falls back to another family silently; only accept the one asked for.
            if (!typeface.TryGetGlyphTypeface(out var glyphs) ||
                !glyphs.FamilyNames.Values.Any(n => string.Equals(n, family, StringComparison.OrdinalIgnoreCase)))
                return null;

            return glyphs.FontUri is { IsFile: true } uri ? uri.LocalPath : null;
        }
    }
}
