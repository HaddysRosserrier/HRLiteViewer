using Core.Model;

namespace HRLiteViewer.Tests;

public class PdfPageRefTests
{
    [Fact]
    public void Round_trips_a_page()
    {
        var page = PdfPageRef.Create(@"C:\docs\a.pdf", 2);

        Assert.Equal(@"C:\docs\a.pdf#page=3", page);
        Assert.True(PdfPageRef.TryParse(page, out var path, out var index));
        Assert.Equal(@"C:\docs\a.pdf", path);
        Assert.Equal(2, index);
    }

    [Fact]
    public void Handles_hash_signs_in_the_file_name()
    {
        Assert.True(PdfPageRef.TryParse(@"C:\#1 docs\issue#2.pdf#page=10", out var path, out var index));
        Assert.Equal(@"C:\#1 docs\issue#2.pdf", path);
        Assert.Equal(9, index);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"C:\a.jpg")]
    [InlineData(@"C:\a.pdf")]
    [InlineData(@"C:\a.jpg#page=1")]
    [InlineData(@"C:\a.pdf#page=0")]
    [InlineData(@"C:\a.pdf#page=-1")]
    [InlineData(@"C:\a.pdf#page=x")]
    public void Rejects_anything_that_is_not_a_pdf_page(string? page)
    {
        Assert.False(PdfPageRef.TryParse(page, out _, out _));
    }

    [Fact]
    public void Display_name_is_short()
    {
        Assert.Equal("a.pdf p.3", PdfPageRef.DisplayName(@"C:\docs\a.pdf#page=3"));
        Assert.Equal("01.jpg", PdfPageRef.DisplayName(@"C:\book\01.jpg"));
    }
}
