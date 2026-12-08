using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Navigation;

/// <summary>
/// A page that hosts a set of tabs and shows one at a time.
/// </summary>
public sealed partial class TabHostPage : Page, IShowHide
{
    private IReadOnlyList<TabSpec> _tabs = [];
    private readonly Dictionary<string, Frame> _frames = new();
    private string? _current;

    /// <summary>
    /// Creates the page.
    /// </summary>
    public TabHostPage() => InitializeComponent();

    /// <summary>
    /// Gets the key of the tab that is showing.
    /// </summary>
    public string? CurrentKey => _current;

    /// <summary>
    /// Reads the tabs to show from the navigation arguments.
    /// </summary>
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not TabHostArgs args)
        {
            return;
        }

        _tabs = args.Tabs;

        foreach (var t in _tabs)
        {
            var item = new SelectorBarItem { Text = t.Title, Tag = t.Key };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, "Tab_" + t.Key);
            Bar.Items.Add(item);
        }

        Bar.Visibility = _tabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        SelectTab(args.SelectedKey ?? _tabs[0].Key);
    }

    /// <summary>
    /// Selects the first tab.
    /// </summary>
    public void SelectFirstTab()
    {
        if (_tabs.Count > 0)
        {
            SelectTab(_tabs[0].Key);
        }
    }

    /// <summary>
    /// Opens a tab by key. Returns false when this host does not have it.
    /// </summary>
    public bool SelectTab(string key)
    {
        var item = Bar.Items.FirstOrDefault(i => (string?)i.Tag == key);

        if (item is null)
        {
            return false;
        }

        if (Bar.SelectedItem == item)
        {
            return true;
        }

        Bar.SelectedItem = item;

        return true;
    }

    private void Bar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is not string key)
        {
            return;
        }

        var tab = _tabs.FirstOrDefault(t => t.Key == key);

        if (tab is null)
        {
            return;
        }

        // One Frame per tab, kept once opened, so each tab keeps its scroll position and results.
        if (_current is not null && _frames.TryGetValue(_current, out var prev))
        {
            (prev.Content as IShowHide)?.OnHidden();
            prev.Visibility = Visibility.Collapsed;
        }

        _current = key;

        if (!_frames.TryGetValue(key, out var frame))
        {
            frame = new Frame { IsNavigationStackEnabled = false };
            _frames[key] = frame;
            TabContent.Children.Add(frame);
            frame.Navigate(tab.Page, tab.Parameter, Motion.Transition());
        }

        frame.Visibility = Visibility.Visible;
        (frame.Content as IShowHide)?.OnShown();
    }

    /// <inheritdoc/>
    public void OnShown() => (CurrentFrame?.Content as IShowHide)?.OnShown();

    /// <inheritdoc/>
    public void OnHidden() => (CurrentFrame?.Content as IShowHide)?.OnHidden();

    private Frame? CurrentFrame => _current is not null && _frames.TryGetValue(_current, out var f) ? f : null;
}

/// <summary>
/// One tab: its key (also the command palette target), title, and the page it shows.
/// </summary>
public sealed record TabSpec(string Key, string Title, Type Page, object? Parameter = null);

/// <summary>
/// Holds the tabs a tab host page should show.
/// </summary>
/// <param name="Tabs">The tabs to show.</param>
/// <param name="SelectedKey">The key of the tab to select first, if any.</param>
public sealed record TabHostArgs(IReadOnlyList<TabSpec> Tabs, string? SelectedKey);
