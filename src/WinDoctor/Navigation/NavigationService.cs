using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace WinDoctor.Navigation;

/// <summary>
/// Keeps one Frame per sidebar section (created on first visit and then kept, so scroll position and the open tab survive),
/// the back history, and the rules for opening any destination by key. The window supplies the controls through <see cref="Attach"/>.
/// </summary>
public sealed class NavigationService : INavigationService
{
    private readonly Dictionary<string, Frame> _sections = new();
    private readonly Stack<(string Tag, string? Tab)> _back = new();
    private NavigationView? _nav;
    private Panel? _host;
    private Action<string?>? _show;
    private Action? _quit;
    private string? _currentTag;
    private string? _pendingTab;
    private bool _goingBack;

    /// <summary>
    /// Raised after the section or its back state changes, so the title bar can enable its back button.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Connects the service to the navigation view, content host and window callbacks.
    /// </summary>
    public void Attach(NavigationView nav, Panel host, Action<string?> showWindow, Action quit)
    {
        _nav = nav;
        _host = host;
        _show = showWindow;
        _quit = quit;
    }

    /// <summary>
    /// Gets whether there is a previous page to return to.
    /// </summary>
    public bool CanGoBack => _back.Count > 0;

    /// <summary>
    /// The page now showing in the active section (inside a tab host, the host itself).
    /// </summary>
    public Page? CurrentPage => _currentTag is not null && _sections.TryGetValue(_currentTag, out var f) ? f.Content as Page : null;

    /// <summary>
    /// Tags of the sidebar pages in order (the footer entries are not numbered shortcuts).
    /// </summary>
    public IReadOnlyList<string> SidebarTags =>
        _nav?.MenuItems.OfType<NavigationViewItem>().Select(i => (string)i.Tag).ToList() ?? [];

    /// <summary>
    /// Shows the main window, optionally navigating to a page.
    /// </summary>
    public void ShowWindow(string? key = null) => _show?.Invoke(key);

    /// <summary>
    /// Exits the application.
    /// </summary>
    public void Quit() => _quit?.Invoke();

    /// <summary>
    /// Navigates to the page with the given key.
    /// </summary>
    public void Go(string key)
    {
        var dest = NavMap.Find(key);

        if (dest is null)
        {
            SelectTag(key);

            return;
        }

        if (_currentTag == dest.NavTag && CurrentPage is TabHostPage host)
        {
            host.SelectTab(key);

            return;
        }

        _pendingTab = key == dest.NavTag ? null : key;
        SelectTag(dest.NavTag);
    }

    /// <summary>
    /// Navigates back to the previous page.
    /// </summary>
    public void GoBack()
    {
        if (_back.Count == 0)
        {
            return;
        }

        var (tag, tab) = _back.Pop();
        _goingBack = true;

        try
        {
            _pendingTab = tab;
            SelectTag(tag);
        }
        finally
        {
            _goingBack = false;
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// The sidebar selection changed: show (creating if needed) that section's frame and pause the one being left.
    /// </summary>
    public void OnSelectionChanged(NavigationViewSelectionChangedEventArgs args)
    {
        if (_host is null || args.SelectedItemContainer?.Tag is not string tag || tag == _currentTag)
        {
            return;
        }

        // Remember where we were so Back (button, Alt+Left, mouse back) can return to it.
        if (_currentTag is not null && !_goingBack)
        {
            _back.Push((_currentTag, (CurrentPage as TabHostPage)?.CurrentKey));
        }

        (CurrentPage as IShowHide)?.OnHidden();

        if (_currentTag is not null && _sections.TryGetValue(_currentTag, out var old))
        {
            old.Visibility = Visibility.Collapsed;
        }

        _currentTag = tag;

        if (!_sections.TryGetValue(tag, out var frame))
        {
            frame = new Frame { IsNavigationStackEnabled = false };
            _sections[tag] = frame;
            _host.Children.Add(frame);
            var tabs = NavMap.TabsFor(tag);
            var transition = Motion.Transition();

            if (tabs is not null)
            {
                frame.Navigate(typeof(TabHostPage), new TabHostArgs(tabs, _pendingTab), transition);
            }
            else
            {
                var (page, parameter) = NavMap.PlainPage(tag);
                frame.Navigate(page, parameter, transition);
            }
        }
        else if (_pendingTab is not null && frame.Content is TabHostPage existing)
        {
            existing.SelectTab(_pendingTab);
        }

        frame.Visibility = Visibility.Visible;
        _pendingTab = null;
        (frame.Content as IShowHide)?.OnShown();
        Changed?.Invoke();
    }

    /// <summary>
    /// Clicking the entry that is already open returns a tabbed page to its first tab.
    /// </summary>
    public void OnItemInvoked(NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer?.Tag is string tag && tag == _currentTag && CurrentPage is TabHostPage host)
        {
            host.SelectFirstTab();
        }
    }

    private void SelectTag(string tag)
    {
        if (_nav is null)
        {
            return;
        }

        foreach (var item in _nav.MenuItems.Concat(_nav.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if ((string?)item.Tag == tag)
            {
                _nav.SelectedItem = item;

                return;
            }
        }
    }
}
