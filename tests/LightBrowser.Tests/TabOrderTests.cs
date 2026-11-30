using System.Collections.ObjectModel;
using LightBrowser;
using Xunit;

namespace LightBrowser.Tests;

public class TabOrderTests
{
    static BrowserTab Tab(string title, bool pinned = false, BrowserTab? openedBy = null) =>
        new() { Title = title, IsPinned = pinned, OpenedBy = openedBy };

    static ObservableCollection<BrowserTab> List(params BrowserTab[] tabs) => new(tabs);

    static string Order(IEnumerable<BrowserTab> tabs) => string.Join(",", tabs.Select(t => t.Title));

    [Fact]
    public void A_tab_with_no_opener_goes_last()
    {
        var tabs = List(Tab("a"), Tab("b"), Tab("c"));
        Assert.Equal(3, TabOrder.InsertIndex(tabs, null));
    }

    [Fact]
    public void A_tab_opened_from_another_goes_right_after_it()
    {
        var a = Tab("a");
        var tabs = List(a, Tab("b"), Tab("c"));
        Assert.Equal(1, TabOrder.InsertIndex(tabs, a));
    }

    [Fact]
    public void Several_tabs_opened_from_the_same_tab_keep_the_order_they_were_opened_in()
    {
        var a = Tab("a");
        var tabs = List(a, Tab("b"));
        tabs.Insert(TabOrder.InsertIndex(tabs, a), Tab("x1", openedBy: a));
        tabs.Insert(TabOrder.InsertIndex(tabs, a), Tab("x2", openedBy: a));
        tabs.Insert(TabOrder.InsertIndex(tabs, a), Tab("x3", openedBy: a));
        Assert.Equal("a,x1,x2,x3,b", Order(tabs));
    }

    [Fact]
    public void An_opener_that_is_no_longer_there_means_the_end()
    {
        var gone = Tab("gone");
        var tabs = List(Tab("a"), Tab("b"));
        Assert.Equal(2, TabOrder.InsertIndex(tabs, gone));
    }

    [Fact]
    public void A_tab_opened_from_a_pinned_tab_goes_after_all_the_pinned_ones()
    {
        var p1 = Tab("p1", pinned: true);
        var tabs = List(p1, Tab("p2", pinned: true), Tab("p3", pinned: true), Tab("a"));
        Assert.Equal(3, TabOrder.InsertIndex(tabs, p1));
    }

    [Theory]
    [InlineData(0, false, 2, 5, 2)]     // an unpinned tab cannot go among the two pinned ones
    [InlineData(1, false, 2, 5, 2)]
    [InlineData(9, false, 2, 5, 4)]     // nor past the end
    [InlineData(3, false, 2, 5, 3)]
    [InlineData(4, true, 2, 5, 1)]      // a pinned tab stays among the pinned ones
    [InlineData(-1, true, 2, 5, 0)]
    [InlineData(0, false, 0, 3, 0)]
    [InlineData(0, false, 0, 0, 0)]
    public void A_tab_stays_in_its_own_part_of_the_strip(int wanted, bool pinned, int pinnedCount, int count, int expected) =>
        Assert.Equal(expected, TabOrder.Clamp(wanted, pinned, pinnedCount, count));

    [Fact]
    public void Moving_a_tab_puts_it_in_the_place_asked()
    {
        var a = Tab("a"); var b = Tab("b"); var c = Tab("c"); var d = Tab("d");
        var tabs = List(a, b, c, d);
        Assert.True(TabOrder.Move(tabs, a, 2));
        Assert.Equal("b,c,a,d", Order(tabs));
        Assert.True(TabOrder.Move(tabs, d, 0));
        Assert.Equal("d,b,c,a", Order(tabs));
    }

    [Fact]
    public void Moving_a_tab_to_where_it_is_does_nothing()
    {
        var a = Tab("a");
        var tabs = List(a, Tab("b"));
        Assert.False(TabOrder.Move(tabs, a, 0));
        Assert.Equal("a,b", Order(tabs));
    }

    [Fact]
    public void An_unpinned_tab_cannot_be_dragged_in_front_of_a_pinned_one()
    {
        var p = Tab("p", pinned: true); var a = Tab("a"); var b = Tab("b");
        var tabs = List(p, a, b);
        TabOrder.Move(tabs, b, 0);
        Assert.Equal("p,b,a", Order(tabs));
    }

    [Fact]
    public void Pinning_moves_the_tab_behind_the_other_pinned_tabs()
    {
        var p = Tab("p", pinned: true); var a = Tab("a"); var b = Tab("b"); var c = Tab("c");
        var tabs = List(p, a, b, c);
        TabOrder.SetPinned(tabs, c, true);
        Assert.Equal("p,c,a,b", Order(tabs));
        Assert.True(c.IsPinned);
        Assert.Equal(2, TabOrder.PinnedCount(tabs));
    }

    [Fact]
    public void Unpinning_moves_the_tab_in_front_of_the_unpinned_ones()
    {
        var p = Tab("p", pinned: true); var q = Tab("q", pinned: true); var a = Tab("a"); var b = Tab("b");
        var tabs = List(p, q, a, b);
        TabOrder.SetPinned(tabs, p, false);
        Assert.Equal("q,p,a,b", Order(tabs));
        Assert.False(p.IsPinned);
    }

    [Fact]
    public void Pinning_the_only_tab_leaves_it_where_it_is()
    {
        var a = Tab("a");
        var tabs = List(a);
        TabOrder.SetPinned(tabs, a, true);
        Assert.Equal("a", Order(tabs));
        Assert.True(a.IsPinned);
    }

    [Fact]
    public void Close_other_tabs_spares_the_chosen_tab_and_the_pinned_ones()
    {
        var p = Tab("p", pinned: true); var a = Tab("a"); var b = Tab("b"); var c = Tab("c");
        var closes = TabOrder.OthersToClose(List(p, a, b, c), b);
        Assert.Equal("a,c", Order(closes));
    }

    [Fact]
    public void Close_tabs_to_the_right_closes_only_those_after_the_chosen_tab()
    {
        var p = Tab("p", pinned: true); var a = Tab("a"); var b = Tab("b"); var c = Tab("c");
        Assert.Equal("c", Order(TabOrder.RightOfToClose(List(p, a, b, c), b)));
        Assert.Empty(TabOrder.RightOfToClose(List(p, a, b, c), c));
        Assert.Equal("a,b,c", Order(TabOrder.RightOfToClose(List(p, a, b, c), p)));
    }

    [Fact]
    public void A_tab_shows_its_speaker_while_it_plays_sound_or_is_muted()
    {
        var t = Tab("t");
        Assert.False(t.ShowAudio);
        t.IsPlayingAudio = true;
        Assert.True(t.ShowAudio);
        t.IsPlayingAudio = false;
        t.IsMuted = true;
        Assert.True(t.ShowAudio);
        t.IsMuted = false;
        Assert.False(t.ShowAudio);
    }

    [Fact]
    public void A_tab_without_a_page_is_sleeping()
    {
        var t = Tab("t");
        Assert.True(t.IsSleeping);
    }
}
