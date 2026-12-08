using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Settings;
using WinDoctor.Core.Updates;

namespace WinDoctor.Features.Settings;

/// <summary>
/// Everything on the Settings page. Changing a property saves it and applies it right away.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IThemeService _theme;
    private readonly TrayController _tray;
    private readonly INotificationService _notifications;
    private readonly IUpdateService _updates;
    private readonly TimeProvider _clock;
    private bool _loading = true;

    /// <summary>
    /// Creates the view model.
    /// </summary>
    public SettingsViewModel(ISettingsService settings, IThemeService theme, TrayController tray, INotificationService notifications, IUpdateService updates, TimeProvider clock)
    {
        _settings = settings; _theme = theme; _tray = tray; _notifications = notifications; _updates = updates; _clock = clock;
        var s = settings.Current;
        ThemeIndex = SettingChoices.IndexOf(SettingChoices.Themes, s.Theme);
        ScheduleIndex = SettingChoices.IndexOf(SettingChoices.Schedules, s.ScheduledScan);
        StartupOn = s.LaunchAtSignIn;
        TrayOn = s.ShowInTray;
        NudgesOn = s.Nudges;
        UpdatesOn = s.CheckForUpdates;
        _loading = false;
        _ = SyncStartupAsync();
    }

    /// <summary>
    /// The path of the settings file.
    /// </summary>
    public string SettingsPath => AppSettings.DefaultPath;

    [ObservableProperty] public partial int ThemeIndex { get; set; }
    [ObservableProperty] public partial int ScheduleIndex { get; set; }
    [ObservableProperty] public partial bool StartupOn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeNudges))]
    public partial bool TrayOn { get; set; }

    [ObservableProperty] public partial bool NudgesOn { get; set; }
    [ObservableProperty] public partial bool UpdatesOn { get; set; }
    [ObservableProperty] public partial string CheckResult { get; set; } = "";

    /// <summary>
    /// Notifications about lasting problems need the notification area icon.
    /// </summary>
    public bool CanChangeNudges => TrayOn;

    partial void OnThemeIndexChanged(int value)
    {
        if (!_loading)
        {
            _theme.Set(SettingChoices.At(SettingChoices.Themes, value));
        }
    }

    partial void OnScheduleIndexChanged(int value)
    {
        if (_loading)
        {
            return;
        }

        var schedule = SettingChoices.At(SettingChoices.Schedules, value);
        var now = _clock.GetUtcNow().UtcDateTime;

        // The first scan comes one full interval from now.
        _settings.Update(s => s with { ScheduledScan = schedule, LastScheduledScanUtc = now });
    }

    partial void OnTrayOnChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _settings.Update(s => s with { ShowInTray = value });
        _tray.Apply();
    }

    partial void OnNudgesOnChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _settings.Update(s => s with { Nudges = value });
    }

    partial void OnUpdatesOnChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _settings.Update(s => s with { CheckForUpdates = value });
    }

    async partial void OnStartupOnChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        bool ok = await LaunchAtSignIn.SetAsync(value);

        if (!ok)
        {
            // Windows refused (policy, or the user turned it off in Settings > Startup apps): show the truth and point to Windows.
            await SyncStartupAsync();
            SystemSettings.OpenStartupApps();

            return;
        }

        _settings.Update(s => s with { LaunchAtSignIn = value });
    }

    /// <summary>
    /// Shows what Windows really says (the user can change it in Settings > Startup apps), without re-applying it.
    /// </summary>
    private async Task SyncStartupAsync()
    {
        var on = await LaunchAtSignIn.IsEnabledAsync();
        var was = _loading;
        _loading = true;
        StartupOn = on;
        _loading = was;
    }

    [RelayCommand]
    private void SendTestNotification()
    {
        var title = Strings.Get("Test_toastTitle", "WinDoctor test notification");
        var body = Strings.Get("Test_toastBody", "This is what a scheduled scan summary looks like.");
        _notifications.Notify(title, body, warning: false);
    }

    [RelayCommand]
    private async Task CheckNowAsync()
    {
        CheckResult = Strings.Get("S_820d6004b0", "Checking…");
        var release = await _updates.CheckAsync(manual: true);
        CheckResult = release is null
            ? Strings.Get("S_d3ef021021", "Could not find a release. You may be offline, or none is published yet.")
            : UpdateChecker.IsNewer(release.Version, AppInfo.Version)
                ? Strings.F("S_6de04fe824", "Version {0}.{1}.{2} is available.", release.Version.Major, release.Version.Minor, Math.Max(release.Version.Build, 0))
                : Strings.F("S_907f3e6c49", "You are up to date ({0}).", AppInfo.VersionText);
    }
}
