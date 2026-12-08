using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Platform;

namespace WinDoctor.Shell;

/// <summary>
/// Window-wide keyboard shortcuts: Ctrl+K (search), Ctrl+1..9 (pages), Alt+Left (back), Ctrl+, (settings), mouse back button.
/// </summary>
public static class ShortcutRegistry
{
    /// <summary>
    /// Adds the window-wide keyboard shortcuts to the root element.
    /// </summary>
    public static void Register(UIElement root, INavigationService nav, IReadOnlyList<string> sidebarTags, Action openSearch)
    {
        void Add(Windows.System.VirtualKey key, Windows.System.VirtualKeyModifiers mod, Action run)
        {
            // A key outside the VirtualKey enum (for example comma) crashes WinUI at launch; refuse it here, handle it on key-down.
            if (!ShortcutKeys.IsAcceleratorSafe((int)key))
            {
                return;
            }

            var acc = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = key, Modifiers = mod };
            acc.Invoked += (_, e) => { run(); e.Handled = true; };
            root.KeyboardAccelerators.Add(acc);
        }

        Add(Windows.System.VirtualKey.K, Windows.System.VirtualKeyModifiers.Control, openSearch);
        Add(Windows.System.VirtualKey.Left, Windows.System.VirtualKeyModifiers.Menu, nav.GoBack);
        // Ctrl+1..9 jump to the first nine pages in sidebar order.
        for (var n = 1; n <= 9 && n <= sidebarTags.Count; n++)
        {
            var tag = sidebarTags[n - 1];
            Add(Windows.System.VirtualKey.Number1 + (n - 1), Windows.System.VirtualKeyModifiers.Control, () => nav.Go(tag));
        }

        // Mouse "back" side button.
        root.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(root).Properties.IsXButton1Pressed)
            {
                nav.GoBack();
                e.Handled = true;
            }
        };

        // Ctrl+, opens Settings. Handled on key-down because a KeyboardAccelerator with the raw comma key code crashes WinUI.
        root.PreviewKeyDown += (_, e) =>
        {
            if ((int)e.Key == 188 && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            {
                nav.Go("settings");
                e.Handled = true;
            }
        };
    }
}
