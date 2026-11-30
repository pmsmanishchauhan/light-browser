using System.Windows.Input;

namespace LightBrowser;

// Keyboard shortcuts, as in other browsers. FromKey turns a key press into a one-character action code that
// MainWindow.HandleShortcut runs; the page script (ShortcutScript) sends the same codes for keys pressed inside a page.
//
//   t new tab          w close tab          l address bar        k profile search      h history     b profile panel
//   n next tab         p previous tab       1-8 tab 1-8          9 last tab            z reopen closed tab
//   r reload           R reload, skipping the cache              < back               > forward
//   i developer tools  [ move tab left      ] move tab right     + zoom in   - zoom out   0 actual size
public static class TabShortcuts
{
    public static char? FromKey(Key key, ModifierKeys mods)
    {
        var ctrl = (mods & ModifierKeys.Control) != 0;
        var shift = (mods & ModifierKeys.Shift) != 0;
        var alt = (mods & ModifierKeys.Alt) != 0;

        if (ctrl && !alt)
        {
            if (shift)
                return key switch
                {
                    Key.Tab => 'p', Key.T => 'z', Key.R => 'R', Key.I => 'i', Key.J => 'i', Key.F5 => 'R',
                    Key.PageUp => '[', Key.PageDown => ']',
                    Key.OemPlus => '+',   // Ctrl++ is typed with Shift on most keyboards
                    _ => null,
                };
            return key switch
            {
                Key.T => 't', Key.W => 'w', Key.F4 => 'w', Key.L => 'l', Key.K => 'k', Key.H => 'h', Key.B => 'b', Key.R => 'r',
                Key.F5 => 'R',
                Key.Tab => 'n', Key.PageDown => 'n', Key.PageUp => 'p',
                Key.OemPlus or Key.Add => '+', Key.OemMinus or Key.Subtract => '-', Key.D0 or Key.NumPad0 => '0',
                >= Key.D1 and <= Key.D9 => (char)('1' + (key - Key.D1)),
                >= Key.NumPad1 and <= Key.NumPad9 => (char)('1' + (key - Key.NumPad1)),
                _ => null,
            };
        }
        if (!ctrl && !alt && shift && key == Key.F5) return 'R';
        if (!ctrl && !shift && alt)
            return key switch { Key.Left => '<', Key.Right => '>', Key.D => 'l', _ => null };
        if (mods == ModifierKeys.None)
            return key switch { Key.F5 => 'r', Key.F6 => 'l', Key.F12 => 'i', _ => null };
        return null;
    }

    // The zoom levels browsers step through (Ctrl+ and Ctrl-).
    static readonly double[] ZoomLevels = { 0.25, 0.33, 0.5, 0.67, 0.75, 0.8, 0.9, 1.0, 1.1, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0, 4.0, 5.0 };

    // The next level above or below the current zoom, staying at the ends of the range.
    public static double NextZoom(double current, bool zoomIn)
    {
        if (zoomIn)
        {
            foreach (var level in ZoomLevels) if (level > current + 0.001) return level;
            return ZoomLevels[^1];
        }
        for (var i = ZoomLevels.Length - 1; i >= 0; i--) if (ZoomLevels[i] < current - 0.001) return ZoomLevels[i];
        return ZoomLevels[0];
    }

    // Which tab a "go to tab" action selects, given how many tabs there are and which one is shown. Null when there is
    // no such tab. "n" and "p" wrap around. Positions are 0-based.
    public static int? TabFor(char action, int count, int current)
    {
        if (count <= 0) return null;
        switch (action)
        {
            case 'n': return (current + 1) % count;
            case 'p': return (current - 1 + count) % count;
            case '9': return count - 1;
            case >= '1' and <= '8':
                var index = action - '1';
                return index < count ? index : null;
            default: return null;
        }
    }
}
