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

public class NudgeTests
{
    private static HealthSnapshot Snap(double mem = 40, params ProcessSample[] procs) =>
        new(10, mem, 0, 0, 50, false, TimeSpan.FromHours(1), procs);

    [Fact]
    public void Memory_nudge_after_120s_then_cooldown()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        Assert.Empty(t.Observe(Snap(97), t0));
        Assert.Empty(t.Observe(Snap(97), t0.AddSeconds(119)));
        Assert.Single(t.Observe(Snap(97), t0.AddSeconds(121)));
        Assert.Empty(t.Observe(Snap(97), t0.AddMinutes(10)));          // cooldown
        Assert.Single(t.Observe(Snap(97), t0.AddMinutes(33)));         // cooldown over
    }

    [Fact]
    public void Recovery_resets_the_clock()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        t.Observe(Snap(97), t0);
        t.Observe(Snap(50), t0.AddSeconds(60));                          // recovered
        Assert.Empty(t.Observe(Snap(97), t0.AddSeconds(90)));            // clock restarted
        Assert.Empty(t.Observe(Snap(97), t0.AddSeconds(200)));           // only 110 s since restart
        Assert.Single(t.Observe(Snap(97), t0.AddSeconds(215)));
    }

    [Fact]
    public void Hot_process_nudges_but_system_idle_does_not()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        var hot = new[] { new ProcessSample("chrome", 1, 95, 0), new ProcessSample("System", 4, 99, 0) };
        t.Observe(Snap(40, hot), t0);
        var n = t.Observe(Snap(40, hot), t0.AddSeconds(130));
        Assert.Equal("cpu:chrome", n.Single().Key);
    }

    [Fact]
    public void Normal_load_never_nudges()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        for (int i = 0; i < 100; i++) Assert.Empty(t.Observe(Snap(60, new ProcessSample("a", 1, 50, 0)), t0.AddSeconds(i * 10)));
    }
}

public class UpdateTests
{
    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.0", "1.0")]
    [InlineData("v2.0.0-beta.1", "2.0.0")]
    public void Parse_version(string tag, string expected) => Assert.Equal(Version.Parse(expected), UpdateChecker.ParseVersion(tag));

    [Theory]
    [InlineData("latest")]
    [InlineData("")]
    [InlineData(null)]
    public void Bad_tags_are_null(string? tag) => Assert.Null(UpdateChecker.ParseVersion(tag));

    [Fact]
    public void Newer_comparison_ignores_missing_parts()
    {
        Assert.True(UpdateChecker.IsNewer(new Version(0, 2, 0), new Version(0, 1, 0, 0)));
        Assert.False(UpdateChecker.IsNewer(new Version(0, 1, 0), new Version(0, 1, 0, 0)));
        Assert.False(UpdateChecker.IsNewer(new Version(0, 1), new Version(0, 1, 0, 0)));
    }

    private static string Json(string tag, string url, bool draft = false, bool pre = false) =>
        $$"""{"tag_name":"{{tag}}","html_url":"{{url}}","draft":{{draft.ToString().ToLower()}},"prerelease":{{pre.ToString().ToLower()}},"body":"notes"}""";

    [Fact]
    public void Parses_a_good_release()
    {
        var r = UpdateChecker.ParseLatest(Json("v0.3.0", $"https://github.com/{UpdateChecker.Repo}/releases/tag/v0.3.0"));
        Assert.NotNull(r); Assert.Equal(new Version(0, 3, 0), r!.Version); Assert.Equal("notes", r.Notes);
    }

    [Fact]
    public void Rejects_draft_prerelease_foreign_url_and_garbage()
    {
        string ok = $"https://github.com/{UpdateChecker.Repo}/releases/tag/v1";
        Assert.Null(UpdateChecker.ParseLatest(Json("v1.0.0", ok, draft: true)));
        Assert.Null(UpdateChecker.ParseLatest(Json("v1.0.0", ok, pre: true)));
        Assert.Null(UpdateChecker.ParseLatest(Json("v1.0.0", "https://evil.example/x")));
        Assert.Null(UpdateChecker.ParseLatest("not json"));
        Assert.Null(UpdateChecker.ParseLatest("{}"));
    }
}
