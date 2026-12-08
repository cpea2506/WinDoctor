using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Settings;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class SettingsTests
{
    [Fact]
    public void Defaults_nudges_off_tray_and_updates_on()
    {
        var s = new AppSettings();
        Assert.True(s.ShowInTray); Assert.False(s.Nudges); Assert.True(s.CheckForUpdates);
    }

    [Fact]
    public void Round_trips_and_survives_corruption()
    {
        using var d = new TempDir();
        string path = Path.Combine(d.Path, "sub", "settings.json");
        var s = new AppSettings { Nudges = true, ShowInTray = false, DismissedUpdate = "1.2.0", LastUpdateCheckUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc) };
        Assert.True(s.Save(path));
        var back = AppSettings.Load(path);
        Assert.True(back.Nudges); Assert.False(back.ShowInTray); Assert.Equal("1.2.0", back.DismissedUpdate);

        File.WriteAllText(path, "{ not json");
        Assert.True(AppSettings.Load(path).ShowInTray); // defaults, no exception
        Assert.False(AppSettings.Load(Path.Combine(d.Path, "missing.json")).Nudges);
    }

    [Fact]
    public void Update_check_once_a_day()
    {
        var now = DateTime.UtcNow;
        Assert.True(new AppSettings().UpdateCheckDue(now));
        Assert.False(new AppSettings { LastUpdateCheckUtc = now.AddHours(-2) }.UpdateCheckDue(now));
        Assert.True(new AppSettings { LastUpdateCheckUtc = now.AddHours(-25) }.UpdateCheckDue(now));
        Assert.False(new AppSettings { CheckForUpdates = false }.UpdateCheckDue(now));
    }
}

