using Core.Model;

namespace HRLiteViewer.Tests;

public class PageNavigatorTests
{
    [Fact]
    public void Single_view_moves_one_page_and_wraps()
    {
        var nav = new PageNavigator(3);

        nav.Next(); Assert.Equal(1, nav.Position);
        nav.Next(); Assert.Equal(2, nav.Position);
        nav.Next(); Assert.Equal(0, nav.Position);
        nav.Prev(); Assert.Equal(2, nav.Position);
    }

    [Fact]
    public void Single_view_shows_one_page()
    {
        var nav = new PageNavigator(5, start: 2);

        Assert.Equal(new[] { 2 }, nav.VisiblePages);
    }

    [Fact]
    public void Booklet_shows_two_pages_and_moves_two_at_a_time()
    {
        var nav = new PageNavigator(6) { IsBooklet = true };

        Assert.Equal(new[] { 0, 1 }, nav.VisiblePages);
        nav.Next();
        Assert.Equal(new[] { 2, 3 }, nav.VisiblePages);
        nav.Next();
        Assert.Equal(new[] { 4, 5 }, nav.VisiblePages);
        nav.Next();
        Assert.Equal(new[] { 0, 1 }, nav.VisiblePages);
    }

    [Fact]
    public void Booklet_shows_last_page_alone_in_odd_book()
    {
        var nav = new PageNavigator(5) { IsBooklet = true };

        nav.Next(); nav.Next();

        Assert.Equal(new[] { 4 }, nav.VisiblePages);
    }

    [Theory]
    [InlineData(5, 4)] // pages 0-1, 2-3, 4 -> wrap back lands on 4
    [InlineData(6, 4)] // pages 0-1, 2-3, 4-5
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    public void Booklet_prev_from_start_wraps_keeping_spread_alignment(int count, int expected)
    {
        var nav = new PageNavigator(count) { IsBooklet = true };

        nav.Prev();

        Assert.Equal(expected, nav.Position);
    }

    [Fact]
    public void Booklet_prev_from_odd_position_stops_at_first_page()
    {
        var nav = new PageNavigator(10, start: 1) { IsBooklet = true };

        nav.Prev();

        Assert.Equal(0, nav.Position);
    }

    [Fact]
    public void Step_moves_one_page_in_booklet_to_realign_spreads()
    {
        var nav = new PageNavigator(10) { IsBooklet = true };

        nav.Step(+1);

        Assert.Equal(new[] { 1, 2 }, nav.VisiblePages);
        nav.Next();
        Assert.Equal(new[] { 3, 4 }, nav.VisiblePages);
    }

    [Fact]
    public void Step_wraps_in_both_directions()
    {
        var nav = new PageNavigator(4);

        nav.Step(-1); Assert.Equal(3, nav.Position);
        nav.Step(+1); Assert.Equal(0, nav.Position);
        nav.Step(-9); Assert.Equal(3, nav.Position);
    }

    [Fact]
    public void Switching_view_mode_keeps_the_current_page()
    {
        var nav = new PageNavigator(10, start: 7);

        nav.IsBooklet = true;
        Assert.Equal(new[] { 7, 8 }, nav.VisiblePages);
        nav.IsBooklet = false;
        Assert.Equal(new[] { 7 }, nav.VisiblePages);
    }

    [Fact]
    public void Last_shows_the_final_spread()
    {
        var nav = new PageNavigator(7) { IsBooklet = true };

        nav.Last();
        Assert.Equal(new[] { 5, 6 }, nav.VisiblePages);

        nav.IsBooklet = false;
        nav.Last();
        Assert.Equal(6, nav.Position);

        nav.First();
        Assert.Equal(0, nav.Position);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(3, 3)]
    [InlineData(99, 4)]
    public void GoTo_and_start_are_clamped(int index, int expected)
    {
        var nav = new PageNavigator(5, start: index);
        Assert.Equal(expected, nav.Position);

        nav.GoTo(index);
        Assert.Equal(expected, nav.Position);
    }

    [Fact]
    public void Empty_navigator_never_throws()
    {
        var nav = new PageNavigator(0) { IsBooklet = true };

        nav.Next(); nav.Prev(); nav.Step(3); nav.Last(); nav.First(); nav.GoTo(10);

        Assert.Equal(0, nav.Position);
        Assert.Empty(nav.VisiblePages);
    }

    [Fact]
    public void Negative_count_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageNavigator(-1));
    }
}
