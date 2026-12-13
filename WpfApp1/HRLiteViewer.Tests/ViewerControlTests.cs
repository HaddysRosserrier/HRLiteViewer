using Core.Enums;
using Core.Interfaces;
using Core.Model;

namespace HRLiteViewer.Tests;

public class ViewerControlTests
{
    private readonly FakeWebViewer _web = new();
    private readonly FakeViewer _image = new();
    private readonly FakeBookletViewer _booklet = new();
    private readonly ViewerControl _control;

    public ViewerControlTests()
    {
        _control = new ViewerControl(_web, _image, _booklet);
    }

    private static ImageResource Book(params string[] names) =>
        new(@"C:\book", names.Select(n => @"C:\book\" + n).ToList(), startFile: null);

    [Fact]
    public async Task Gifs_go_to_the_image_viewer_which_loops_them()
    {
        await _control.ShowAsync(Book("01.gif"));

        Assert.Equal(ViewEnum.Image, _control.Current);
        Assert.Equal(@"C:\book\01.gif", _image.Shown);
        Assert.True(_web.IsOff);
    }

    [Fact]
    public async Task Still_images_go_to_the_image_viewer()
    {
        var ok = await _control.ShowAsync(Book("01.jpg"));

        Assert.True(ok);
        Assert.Equal(ViewEnum.Image, _control.Current);
        Assert.Equal(@"C:\book\01.jpg", _image.Shown);
        Assert.True(_web.IsOff);
        Assert.True(_booklet.IsOff);
    }

    [Theory]
    [InlineData("01.webp")]
    [InlineData("01.webm")]
    public async Task Animated_formats_go_to_the_web_viewer_in_single_view(string name)
    {
        await _control.ShowAsync(Book(name));

        Assert.Equal(ViewEnum.PDF, _control.Current);
        Assert.Equal(@"C:\book\" + name, _web.Shown);
        Assert.True(_image.IsOff);
    }

    [Fact]
    public async Task Pdf_pages_go_to_the_image_viewer()
    {
        await _control.ShowAsync(new PdfResource(@"C:\docs\a.pdf", pageCount: 2));

        Assert.Equal(ViewEnum.Image, _control.Current);
        Assert.Equal(@"C:\docs\a.pdf#page=1", _image.Shown);
        Assert.True(_web.IsOff);
    }

    [Fact]
    public async Task Pdf_supports_booklet_spreads()
    {
        _control.IsBooklet = true;

        await _control.ShowAsync(new PdfResource(@"C:\docs\a.pdf", pageCount: 3));

        Assert.Equal(ViewEnum.Booklet, _control.Current);
        Assert.Equal((@"C:\docs\a.pdf#page=1", @"C:\docs\a.pdf#page=2"), _booklet.Shown);
    }

    [Fact]
    public async Task Booklet_shows_a_left_to_right_spread()
    {
        _control.IsBooklet = true;

        await _control.ShowAsync(Book("01.jpg", "02.jpg", "03.jpg"));

        Assert.Equal(ViewEnum.Booklet, _control.Current);
        Assert.Equal((@"C:\book\01.jpg", @"C:\book\02.jpg"), _booklet.Shown);
        Assert.True(_image.IsOff);
        Assert.True(_web.IsOff);
    }

    [Fact]
    public async Task Right_to_left_puts_the_first_page_on_the_right()
    {
        _control.IsBooklet = true;
        _control.IsRightToLeft = true;

        await _control.ShowAsync(Book("01.jpg", "02.jpg"));

        Assert.Equal((@"C:\book\02.jpg", @"C:\book\01.jpg"), _booklet.Shown);
    }

    [Fact]
    public async Task Booklet_next_turns_two_pages_and_shows_lone_last_page_singly()
    {
        _control.IsBooklet = true;
        var book = Book("01.jpg", "02.jpg", "03.jpg");
        await _control.ShowAsync(book);

        await _control.NextAsync(book);

        Assert.Equal(ViewEnum.Image, _control.Current);
        Assert.Equal(@"C:\book\03.jpg", _image.Shown);
    }

    [Fact]
    public async Task Turning_booklet_off_returns_to_single_page_at_same_position()
    {
        var book = Book("01.jpg", "02.jpg", "03.jpg", "04.jpg");
        _control.IsBooklet = true;
        await _control.ShowAsync(book);
        await _control.NextAsync(book);

        _control.IsBooklet = false;
        await _control.ShowAsync(book);

        Assert.Equal(ViewEnum.Image, _control.Current);
        Assert.Equal(@"C:\book\03.jpg", _image.Shown);
        Assert.True(_booklet.IsOff);
    }

    [Fact]
    public async Task Step_moves_one_page_in_booklet()
    {
        _control.IsBooklet = true;
        var book = Book("01.jpg", "02.jpg", "03.jpg", "04.jpg");

        await _control.StepAsync(book, +1);

        Assert.Equal((@"C:\book\02.jpg", @"C:\book\03.jpg"), _booklet.Shown);
    }

    [Fact]
    public async Task First_and_last_jump_to_the_ends()
    {
        var book = Book("01.jpg", "02.jpg", "03.jpg");

        await _control.LastAsync(book);
        Assert.Equal(@"C:\book\03.jpg", _image.Shown);

        await _control.FirstAsync(book);
        Assert.Equal(@"C:\book\01.jpg", _image.Shown);
    }

    [Fact]
    public async Task Pdf_navigation_changes_page()
    {
        var pdf = new PdfResource(@"C:\docs\a.pdf", pageCount: 3);
        await _control.ShowAsync(pdf);

        await _control.NextAsync(pdf);
        Assert.Equal(@"C:\docs\a.pdf#page=2", _image.Shown);

        await _control.LastAsync(pdf);
        Assert.Equal(@"C:\docs\a.pdf#page=3", _image.Shown);
    }

    [Fact]
    public async Task Failed_display_is_reported()
    {
        _image.Result = false;

        Assert.False(await _control.ShowAsync(Book("broken.jpg")));
        Assert.Equal(new[] { @"C:\book\broken.jpg" }, _control.FailedPages);
    }

    [Fact]
    public async Task Only_the_broken_side_of_a_spread_is_reported()
    {
        _control.IsBooklet = true;
        _control.IsRightToLeft = true;
        _booklet.Result = new SpreadResult(LeftOk: true, RightOk: false);

        // RTL: page 01 is on the right.
        Assert.False(await _control.ShowAsync(Book("01.jpg", "02.jpg")));
        Assert.Equal(new[] { @"C:\book\01.jpg" }, _control.FailedPages);

        _booklet.Result = new SpreadResult(true, true);
        Assert.True(await _control.ShowAsync(Book("01.jpg", "02.jpg")));
        Assert.Empty(_control.FailedPages);
    }

    [Fact]
    public async Task Nothing_to_show_turns_every_viewer_off()
    {
        await _control.ShowAsync(Book("01.jpg"));

        Assert.False(await _control.ShowAsync(null));
        Assert.False(await _control.ShowAsync(Book()));
        Assert.Equal(ViewEnum.None, _control.Current);
        Assert.True(_image.IsOff && _web.IsOff && _booklet.IsOff);
        Assert.False(await _control.NextAsync(null));
    }

    private class FakeViewer : IViewer
    {
        public string? Shown { get; private set; }
        public bool IsOff { get; private set; } = true;
        public bool Result { get; set; } = true;
        public int DisplayCount { get; private set; }

        public Task<bool> Display(string resource)
        {
            Shown = resource;
            IsOff = false;
            DisplayCount++;
            return Task.FromResult(Result);
        }

        public void Off() => IsOff = true;
    }

    private sealed class FakeWebViewer : FakeViewer, IWebViewer
    {
    }

    private sealed class FakeBookletViewer : IBookletViewer
    {
        public (string Left, string Right)? Shown { get; private set; }
        public bool IsOff { get; private set; } = true;
        public SpreadResult Result { get; set; } = new(true, true);

        public Task<SpreadResult> Display(string leftPage, string rightPage)
        {
            Shown = (leftPage, rightPage);
            IsOff = false;
            return Task.FromResult(Result);
        }

        public void Off() => IsOff = true;
    }
}
