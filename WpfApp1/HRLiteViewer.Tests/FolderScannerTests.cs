using Core.Model;

namespace HRLiteViewer.Tests;

public class FolderScannerTests : IDisposable
{
    private readonly TempFolder _tmp = new();

    public void Dispose() => _tmp.Dispose();

    [Fact]
    public void Reads_only_the_top_level_of_a_folder()
    {
        var a = _tmp.File(@"book\01.jpg");
        var b = _tmp.File(@"book\02.png");
        _tmp.File(@"book\extras\03.jpg");
        _tmp.File(@"book\extras\deeper\04.jpg");

        var files = FolderScanner.GetImageFiles(Path.Combine(_tmp.Root, "book"));

        Assert.Equal(new[] { a, b }, files);
    }

    [Fact]
    public void Ignores_unsupported_and_hidden_files()
    {
        var page = _tmp.File(@"book\01.jpg");
        _tmp.File(@"book\notes.txt");
        _tmp.File(@"book\Thumbs.db");
        _tmp.File(@"book\archive.zip");
        _tmp.File(@"book\noextension");
        var hidden = _tmp.File(@"book\00.jpg");
        File.SetAttributes(hidden, FileAttributes.Hidden);

        var files = FolderScanner.GetImageFiles(Path.Combine(_tmp.Root, "book"));

        Assert.Equal(new[] { page }, files);
    }

    [Fact]
    public void Sorts_pages_naturally()
    {
        _tmp.File(@"book\page10.jpg");
        _tmp.File(@"book\page2.jpg");
        _tmp.File(@"book\Page1.jpg");

        var names = FolderScanner.GetImageFiles(Path.Combine(_tmp.Root, "book")).Select(Path.GetFileName);

        Assert.Equal(new[] { "Page1.jpg", "page2.jpg", "page10.jpg" }, names);
    }

    [Fact]
    public void Missing_folder_returns_empty_instead_of_throwing()
    {
        Assert.Empty(FolderScanner.GetImageFiles(Path.Combine(_tmp.Root, "nope")));
    }

    [Fact]
    public void Dropping_a_folder_opens_that_folder_not_its_parent()
    {
        _tmp.File(@"parent\p.jpg");
        _tmp.File(@"parent\book\01.jpg");
        var book = Path.Combine(_tmp.Root, "parent", "book");

        var result = FolderScanner.Resolve(new[] { book });

        var target = Assert.Single(result.Targets);
        Assert.Equal(OpenTargetKind.ImageFolder, target.Kind);
        Assert.Equal(book, target.Path);
        Assert.Null(target.StartFile);
    }

    [Fact]
    public void Dropping_a_file_opens_its_folder_at_that_file()
    {
        _tmp.File(@"book\01.jpg");
        var second = _tmp.File(@"book\02.jpg");

        var result = FolderScanner.Resolve(new[] { second });

        var target = Assert.Single(result.Targets);
        Assert.Equal(Path.Combine(_tmp.Root, "book"), target.Path);
        Assert.Equal(second, target.StartFile);
    }

    [Fact]
    public void Each_file_from_one_folder_gets_its_own_target_in_drop_order()
    {
        var a = _tmp.File(@"book\05.jpg");
        var b = _tmp.File(@"book\01.jpg");
        var c = _tmp.File(@"book\03.jpg");
        var book = Path.Combine(_tmp.Root, "book");

        var result = FolderScanner.Resolve(new[] { a, b, c });

        Assert.Equal(new[] { a, b, c }, result.Targets.Select(t => t.StartFile));
        Assert.All(result.Targets, t => Assert.Equal(book, t.Path));
        Assert.Equal(0, result.SkippedCount);
    }

    [Fact]
    public void Same_file_twice_in_one_drop_is_collapsed()
    {
        var page = _tmp.File(@"book\01.jpg");

        var result = FolderScanner.Resolve(new[] { page, page.ToUpperInvariant() });

        Assert.Single(result.Targets);
    }

    [Fact]
    public void Folder_and_file_inside_it_are_separate_targets()
    {
        var page = _tmp.File(@"book\01.jpg");
        var book = Path.Combine(_tmp.Root, "book");

        var result = FolderScanner.Resolve(new[] { book, page, book + @"\" });

        // The folder listed twice (with/without trailing slash) is one target; the file is another.
        Assert.Equal(new[] { null, page }, result.Targets.Select(t => t.StartFile));
    }

    [Fact]
    public void Pdfs_open_individually_and_from_folders()
    {
        var single = _tmp.File(@"single.pdf");
        _tmp.File(@"docs\a.pdf");
        _tmp.File(@"docs\b.PDF");
        _tmp.File(@"docs\sub\c.pdf");

        var result = FolderScanner.Resolve(new[] { single, Path.Combine(_tmp.Root, "docs") });

        Assert.All(result.Targets, t => Assert.Equal(OpenTargetKind.Pdf, t.Kind));
        Assert.Equal(new[] { "single.pdf", "a.pdf", "b.PDF" }, result.Targets.Select(t => Path.GetFileName(t.Path)));
    }

    [Fact]
    public void Folder_with_images_and_pdfs_opens_both()
    {
        _tmp.File(@"mixed\01.jpg");
        _tmp.File(@"mixed\guide.pdf");

        var result = FolderScanner.Resolve(new[] { Path.Combine(_tmp.Root, "mixed") });

        Assert.Equal(new[] { OpenTargetKind.ImageFolder, OpenTargetKind.Pdf }, result.Targets.Select(t => t.Kind));
    }

    [Fact]
    public void Bad_input_is_skipped_and_counted()
    {
        var good = _tmp.File(@"book\01.jpg");
        var text = _tmp.File(@"readme.txt");
        var emptyFolder = _tmp.Folder("empty");
        var onlySubfolders = _tmp.Folder("nested");
        _tmp.File(@"nested\inner\01.jpg");

        var result = FolderScanner.Resolve(new[]
        {
            good, text, emptyFolder, onlySubfolders,
            Path.Combine(_tmp.Root, "missing.jpg"), "", "   ", null, "C:\\bad|path<>.jpg"
        });

        Assert.Single(result.Targets);
        Assert.Equal(8, result.SkippedCount);
    }

    [Fact]
    public void Null_input_returns_empty_result()
    {
        var result = FolderScanner.Resolve(null);

        Assert.Empty(result.Targets);
        Assert.Equal(0, result.SkippedCount);
    }
}
