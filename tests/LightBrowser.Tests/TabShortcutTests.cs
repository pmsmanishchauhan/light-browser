using System.Windows.Input;
using LightBrowser;
using Xunit;

namespace LightBrowser.Tests;

public class TabShortcutTests
{
    const ModifierKeys Ctrl = ModifierKeys.Control, Shift = ModifierKeys.Shift, Alt = ModifierKeys.Alt;

    [Theory]
    [InlineData(Key.T, Ctrl, 't')]
    [InlineData(Key.W, Ctrl, 'w')]
    [InlineData(Key.F4, Ctrl, 'w')]
    [InlineData(Key.L, Ctrl, 'l')]
    [InlineData(Key.K, Ctrl, 'k')]
    [InlineData(Key.H, Ctrl, 'h')]
    [InlineData(Key.B, Ctrl, 'b')]
    [InlineData(Key.R, Ctrl, 'r')]
    [InlineData(Key.R, Ctrl | Shift, 'R')]          // reload without the cache
    [InlineData(Key.F5, Ctrl, 'R')]
    [InlineData(Key.F5, Shift, 'R')]
    [InlineData(Key.I, Ctrl | Shift, 'i')]          // developer tools
    [InlineData(Key.J, Ctrl | Shift, 'i')]
    [InlineData(Key.F12, ModifierKeys.None, 'i')]
    [InlineData(Key.PageUp, Ctrl | Shift, '[')]     // move the tab
    [InlineData(Key.PageDown, Ctrl | Shift, ']')]
    [InlineData(Key.OemPlus, Ctrl, '+')]            // zoom
    [InlineData(Key.OemPlus, Ctrl | Shift, '+')]
    [InlineData(Key.Add, Ctrl, '+')]
    [InlineData(Key.OemMinus, Ctrl, '-')]
    [InlineData(Key.Subtract, Ctrl, '-')]
    [InlineData(Key.D0, Ctrl, '0')]
    [InlineData(Key.NumPad0, Ctrl, '0')]
    [InlineData(Key.Tab, Ctrl, 'n')]
    [InlineData(Key.PageDown, Ctrl, 'n')]
    [InlineData(Key.Tab, Ctrl | Shift, 'p')]
    [InlineData(Key.PageUp, Ctrl, 'p')]
    [InlineData(Key.T, Ctrl | Shift, 'z')]
    [InlineData(Key.D1, Ctrl, '1')]
    [InlineData(Key.D8, Ctrl, '8')]
    [InlineData(Key.D9, Ctrl, '9')]
    [InlineData(Key.NumPad2, Ctrl, '2')]
    [InlineData(Key.F5, ModifierKeys.None, 'r')]
    [InlineData(Key.F6, ModifierKeys.None, 'l')]
    [InlineData(Key.Left, Alt, '<')]
    [InlineData(Key.Right, Alt, '>')]
    [InlineData(Key.D, Alt, 'l')]
    public void A_shortcut_key_means_the_expected_action(Key key, ModifierKeys mods, char action) =>
        Assert.Equal(action, TabShortcuts.FromKey(key, mods));

    [Theory]
    [InlineData(Key.T, ModifierKeys.None)]          // plain typing is never a shortcut
    [InlineData(Key.Tab, ModifierKeys.None)]
    [InlineData(Key.D1, ModifierKeys.None)]
    [InlineData(Key.T, Ctrl | Alt)]                 // Ctrl+Alt is AltGr on many keyboards: leave it to typing
    [InlineData(Key.W, Ctrl | Shift)]
    [InlineData(Key.D1, Ctrl | Shift)]
    [InlineData(Key.Left, ModifierKeys.None)]
    [InlineData(Key.Left, Alt | Shift)]
    [InlineData(Key.F5, Alt)]
    [InlineData(Key.Z, Ctrl)]
    [InlineData(Key.I, Ctrl)]                       // Ctrl+I is italics in editors, not DevTools
    [InlineData(Key.I, ModifierKeys.None)]
    [InlineData(Key.F12, Ctrl)]
    [InlineData(Key.D0, ModifierKeys.None)]
    [InlineData(Key.OemMinus, ModifierKeys.None)]
    public void Other_key_presses_are_left_alone(Key key, ModifierKeys mods) => Assert.Null(TabShortcuts.FromKey(key, mods));

    [Theory]
    [InlineData('n', 4, 0, 1)]
    [InlineData('n', 4, 3, 0)]      // wraps to the first tab
    [InlineData('p', 4, 0, 3)]      // wraps to the last tab
    [InlineData('p', 4, 2, 1)]
    [InlineData('1', 4, 3, 0)]
    [InlineData('4', 4, 0, 3)]
    [InlineData('9', 4, 0, 3)]      // Ctrl+9 is always the last tab
    [InlineData('9', 12, 0, 11)]
    [InlineData('8', 12, 0, 7)]
    [InlineData('n', 1, 0, 0)]
    public void The_target_tab_is_worked_out_from_the_count_and_the_current_tab(char action, int count, int current, int expected) =>
        Assert.Equal(expected, TabShortcuts.TabFor(action, count, current));

    [Theory]
    [InlineData(1.0, true, 1.1)]
    [InlineData(1.0, false, 0.9)]
    [InlineData(1.1, true, 1.25)]
    [InlineData(0.9, true, 1.0)]
    [InlineData(5.0, true, 5.0)]    // stops at the ends
    [InlineData(0.25, false, 0.25)]
    [InlineData(1.2, true, 1.25)]   // a zoom set elsewhere still steps to the next level
    [InlineData(1.2, false, 1.1)]
    public void Zoom_steps_through_the_usual_levels(double current, bool zoomIn, double expected) =>
        Assert.Equal(expected, TabShortcuts.NextZoom(current, zoomIn), 3);

    [Theory]
    [InlineData('5', 3)]            // there is no fifth tab
    [InlineData('n', 0)]
    [InlineData('t', 3)]
    public void No_tab_when_there_is_none_to_go_to(char action, int count) => Assert.Null(TabShortcuts.TabFor(action, count, 0));
}
