using Core.Interfaces;
using Core.Model;

namespace HRLiteViewer.Tests;

public class ImageResourceTests : IDisposable
{
    private readonly TempFolder _tmp = new();

    public void Dispose() => _tmp.Dispose();

    [Fact]
    public void Starts_at_the_requested_file()
    {
        _tmp.File(@"book\01.jpg");
        var second = _tmp.File(@"book\02.jpg");
        _tmp.File(@"book\03.jpg");

        var res = new ImageResource(Path.Combine(_tmp.Root, "book"), second);

        Assert.Equal(1, res.Navigator.Position);
        Assert.Equal(new[] { second }, res.VisiblePages);
        Assert.Equal(second, res.ThumbnailPath);
        Assert.Equal("book", res.DisplayName);
    }

    [Fact]
    public void Unknown_start_file_falls_back_to_first_page()
    {
        var first = _tmp.File(@"book\01.jpg");

        var res = new ImageResource(Path.Combine(_tmp.Root, "book"), Path.Combine(_tmp.Root, "elsewhere.jpg"));

        Assert.Equal(0, res.Navigator.Position);
        Assert.Equal(first, res.ThumbnailPath);
    }

    [Fact]
    public void Excludes_subfolder_images()
    {
        _tmp.File(@"book\01.jpg");
        _tmp.File(@"book\sub\02.jpg");

        var res = new ImageResource(Path.Combine(_tmp.Root, "book"));

        Assert.Single(res.Pages);
    }

    [Fact]
    public void Booklet_visible_pages_are_paths()
    {
        var a = _tmp.File(@"book\01.jpg");
        var b = _tmp.File(@"book\02.jpg");

        var res = new ImageResource(Path.Combine(_tmp.Root, "book"));
        res.Navigator.IsBooklet = true;

        Assert.Equal(new[] { a, b }, res.VisiblePages);
    }

    [Fact]
    public void TryGoTo_matches_case_insensitively()
    {
        _tmp.File(@"book\01.jpg");
        var b = _tmp.File(@"book\02.jpg");
        var res = new ImageResource(Path.Combine(_tmp.Root, "book"));

        Assert.True(res.TryGoTo(b.ToUpperInvariant()));
        Assert.Equal(1, res.Navigator.Position);
        Assert.False(res.TryGoTo(@"C:\not\here.jpg"));
        Assert.Equal(1, res.Navigator.Position);
    }

    [Fact]
    public void Empty_folder_produces_empty_resource_without_throwing()
    {
        var res = new ImageResource(_tmp.Folder("empty"));

        Assert.Empty(res.Pages);
        Assert.Empty(res.VisiblePages);
        Assert.Null(res.ThumbnailPath);
    }
}

public class PdfResourceTests
{
    [Fact]
    public void Each_page_is_a_page_ref_and_booklet_is_supported()
    {
        var res = new PdfResource(@"C:\docs\manual.pdf", pageCount: 3);

        Assert.Equal("manual.pdf", res.DisplayName);
        Assert.True(res.SupportsBooklet);
        Assert.Equal(new[] { @"C:\docs\manual.pdf#page=1", @"C:\docs\manual.pdf#page=2", @"C:\docs\manual.pdf#page=3" }, res.Pages);
        Assert.Equal(res.Pages[0], res.ThumbnailPath);

        res.Navigator.IsBooklet = true;
        Assert.Equal(res.Pages.Take(2), res.VisiblePages);
    }

    [Fact]
    public void Unreadable_pdf_keeps_one_page_so_the_failure_is_shown()
    {
        // The file does not exist, so the page count can't be read.
        var res = new PdfResource(@"C:\no\such\file.pdf");

        Assert.Single(res.Pages);
    }

    [Fact]
    public void TryGoTo_accepts_the_file_or_one_of_its_pages()
    {
        var res = new PdfResource(@"C:\docs\manual.pdf", pageCount: 5);

        Assert.True(res.TryGoTo(@"C:\docs\manual.pdf#page=4"));
        Assert.Equal(3, res.Navigator.Position);

        Assert.True(res.TryGoTo(@"C:\docs\manual.pdf"));
        Assert.Equal(0, res.Navigator.Position);

        Assert.False(res.TryGoTo(@"C:\docs\manual.pdf#page=9"));
        Assert.False(res.TryGoTo(@"C:\docs\other.pdf#page=1"));
    }
}

public class ResourcePoolTests : IDisposable
{
    private readonly TempFolder _tmp = new();

    public void Dispose() => _tmp.Dispose();

    [Fact]
    public void Open_adds_and_selects_the_first_opened_resource()
    {
        _tmp.File(@"a\01.jpg");
        _tmp.File(@"b\01.jpg");
        var pool = new ResourcePool();

        var result = pool.Open(new[] { Path.Combine(_tmp.Root, "a"), Path.Combine(_tmp.Root, "b") });

        Assert.Equal(2, result.OpenedCount);
        Assert.Equal(2, pool.Count);
        Assert.Same(pool.Items[0], pool.Current);
        Assert.Same(result.FirstOpened, pool.Current);
    }

