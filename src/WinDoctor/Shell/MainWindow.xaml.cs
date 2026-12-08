using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Shell;

/// <summary>
/// The application window: title bar, sidebar, search box, banners. Behavior lives in services; this class only wires the controls to them.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly NavigationService _nav;
    private readonly IUpdateService _updates;
    private readonly WindowBoundsService _bounds;
    private readonly CommandCatalog _catalog;
    private readonly TrayController _tray;
    private readonly SystemModel _system;
    private bool _quitting;

    /// <summary>
    /// Creates the main window and wires up its services.
    /// </summary>
    public MainWindow(
        NavigationService nav, DialogService dialogs, IThemeService theme, IUpdateService updates, ScanScheduler scheduler,
        WindowBoundsService bounds, CommandCatalog catalog, TrayController tray, SystemModel system)
    {
        _nav = nav; _updates = updates; _bounds = bounds; _catalog = catalog; _tray = tray; _system = system;
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        _bounds.Initialize(this);

        try
        {
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
        }
        catch
        {
        }

        AppWindow.Closing += OnClosing;
        AppWindow.Changed += OnAppWindowChanged;

        dialogs.Attach(() => Content.XamlRoot);
        theme.Apply((FrameworkElement)Content);
        TaskbarButton.Initialize(WinRT.Interop.WindowNative.GetWindowHandle(this));

        _nav.Attach(NavView, SectionHost, ShowAndGo, Quit);
        _nav.Changed += () => AppTitleBar.IsBackButtonEnabled = _nav.CanGoBack;
        ShortcutRegistry.Register(RootGrid, _nav, _nav.SidebarTags, () => SearchBox.Focus(FocusState.Programmatic));

        _updates.UpdateAvailable += (_, message) => { UpdateBar.Message = message; UpdateBar.IsOpen = true; };
        scheduler.NoticeNeeded += summary => ShowScanBar(summary.Title, summary.Message,
            summary.Level == WinDoctor.Core.Models.Severity.Critical ? InfoBarSeverity.Error : InfoBarSeverity.Warning);
        scheduler.Start(DispatcherQueue);

        _nav.Go("overview");
    }

    // ---- showing, hiding and quitting ----

    private void ShowAndGo(string? key)
    {
        AppWindow.Show();
        Activate();

        if (key is not null)
        {
            _nav.Go(key);
        }
    }

    private void Quit()
    {
        _quitting = true;
        _tray.Dispose();
        Close();
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        _bounds.Save();

        if (_quitting || !_tray.IsActive)
        {
            return;
        }

        args.Cancel = true;
        sender.Hide(); // keep running in the tray
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidSizeChange || args.DidPositionChange)
        {
            _bounds.Touched();
        }

        if (!args.DidVisibilityChange)
        {
            return;
        }
        // No live sampling while hidden; the tray's slow background sampling takes over.
        if (!sender.IsVisible)
        {
            _system.StopSampling();
        }
        else if (_nav.CurrentPage is OverviewPage)
        {
            _system.StartSampling();
        }
    }

    // ---- banners ----

    private void ShowScanBar(string title, string message, InfoBarSeverity severity)
    {
        ScanBar.Title = title;
        ScanBar.Message = message;
        ScanBar.Severity = severity;
        ScanBar.IsOpen = true;
    }

    private async Task ExportReportAsync()
    {
        try
        {
            ShowScanBar(Strings.Get("S_f9cd699011", "Report saved"), await _system.ExportHtmlAsync(), InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            ShowScanBar(Strings.Get("S_2d9e5c6fae", "Could not save the report"), ex.Message, InfoBarSeverity.Error);
        }
    }

    private void ScanBar_Action(object sender, RoutedEventArgs e)
    {
        ScanBar.IsOpen = false;
        _nav.Go("checks");
    }

    private void UpdateBar_Action(object sender, RoutedEventArgs e) => _updates.OpenReleasePage();

    private void UpdateBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            _updates.Dismiss();
        }
    }

    // ---- title-bar search ----

    private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
    {
        ShowSuggestions(SearchBox.Text);
        SearchBox.IsSuggestionListOpen = true;
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            ShowSuggestions(sender.Text);
        }
    }

    private void ShowSuggestions(string query) =>
        SearchBox.ItemsSource = WinDoctor.Core.Search.CommandSearch.Rank(_catalog.Build(ExportReportAsync), query, c => c.Title, c => c.Keywords).Take(8).ToList();

    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var cmd = args.ChosenSuggestion as PaletteCommand ?? (sender.ItemsSource as IEnumerable<PaletteCommand>)?.FirstOrDefault();
        sender.Text = "";
        cmd?.Run();
        _nav.CurrentPage?.Focus(FocusState.Programmatic);
    }

    // ---- navigation events ----

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args) => _nav.OnSelectionChanged(args);

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args) => _nav.OnItemInvoked(args);

    private void AppTitleBar_BackRequested(TitleBar sender, object args) => _nav.GoBack();

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) => NavView.IsPaneOpen = !NavView.IsPaneOpen;
}
