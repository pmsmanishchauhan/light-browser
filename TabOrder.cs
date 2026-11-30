using System.Collections.ObjectModel;

namespace LightBrowser;

// Where tabs sit in the strip. Pinned tabs always come first; a tab opened from another tab (a link, a popup, "open in new
// tab") is placed right after it, behind the tabs already opened from that same tab, so several background tabs stay in the
// order they were opened. A tab opened from nowhere (Ctrl+T) goes to the end.
public static class TabOrder
{
    public static int PinnedCount(IEnumerable<BrowserTab> tabs) => tabs.Count(t => t.IsPinned);

    // The position for a tab about to be added to the list.
    public static int InsertIndex(IReadOnlyList<BrowserTab> tabs, BrowserTab? opener)
    {
        var pinned = PinnedCount(tabs);
        if (opener == null) return tabs.Count;
        var at = -1;
        for (var i = 0; i < tabs.Count; i++)
            if (tabs[i] == opener) { at = i; break; }
        if (at < 0) return tabs.Count;
        var index = at + 1;
        while (index < tabs.Count && tabs[index].OpenedBy == opener) index++;
        return Math.Max(index, pinned);
    }

    // The nearest position a tab may take: inside the pinned tabs for a pinned one, after them for the others.
    // "count" is the number of tabs in the list, the tab itself included.
    public static int Clamp(int wanted, bool pinned, int pinnedCount, int count)
    {
        if (count <= 0) return 0;
        var low = pinned ? 0 : Math.Min(pinnedCount, count - 1);
        var high = pinned ? Math.Max(pinnedCount - 1, 0) : count - 1;
        return Math.Clamp(wanted, low, Math.Max(low, high));
    }

    // Moves a tab to a position (kept within its own pinned or unpinned part). False when it did not move.
    public static bool Move(ObservableCollection<BrowserTab> tabs, BrowserTab tab, int wanted)
    {
        var from = tabs.IndexOf(tab);
        if (from < 0) return false;
        var to = Clamp(wanted, tab.IsPinned, PinnedCount(tabs), tabs.Count);
        if (to == from) return false;
        tabs.Move(from, to);
        return true;
    }

    // Pins a tab (to the end of the pinned ones) or unpins it (to the start of the others).
    public static void SetPinned(ObservableCollection<BrowserTab> tabs, BrowserTab tab, bool pinned)
    {
        if (tab.IsPinned == pinned || !tabs.Contains(tab)) return;
        tab.IsPinned = pinned;
        var others = tabs.Count(t => t != tab && t.IsPinned);
        Move(tabs, tab, others);
    }

    // The tabs "Close other tabs" closes: everything except the chosen tab and the pinned ones.
    public static List<BrowserTab> OthersToClose(IEnumerable<BrowserTab> tabs, BrowserTab keep) =>
        tabs.Where(t => t != keep && !t.IsPinned).ToList();

    // The tabs "Close tabs to the right" closes: those after the chosen tab, pinned ones excepted.
    public static List<BrowserTab> RightOfToClose(IReadOnlyList<BrowserTab> tabs, BrowserTab from)
    {
        var at = -1;
        for (var i = 0; i < tabs.Count; i++)
            if (tabs[i] == from) { at = i; break; }
        return at < 0 ? new() : tabs.Skip(at + 1).Where(t => !t.IsPinned).ToList();
    }
}