    [Fact]
    public void Reopening_a_folder_adds_a_new_item_at_the_dropped_file()
    {
        _tmp.File(@"book\01.jpg");
        var third = _tmp.File(@"book\03.jpg");
        _tmp.File(@"book\02.jpg");
        _tmp.File(@"other\01.jpg");
        var pool = new ResourcePool();
        pool.Open(new[] { Path.Combine(_tmp.Root, "book") });
        pool.Open(new[] { Path.Combine(_tmp.Root, "other") });

        var result = pool.Open(new[] { third });

        // Added as the next navigation item, not merged into the existing "book" entry.
        Assert.Equal(3, pool.Count);
        Assert.Equal(2, pool.Index);
        Assert.Equal(new[] { third }, result.FirstOpened!.VisiblePages);
        Assert.Equal(0, pool.Items[0].Navigator.Position);
    }

    [Fact]
    public void Far_apart_pages_of_one_book_can_be_compared_independently()
    {
        var pages = Enumerable.Range(1, 60).Select(i => _tmp.File($@"book\{i:00}.jpg")).ToList();
        var pool = new ResourcePool();

        pool.Open(new[] { pages[4] });   // page 5
        pool.Open(new[] { pages[49] });  // page 50, dropped later

        Assert.Equal(2, pool.Count);
        Assert.Equal(new[] { pages[49] }, pool.Current!.VisiblePages);

        pool.Prev();
        Assert.Equal(new[] { pages[4] }, pool.Current!.VisiblePages);

        // Turning pages in one entry does not move the other.
        pool.Current.Navigator.Next();
        pool.Next();
        Assert.Equal(new[] { pages[49] }, pool.Current!.VisiblePages);
    }

    [Fact]
    public void Several_files_dropped_at_once_become_consecutive_items()
    {
        var a = _tmp.File(@"book\01.jpg");
        var b = _tmp.File(@"book\02.jpg");
        var c = _tmp.File(@"book\03.jpg");
        var pool = new ResourcePool();

        var result = pool.Open(new[] { c, a, b });

        Assert.Equal(3, result.OpenedCount);
        Assert.Equal(new[] { c, a, b }, pool.Items.Select(r => r.VisiblePages[0]));
        Assert.Same(pool.Items[0], pool.Current);
    }

    [Fact]
    public void Nothing_supported_leaves_pool_untouched()
    {
        var txt = _tmp.File("notes.txt");
        var pool = new ResourcePool();

        var result = pool.Open(new[] { txt, _tmp.Folder("empty") });

        Assert.Null(result.FirstOpened);
        Assert.Equal(2, result.SkippedCount);
        Assert.False(pool.HasResource);
        Assert.Null(pool.Current);
    }

    [Fact]
    public void A_failing_resource_is_counted_not_thrown()
    {
        _tmp.File(@"a\01.jpg");
        _tmp.File(@"b\01.jpg");
        var pool = new ResourcePool(t => t.Path.EndsWith("a")
            ? throw new IOException("disk gone")
            : new ImageResource(t.Path, t.StartFile));

        var result = pool.Open(new[] { Path.Combine(_tmp.Root, "a"), Path.Combine(_tmp.Root, "b") });

        Assert.Equal(1, result.FailedCount);
        Assert.Equal(1, result.OpenedCount);
        Assert.Equal("b", pool.Current!.DisplayName);
    }

    [Fact]
    public void Next_and_prev_wrap()
    {
        var pool = PoolOf("a", "b", "c");

        pool.Prev(); Assert.Equal(2, pool.Index);
        pool.Next(); Assert.Equal(0, pool.Index);
        pool.Next(); Assert.Equal(1, pool.Index);
    }

    [Fact]
    public void RemoveCurrent_selects_previous_and_handles_last_item()
    {
        var pool = PoolOf("a", "b", "c");
        pool.Next(); pool.Next(); // "c"

        Assert.Equal("c", pool.RemoveCurrent()!.DisplayName);
        Assert.Equal("b", pool.Current!.DisplayName);

        pool.Prev(); // "a" at index 0
        pool.RemoveCurrent();
        Assert.Equal("b", pool.Current!.DisplayName);

        pool.RemoveCurrent();
        Assert.False(pool.HasResource);
        Assert.Equal(-1, pool.Index);
        Assert.Null(pool.RemoveCurrent());
    }

    [Fact]
    public void Empty_pool_navigation_is_a_no_op()
    {
        var pool = new ResourcePool();

        pool.Next(); pool.Prev();

        Assert.Equal(-1, pool.Index);
        Assert.Null(pool.Current);
    }

    private ResourcePool PoolOf(params string[] folders)
    {
        foreach (var f in folders)
            _tmp.File(Path.Combine(f, "01.jpg"));

        var pool = new ResourcePool();
        pool.Open(folders.Select(f => Path.Combine(_tmp.Root, f)));
        return pool;
    }
}
