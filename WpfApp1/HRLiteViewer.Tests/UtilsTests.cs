using Core.Utils;

namespace HRLiteViewer.Tests;

public class NaturalFileNameComparerTests
{
    [Fact]
    public void Sorts_numbers_by_value_not_text()
    {
        var names = new[] { "page10.jpg", "page2.jpg", "page1.jpg", "page100.jpg", "page20.jpg" };

        var sorted = names.OrderBy(n => n, NaturalFileNameComparer.Instance).ToArray();

        Assert.Equal(new[] { "page1.jpg", "page2.jpg", "page10.jpg", "page20.jpg", "page100.jpg" }, sorted);
    }

    [Fact]
    public void Is_case_insensitive()
    {
        Assert.Equal(0, NaturalFileNameComparer.Instance.Compare("Cover.PNG", "cover.png"));
    }

    [Fact]
    public void Treats_leading_zeros_as_the_same_number()
    {
        Assert.True(NaturalFileNameComparer.Instance.Compare("001.jpg", "2.jpg") < 0);
        Assert.True(NaturalFileNameComparer.Instance.Compare("010.jpg", "9.jpg") > 0);
    }

    [Fact]
    public void Shorter_prefix_comes_first()
    {
        Assert.True(NaturalFileNameComparer.Instance.Compare("a", "ab") < 0);
    }

    [Fact]
    public void Handles_nulls()
    {
        Assert.True(NaturalFileNameComparer.Instance.Compare(null, "a") < 0);
        Assert.True(NaturalFileNameComparer.Instance.Compare("a", null) > 0);
        Assert.Equal(0, NaturalFileNameComparer.Instance.Compare(null, null));
    }

    [Fact]
    public void Handles_numbers_too_large_for_int()
    {
        Assert.True(NaturalFileNameComparer.Instance.Compare("12345678901234567890.jpg", "12345678901234567891.jpg") < 0);
    }
}

public class SupportedFormatsTests
{
    [Theory]
    [InlineData("a.jpg")]
    [InlineData("a.JPEG")]
    [InlineData("a.Png")]
    [InlineData("a.gif")]
    [InlineData("a.webp")]
    [InlineData("a.avif")]
    [InlineData("a.bmp")]
    [InlineData("a.tiff")]
    [InlineData(@"C:\dir with space\b.jfif")]
    public void Recognises_images(string path)
    {
        Assert.True(SupportedFormats.IsImage(path));
        Assert.True(SupportedFormats.IsSupported(path));
    }

    [Theory]
    [InlineData("a.txt")]
    [InlineData("a.zip")]
    [InlineData("a")]
    [InlineData("jpg")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("a.jpg.txt")]
    public void Rejects_unsupported(string? path)
    {
        Assert.False(SupportedFormats.IsSupported(path));
    }

    [Fact]
    public void Pdf_is_a_document_not_an_image()
    {
        Assert.True(SupportedFormats.IsPdf("x.PDF"));
        Assert.False(SupportedFormats.IsImage("x.pdf"));
    }

    [Theory]
    [InlineData("a.pdf", false)]
    [InlineData(@"C:\d\a.pdf#page=2", false)]
    [InlineData("a.gif", false)]
    [InlineData("a.webp", true)]
    [InlineData("a.webm", true)]
    [InlineData("a.jpg", false)]
    [InlineData("a.png", false)]
    public void Routes_only_animated_media_to_web_view(string path, bool expected)
    {
        Assert.Equal(expected, SupportedFormats.RequiresWebView(path));
    }

    [Fact]
    public void Dialog_filter_lists_every_supported_extension()
    {
        var filter = SupportedFormats.DialogFilter;

        foreach (var ext in SupportedFormats.ImageExtensions.Concat(SupportedFormats.DocumentExtensions))
            Assert.Contains("*" + ext, filter);
        Assert.Equal(4, filter.Split('|').Length); // two name|pattern pairs
    }
}

public class PathHelperTests
{
    [Theory]
    [InlineData(@"C:\comics\vol 1\page 01.jpg")]
    [InlineData(@"C:\comics\#1 issue\100%.png")]
    [InlineData(@"C:\comics\what?\a&b;c.gif")]
    [InlineData(@"C:\漫画\第1話\01.jpg")]
    public void File_uri_round_trips_special_characters(string path)
    {
        var uri = PathHelper.ToFileUri(path);

        Assert.True(uri.IsFile);
        Assert.Equal(string.Empty, uri.Fragment);
        Assert.Equal(path, uri.LocalPath);
    }

    [Fact]
    public void File_uri_supports_unc_paths()
    {
        var uri = PathHelper.ToFileUri(@"\\server\share\my #folder\a.jpg");

        Assert.True(uri.IsUnc);
        Assert.Equal(@"\\server\share\my #folder\a.jpg", uri.LocalPath);
    }

    [Fact]
    public void Paths_compare_ignoring_case_and_trailing_separator()
    {
        Assert.True(PathHelper.PathsEqual(@"C:\Comics\Vol1\", @"c:\comics\vol1"));
        Assert.True(PathHelper.PathsEqual(@"C:\Comics\.\Vol1", @"C:\Comics\Vol1"));
        Assert.False(PathHelper.PathsEqual(@"C:\Comics\Vol1", @"C:\Comics\Vol2"));
        Assert.False(PathHelper.PathsEqual(@"C:\a", null));
        Assert.True(PathHelper.PathsEqual(null, null));
    }

    [Fact]
    public void Normalize_keeps_drive_root_intact()
    {
        Assert.Equal(@"C:\", PathHelper.Normalize(@"C:\"));
    }
}
