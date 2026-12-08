using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Settings;
using WinDoctor.Core.Updates;

namespace WinDoctor.App.Views;

public sealed partial class SettingsPage : Page
{
    private readonly bool _loading = true;
    private bool _loading2;

    public SettingsPage()
    {
        InitializeComponent();
        var s = App.Settings;
        StartupToggle.IsOn = s.LaunchAtSignIn;
        TrayToggle.IsOn = s.ShowInTray;
        NudgeToggle.IsOn = s.Nudges;
        NudgeToggle.IsEnabled = s.ShowInTray;
        UpdateToggle.IsOn = s.CheckForUpdates;
        PathText.Text = AppSettings.DefaultPath;
        ThemeBox.SelectedIndex = s.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        ScheduleBox.SelectedIndex = s.ScheduledScan switch { "Daily" => 1, "Weekly" => 2, _ => 0 };
        _loading = false;
        _ = SyncStartupToggleAsync();
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeBox.SelectedItem is not ComboBoxItem { Tag: string theme }) return;
        App.Settings.Theme = theme;
        App.Settings.Save();
        App.MainWindow?.ApplyTheme(theme);
    }

    private void Schedule_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ScheduleBox.SelectedItem is not ComboBoxItem { Tag: string mode }) return;
        App.Settings.ScheduledScan = mode;
        App.Settings.LastScheduledScanUtc = DateTime.UtcNow; // the first scan comes one full interval from now
        App.Settings.Save();
    }

    private async Task SyncStartupToggleAsync()
    {
        bool on = await WinDoctor.App.Platform.LaunchAtSignIn.IsEnabledAsync();
        _loading2 = true; StartupToggle.IsOn = on; _loading2 = false;
    }

    private void TestToast_Click(object sender, RoutedEventArgs e)
    {
        string title = Strings.Get("Test_toastTitle", "WinDoctor test notification");
        string body = Strings.Get("Test_toastBody", "This is what a scheduled scan summary looks like.");
        if (!WinDoctor.App.Platform.Toasts.Show(title, body)) App.Tray?.Notify(title, body, false);
    }

    private async void Startup_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _loading2) return;
        bool ok = await WinDoctor.App.Platform.LaunchAtSignIn.SetAsync(StartupToggle.IsOn);
        if (!ok)
        {
            // Windows refused (policy, or the user turned it off in Settings > Startup apps): show the truth and point to Windows.
            _loading2 = true; StartupToggle.IsOn = await WinDoctor.App.Platform.LaunchAtSignIn.IsEnabledAsync(); _loading2 = false;
            _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:startupapps"));
        }
        App.Settings.LaunchAtSignIn = StartupToggle.IsOn;
        App.Settings.Save();
    }

    private void Tray_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        App.Settings.ShowInTray = TrayToggle.IsOn;
        NudgeToggle.IsEnabled = TrayToggle.IsOn;
        App.Settings.Save();
        App.Tray?.Apply();
    }

    private void Nudge_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        App.Settings.Nudges = NudgeToggle.IsOn;
        App.Settings.Save();
    }

    private void Update_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        App.Settings.CheckForUpdates = UpdateToggle.IsOn;
        App.Settings.Save();
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainWindow == null) return;
        CheckButton.IsEnabled = false; CheckResult.Text = Strings.Get("S_820d6004b0", "Checking…");
        try
        {
            var release = await App.MainWindow.CheckForUpdatesAsync(manual: true);
            CheckResult.Text = release == null
                ? Strings.Get("S_d3ef021021", "Could not find a release. You may be offline, or none is published yet.")
                : UpdateChecker.IsNewer(release.Version, AppInfo.Version)
                    ? Strings.F("S_6de04fe824", "Version {0}.{1}.{2} is available.", release.Version.Major, release.Version.Minor, Math.Max(release.Version.Build, 0))
                    : Strings.F("S_907f3e6c49", "You are up to date ({0}).", AppInfo.VersionText);
        }
        finally { CheckButton.IsEnabled = true; }
    }
}
