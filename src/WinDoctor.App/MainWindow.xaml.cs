using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using WinDoctor.App.ViewModels;
using WinDoctor.App.Views;
using WinDoctor.Core.Updates;
using Windows.Graphics;

namespace WinDoctor.App;

public sealed partial class MainWindow : Window
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private bool _quitting;
    private string? _currentTag;
    private string? _pendingTab;
    private ReleaseInfo? _pendingRelease;

    public MainWindow()
    {
        InitializeComponent();
        SystemModel.Initialize(DispatcherQueue);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(1120, 780));
        try { AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico")); } catch { }

        // Ctrl+, opens Settings. Handled on key-down because a KeyboardAccelerator with the raw comma key code crashes WinUI.
        RootGrid.PreviewKeyDown += (_, e) =>
        {
            if ((int)e.Key == 188 && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            {
                SelectTag("settings");
                e.Handled = true;
            }
        };

        AppWindow.Closing += OnClosing;
        AppWindow.Changed += OnAppWindowChanged;

        StartScheduler();
        RegisterShortcuts();
        ApplyTheme(App.Settings.Theme);

        SelectTag("overview"); // by tag: the first menu entry is a section header
        ContentFrame.Navigated += (_, _) => Bindings.Update();
    }

    // ---- scheduled scans (in-app: nothing is registered with Task Scheduler) ----

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _scheduleTimer;

    private void StartScheduler()
    {
        var first = DispatcherQueue.CreateTimer();
        first.Interval = TimeSpan.FromSeconds(45); // never compete with startup
        first.IsRepeating = false;
        first.Tick += async (_, _) => await RunScheduledScanIfDueAsync();
        first.Start();

        _scheduleTimer = DispatcherQueue.CreateTimer();
        _scheduleTimer.Interval = TimeSpan.FromMinutes(15);
        _scheduleTimer.Tick += async (_, _) => await RunScheduledScanIfDueAsync();
        _scheduleTimer.Start();
    }

    public async Task RunScheduledScanIfDueAsync()
    {
        var model = SystemModel.Instance;
        if (model.IsRunningChecks || !App.Settings.ScheduledScanDue(DateTime.UtcNow)) return;
        App.Settings.LastScheduledScanUtc = DateTime.UtcNow;
        App.Settings.Save();
        await model.RunChecksAsync();

        var summary = WinDoctor.Core.Diagnostics.ScanSummary.Build(model.LastResults);
        if (!summary.ShouldNotify) return;
        // A notification through the tray when it is there; otherwise a bar inside the window.
        if (App.Tray?.Notify(summary.Title, summary.Message, summary.Level == WinDoctor.Core.Models.Severity.Critical) != true)
        {
            ScanBar.Title = summary.Title;
            ScanBar.Message = summary.Message;
            ScanBar.Severity = summary.Level == WinDoctor.Core.Models.Severity.Critical ? InfoBarSeverity.Error : InfoBarSeverity.Warning;
            ScanBar.IsOpen = true;
        }
    }

    private async Task ExportFromPaletteAsync()
    {
        try
        {
            string path = await SystemModel.Instance.ExportHtmlAsync();
            ScanBar.Title = Strings.Get("S_f9cd699011", "Report saved");
            ScanBar.Message = path;
            ScanBar.Severity = InfoBarSeverity.Success;
        }
        catch (Exception ex)
        {
            ScanBar.Title = Strings.Get("S_2d9e5c6fae", "Could not save the report");
            ScanBar.Message = ex.Message;
            ScanBar.Severity = InfoBarSeverity.Error;
        }
        ScanBar.IsOpen = true;
    }

    private void ScanBar_Action(object sender, RoutedEventArgs e)
    {
        ScanBar.IsOpen = false;
        SelectTag("checks");
    }

    // ---- theme, shortcuts, command palette ----

    public void ApplyTheme(string theme)
    {
        if (Content is FrameworkElement root)
            root.RequestedTheme = theme switch { "Light" => ElementTheme.Light, "Dark" => ElementTheme.Dark, _ => ElementTheme.Default };
    }

    private void RegisterShortcuts()
    {
        void Add(Windows.System.VirtualKey key, Windows.System.VirtualKeyModifiers mod, Action run)
        {
            // A key outside the VirtualKey enum (for example comma) crashes WinUI at launch; refuse it here, handle it on key-down.
            if (!WinDoctor.Core.Platform.ShortcutKeys.IsAcceleratorSafe((int)key)) return;
            var acc = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = key, Modifiers = mod };
            acc.Invoked += (_, e) => { run(); e.Handled = true; };
            RootGrid.KeyboardAccelerators.Add(acc);
        }

        Add(Windows.System.VirtualKey.K, Windows.System.VirtualKeyModifiers.Control, OpenPalette);
        // Ctrl+1..9 jump to the first nine pages in sidebar order.
        var pages = NavView.MenuItems.OfType<NavigationViewItem>().Select(i => (string)i.Tag).ToList();
        for (int n = 1; n <= 9 && n <= pages.Count; n++)
        {
            string tag = pages[n - 1];
            Add(Windows.System.VirtualKey.Number1 + (n - 1), Windows.System.VirtualKeyModifiers.Control, () => SelectTag(tag));
        }
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e) => OpenPalette();

    public void OpenPalette()
    {
        var commands = new List<Controls.PaletteCommand>();
        var sidebar = NavView.MenuItems.OfType<NavigationViewItem>().Select(i => (string)i.Tag).ToList();
        foreach (var d in NavMap.All)
        {
            int n = d.Key == d.NavTag ? sidebar.IndexOf(d.Key) + 1 : 0;
            string hint = n is >= 1 and <= 9 ? $"Ctrl+{n}" : Strings.Get("S_15e97338c2", "Go to page");
            string key = d.Key;
            commands.Add(new Controls.PaletteCommand(NavMap.Title(d), d.Glyph, hint, Strings.Get("S_6c3b1b2140", "page open go ") + d.Keywords, () => Go(key)));
        }
        commands.Add(new(Strings.Get("S_aeb0ca1594", "Scan now"), "", Strings.Get("S_97c89a4d66", "Action"), Strings.Get("S_831f27a38b", "run checks health scan refresh"), () => { Go("checks"); _ = SystemModel.Instance.RunChecksAsync(); }));
        commands.Add(new(Strings.Get("S_e08e8627ed", "Export health report"), "\uE78C", Strings.Get("S_97c89a4d66", "Action"), Strings.Get("S_ad64b91ce8", "save html report"), () => _ = ExportFromPaletteAsync()));
        commands.Add(new(Strings.Get("S_8f76986c3f", "Theme: Light"), "", Strings.Get("S_97c89a4d66", "Action"), Strings.Get("S_acfe1fdee8", "appearance light mode"), () => SetTheme("Light")));
        commands.Add(new(Strings.Get("S_53d0127362", "Theme: Dark"), "", Strings.Get("S_97c89a4d66", "Action"), Strings.Get("S_88fed78faa", "appearance dark mode"), () => SetTheme("Dark")));
        commands.Add(new(Strings.Get("S_759623ff32", "Theme: Match Windows"), "", Strings.Get("S_97c89a4d66", "Action"), Strings.Get("S_1a1923e797", "appearance system default"), () => SetTheme("System")));
        commands.Add(new(Strings.Get("S_0c20a29861", "Quit WinDoctor"), "", Strings.Get("S_97c89a4d66", "Action"), Strings.Get("S_b401a30aaa", "exit close"), Quit));
        Palette.Open(commands);
    }

    private void SetTheme(string theme)
    {
        App.Settings.Theme = theme;
        App.Settings.Save();
        ApplyTheme(theme);
    }

    // ---- tray integration ----

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_quitting || App.Tray is not { IsActive: true }) return;
        args.Cancel = true;
        sender.Hide(); // keep running in the tray
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidVisibilityChange) return;
        // No live sampling while hidden; the tray's slow background sampling takes over.
        if (!sender.IsVisible) SystemModel.Instance.StopSampling();
        else if (ContentFrame.Content is OverviewPage) SystemModel.Instance.StartSampling();
    }

    public void ShowAndActivate(string? tag = null)
    {
        AppWindow.Show();
        Activate();
        if (tag != null) Go(tag);
    }

    public void Quit()
    {
        _quitting = true;
        App.Tray?.Dispose();
        Close();
    }

    /// <summary>Opens any destination: a sidebar page, or a tab inside one (for example "duplicates").</summary>
    public void Go(string key)
    {
        var dest = NavMap.Find(key);
        if (dest == null) { SelectTag(key); return; }
        if (_currentTag == dest.NavTag && ContentFrame.Content is TabHostPage host) { host.SelectTab(key); return; }
        _pendingTab = key == dest.NavTag ? null : key;
        SelectTag(dest.NavTag);
    }

    private void SelectTag(string tag)
    {
        foreach (var item in NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>())
            if ((string?)item.Tag == tag) { NavView.SelectedItem = item; return; }
    }

    // ---- updates ----

    /// <summary>Checks GitHub for a newer release. Automatic checks respect the daily limit and a dismissed version.</summary>
    public async Task<ReleaseInfo?> CheckForUpdatesAsync(bool manual)
    {
        var settings = App.Settings;
        if (!manual && !settings.UpdateCheckDue(DateTime.UtcNow)) return null;

        var release = await UpdateChecker.GetLatestAsync(Http);
        if (release != null) // a failed check (offline, no release yet) must not delay the next attempt by a day
        {
            settings.LastUpdateCheckUtc = DateTime.UtcNow;
            settings.Save();
        }

        if (release != null && UpdateChecker.IsNewer(release.Version, AppInfo.Version)
            && (manual || release.Tag != settings.DismissedUpdate))
        {
            _pendingRelease = release;
            UpdateBar.Message = Strings.F("S_c8326f2cfc", "WinDoctor {0}.{1}.{2} is available. You have {3}.", release.Version.Major, release.Version.Minor, Math.Max(release.Version.Build, 0), AppInfo.VersionText);
            UpdateBar.IsOpen = true;
        }
        return release;
    }

    private void UpdateBar_Action(object sender, RoutedEventArgs e) => OpenReleasePage();

    public void OpenReleasePage()
    {
        // Only ever open an https github.com page; the URL comes from a network response.
        if (_pendingRelease?.PageUrl is { Length: > 0 } url
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host == "github.com" || uri.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase)))
        {
            try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
        }
    }

    private void UpdateBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason != InfoBarCloseReason.CloseButton || _pendingRelease == null) return;
        App.Settings.DismissedUpdate = _pendingRelease.Tag; // do not nag about this version again
        App.Settings.Save();
    }

    // ---- navigation ----

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        string? tag = args.SelectedItemContainer?.Tag as string;
        if (tag == null || tag == _currentTag) return;
        _currentTag = tag;
        // A short entrance slide keeps page changes from feeling like a hard cut.
        var tabs = NavMap.TabsFor(tag);
        if (tabs != null)
            ContentFrame.Navigate(typeof(TabHostPage), new TabHostArgs(tabs, _pendingTab), new EntranceNavigationTransitionInfo());
        else
        {
            var (page, parameter) = NavMap.PlainPage(tag);
            ContentFrame.Navigate(page, parameter, new EntranceNavigationTransitionInfo());
        }
        _pendingTab = null;
    }


    /// <summary>Clicking the entry that is already open returns a tabbed page to its first tab.</summary>
    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer?.Tag is string tag && tag == _currentTag && ContentFrame.Content is TabHostPage host)
            host.SelectFirstTab();
    }

    private void AppTitleBar_BackRequested(TitleBar sender, object args)
    {
        if (ContentFrame.CanGoBack) ContentFrame.GoBack();
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) =>
        NavView.IsPaneOpen = !NavView.IsPaneOpen;
}
