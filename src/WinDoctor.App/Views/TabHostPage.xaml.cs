using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.App.Views;

public sealed partial class TabHostPage : Page
{
    private IReadOnlyList<TabSpec> _tabs = [];

    public TabHostPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not TabHostArgs args) return;
        _tabs = args.Tabs;
        foreach (var t in _tabs)
        {
            var item = new SelectorBarItem { Text = t.Title, Tag = t.Key };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, "Tab_" + t.Key);
            Bar.Items.Add(item);
        }
        Bar.Visibility = _tabs.Count > 1 ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        SelectTab(args.SelectedKey ?? _tabs[0].Key);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) =>
        Inner.Navigate(typeof(Page), null, new SuppressNavigationTransitionInfo()); // lets the open tab's page stop its work

    public void SelectFirstTab()
    {
        if (_tabs.Count > 0) SelectTab(_tabs[0].Key);
    }

    /// <summary>Opens a tab by key. Returns false when this host does not have it.</summary>
    public bool SelectTab(string key)
    {
        var item = Bar.Items.FirstOrDefault(i => (string?)i.Tag == key);
        if (item == null) return false;
        if (Bar.SelectedItem == item) return true;
        Bar.SelectedItem = item;
        return true;
    }

    private void Bar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is not string key) return;
        var tab = _tabs.FirstOrDefault(t => t.Key == key);
        if (tab == null) return;
        Inner.Navigate(tab.Page, tab.Parameter, new EntranceNavigationTransitionInfo());
        Inner.BackStack.Clear();
    }
}

/// <summary>One tab: its key (also the command palette target), title, and the page it shows.</summary>
public sealed record TabSpec(string Key, string Title, Type Page, object? Parameter = null);

public sealed record TabHostArgs(IReadOnlyList<TabSpec> Tabs, string? SelectedKey);
