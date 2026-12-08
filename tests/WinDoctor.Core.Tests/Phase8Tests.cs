using WinDoctor.Core.Boot;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Crashes;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Duplicates;
using WinDoctor.Core.Hardware;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class CrashAnalyzerTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("The bugcheck was: 0x00000133 (0x0000000000000001, 0x1)", "0x00000133")]
    [InlineData("0x133", "0x00000133")]
    [InlineData("no code here", null)]
    [InlineData("0x00000000", null)]
    public void Bugcheck_code_is_parsed_and_padded(string text, string? expected) =>
        Assert.Equal(expected, CrashAnalyzer.ParseBugCheckCode(text));

    [Fact]
    public void Same_bugcheck_is_grouped_and_explained()
    {
        var groups = CrashAnalyzer.Group(
        [
            new CrashEvent(Now.AddDays(-1), CrashKind.BlueScreen, "Blue screen", "", "0x00000133"),
            new CrashEvent(Now.AddDays(-2), CrashKind.BlueScreen, "Blue screen", "", "0x00000133"),
            new CrashEvent(Now.AddDays(-3), CrashKind.BlueScreen, "Blue screen", "", "0x0000009F"),
        ], Now);
        Assert.Equal(2, groups.Count);
        var g = groups.Single(x => x.Key == "0x00000133");
        Assert.Equal(2, g.Count);
        Assert.Contains("DPC_WATCHDOG_VIOLATION", g.Title);
        Assert.Equal(Severity.Critical, g.Severity); // recent blue screen
    }

    [Fact]
    public void Unknown_bugcheck_says_so_honestly()
    {
        var g = CrashAnalyzer.Group([new CrashEvent(Now, CrashKind.BlueScreen, "Blue screen", "", "0x00000999")], Now).Single();
        Assert.Contains("no plain-language note", g.Explanation);
    }

    [Fact]
    public void App_crashes_group_by_app_and_use_the_module_hint()
    {
        var events = Enumerable.Range(0, 6).Select(i =>
            new CrashEvent(Now.AddHours(-i), CrashKind.AppCrash, "Foo.exe", "ntdll.dll", "0xc0000005")).ToList();
        var g = CrashAnalyzer.Group(events, Now).Single();
        Assert.Equal(6, g.Count);
        Assert.Equal(Severity.Warn, g.Severity);
        Assert.Contains("core Windows library", g.Explanation);
    }

    [Fact]
    public void A_single_old_app_crash_is_not_alarming()
    {
        var g = CrashAnalyzer.Group([new CrashEvent(Now.AddDays(-20), CrashKind.AppCrash, "Bar.exe", "bar.dll")], Now).Single();
        Assert.Equal(Severity.Ok, g.Severity);
    }

    [Fact]
    public void Serious_groups_sort_first()
    {
        var groups = CrashAnalyzer.Group(
        [
            new CrashEvent(Now, CrashKind.AppHang, "A.exe"),
            new CrashEvent(Now.AddDays(-5), CrashKind.BlueScreen, "Blue screen", "", "0x0000000A"),
        ], Now);
        Assert.Equal(CrashKind.BlueScreen, groups[0].Kind);
    }

    [Fact]
    public void No_events_gives_no_groups() => Assert.Empty(CrashAnalyzer.Group([], Now));
}

public class HardwareTests
{
    [Theory]
    [InlineData(100, 95, 95)]
    [InlineData(50000, 30000, 60)]
    [InlineData(0, 100, 0)]
    public void Battery_health_percent(int design, int full, int expected) =>
        Assert.Equal(expected, new BatteryHealthInfo(design, full).HealthPercent);

    [Fact]
    public void Battery_ratings()
    {
        Assert.Equal(Severity.Ok, HardwareHealth.RateBattery(90).Level);
        Assert.Equal(Severity.Warn, HardwareHealth.RateBattery(70).Level);
        Assert.Equal(Severity.Critical, HardwareHealth.RateBattery(40).Level);
    }

    private static DiskHealthInfo Disk(ushort health, int? wear = null, int? temp = null) =>
        new("D", "SSD", "NVMe", 1000, health, wear, temp, null);

    [Fact]
    public void Unhealthy_disk_is_critical() => Assert.Equal(Severity.Critical, HardwareHealth.RateDisk(Disk(2)).Level);

    [Fact]
    public void High_wear_overrides_a_healthy_state() => Assert.Equal(Severity.Critical, HardwareHealth.RateDisk(Disk(0, wear: 95)).Level);

    [Fact]
    public void Healthy_disk_without_counters_is_ok_and_does_not_invent_numbers()
    {
        var (level, _) = HardwareHealth.RateDisk(Disk(0));
        Assert.Equal(Severity.Ok, level);
    }

    [Fact]
    public void Unknown_state_is_skipped() => Assert.Equal(Severity.Skipped, HardwareHealth.RateDisk(Disk(5)).Level);
}

public class BootAnalyzerTests
{
    private const string Fixture = """
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>100</EventID><TimeCreated SystemTime="2026-12-07T08:00:00.000000000Z" /></System>
          <EventData><Data Name="BootTime">48210</Data><Data Name="MainPathBootTime">31000</Data><Data Name="BootPostBootTime">17210</Data><Data Name="BootIsDegradation">true</Data></EventData>
        </Event>
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>101</EventID><TimeCreated SystemTime="2026-12-07T08:01:00.000000000Z" /></System>
          <EventData><Data Name="Name">Spotify.exe</Data><Data Name="FriendlyName">Spotify</Data><Data Name="Path">C:\Spotify\Spotify.exe</Data><Data Name="TotalTime">9000</Data><Data Name="DegradationTime">6500</Data></EventData>
        </Event>
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>101</EventID><TimeCreated SystemTime="2026-12-01T08:01:00.000000000Z" /></System>
          <EventData><Data Name="Name">Spotify.exe</Data><Data Name="FriendlyName">Spotify</Data><Data Name="TotalTime">4000</Data><Data Name="DegradationTime">2000</Data></EventData>
        </Event>
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>999</EventID><TimeCreated SystemTime="2026-12-01T08:01:00.000000000Z" /></System>
        </Event>
        """;

    [Fact]
    public void Parses_boots_and_apps_and_skips_unknown_events()
    {
        var r = BootAnalyzer.Parse(Fixture);
        var boot = Assert.Single(r.Boots);
        Assert.Equal(48210, boot.BootMs);
        Assert.Equal(31000, boot.MainPathMs);
        Assert.True(boot.IsDegradation);
        Assert.Equal(2, r.Apps.Count);
    }

    [Fact]
    public void Top_apps_keep_the_worst_measurement_per_app()
    {
        var top = BootAnalyzer.TopApps(BootAnalyzer.Parse(Fixture));
        var spotify = Assert.Single(top);
        Assert.Equal(6500, spotify.DegradationMs);
    }

    [Fact]
    public void Garbage_input_gives_an_empty_report()
    {
        var r = BootAnalyzer.Parse("<<not xml");
        Assert.Empty(r.Boots);
        Assert.Empty(r.Apps);
    }

    [Theory]
    [InlineData(500, "500 ms")]
    [InlineData(6500, "6.5 s")]
    public void Seconds_formats(long ms, string expected) => Assert.Equal(expected, BootAnalyzer.Seconds(ms));
}

public class WingetParseTests
{
    private const string Plain = "   - \r   \\ \r\nName                    Id                   Version   Available\r\n" +
        "--------------------------------------------------------------------------------\r\n" +
        "Claude Code             Anthropic.ClaudeCode 2.1.317   2.1.332\r\n" +
        "PowerShell 7.6.10.0-x64 Microsoft.PowerShell 7.6.10.0  7.7.0.0\r\n" +
        "2 upgrades available.\r\n";

    [Fact]
    public void Parses_rows_by_header_offsets_and_ignores_spinner_noise()
    {
        var p = WingetUpgrades.Parse(Plain);
        Assert.Equal(2, p.Count);
        Assert.Equal("Claude Code", p[0].Name);
        Assert.Equal("Anthropic.ClaudeCode", p[0].Id);
        Assert.Equal("2.1.317", p[0].Version);
        Assert.Equal("2.1.332", p[0].Available);
        Assert.Equal("PowerShell 7.6.10.0-x64", p[1].Name);
    }

    [Fact]
    public void Source_column_and_explicit_targeting_table_are_handled()
    {
        string text = "Name       Id            Version Available Source\n" +
                      "-------------------------------------------------\n" +
                      "Git        Git.Git       2.40    2.50      winget\n" +
                      "1 upgrades available.\n" +
                      "The following packages have an upgrade available, but require explicit targeting for upgrade:\n" +
                      "Name       Id            Version Available Source\n" +
                      "-------------------------------------------------\n" +
                      "Tool       Vendor.Tool   Unknown 1.0       winget\n";
        var p = WingetUpgrades.Parse(text);
        Assert.Equal(2, p.Count);
        Assert.Equal("winget", p[0].Source);
        Assert.False(p[0].NeedsExplicitTarget);
        Assert.True(p[1].NeedsExplicitTarget);
        Assert.Equal("Unknown", p[1].Version);
    }

    [Fact]
    public void Nothing_to_upgrade_gives_an_empty_list() =>
        Assert.Empty(WingetUpgrades.Parse("No installed package found matching input criteria.\n"));

    [Theory]
    [InlineData("Git.Git", true)]
    [InlineData("Microsoft.VisualStudioCode", true)]
    [InlineData("a b", false)]
    [InlineData("x; rm -rf", false)]
    [InlineData("--source", false)]
    [InlineData("", false)]
    public void Only_plain_package_ids_are_accepted(string id, bool ok) => Assert.Equal(ok, WingetUpgrades.IsSafeId(id));
}

public class DuplicateFinderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "windoctor-dup-" + Guid.NewGuid().ToString("N"));

    public DuplicateFinderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Write(string name, byte[] data, DateTime? when = null)
    {
        string p = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, data);
        if (when != null) File.SetLastWriteTimeUtc(p, when.Value);
        return p;
    }

    private static byte[] Bytes(byte fill, int len = 2048) => Enumerable.Repeat(fill, len).ToArray();

    [Fact]
    public void Identical_files_are_found_and_the_oldest_is_the_keeper()
    {
        var old = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var copy = Write(@"sub\b.bin", Bytes(1), new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var scan = DuplicateFinder.Find([_dir], minBytes: 1);
        var set = Assert.Single(scan.Sets);
        Assert.Equal(old, set.Keeper.Path);
        Assert.Equal(copy, set.Extras.Single().Path);
        Assert.Equal(2048, set.ReclaimableBytes);
    }

    [Fact]
    public void Program_and_package_folders_are_skipped()
    {
        Write(@"project\node_modules\x\a.bin", Bytes(1));
        Write(@"project\node_modules\y\a.bin", Bytes(1));
        Write(@"Docs\WindowsPowerShell\Modules\m1\a.bin", Bytes(1));
        Write(@"Docs\WindowsPowerShell\Modules\m2\a.bin", Bytes(1));
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Same_size_different_content_is_not_a_duplicate()
    {
        Write("a.bin", Bytes(1));
        Write("b.bin", Bytes(2));
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Same_start_different_end_is_not_a_duplicate()
    {
        var big1 = new byte[200_000]; var big2 = new byte[200_000];
        big2[^1] = 9; // identical first 64 KB, different tail
        Write("a.bin", big1); Write("b.bin", big2);
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Files_below_the_minimum_are_ignored()
    {
        Write("a.bin", Bytes(1)); Write("b.bin", Bytes(1));
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 10_000).Sets);
    }

    [Fact]
    public void Overlapping_roots_do_not_make_a_file_its_own_duplicate()
    {
        Write("a.bin", Bytes(1));
        Assert.Empty(DuplicateFinder.Find([_dir, _dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Selecting_every_copy_still_keeps_one()
    {
        var a = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Write("b.bin", Bytes(1), new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var set = DuplicateFinder.Find([_dir], minBytes: 1).Sets;
        var (allowed, notes) = DuplicateFinder.EnforceKeeper(set, [a, b]);
        Assert.Single(allowed);
        Assert.Equal(b, allowed[0]); // the oldest (keeper) stays
        Assert.NotEmpty(notes);
    }

    [Fact]
    public void Selecting_only_extras_is_allowed_as_is()
    {
        var a = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Write("b.bin", Bytes(1), new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var set = DuplicateFinder.Find([_dir], minBytes: 1).Sets;
        var (allowed, notes) = DuplicateFinder.EnforceKeeper(set, [b]);
        Assert.Equal([b], allowed);
        Assert.Empty(notes);
    }

    [Fact]
    public void A_keeper_that_vanished_is_never_assumed_to_exist()
    {
        var a = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Write("b.bin", Bytes(1), new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var set = DuplicateFinder.Find([_dir], minBytes: 1).Sets;
        File.Delete(a); // the copy that was meant to stay is gone
        var (allowed, _) = DuplicateFinder.EnforceKeeper(set, [b]);
        Assert.Empty(allowed);
    }

    [Fact]
    public void Cancellation_is_honoured()
    {
        Write("a.bin", Bytes(1));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => DuplicateFinder.Find([_dir], minBytes: 1, ct: cts.Token));
    }
}

public class BrowserCacheTests : IDisposable
{
    private readonly string _local = Path.Combine(Path.GetTempPath(), "windoctor-br-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_local, true); } catch { } }

    [Fact]
    public void Finds_chromium_profiles_and_only_cache_folders()
    {
        string profile = Path.Combine(_local, @"Google\Chrome\User Data\Profile 2");
        Directory.CreateDirectory(Path.Combine(profile, @"Cache\Cache_Data"));
        Directory.CreateDirectory(Path.Combine(profile, "Code Cache"));
        Directory.CreateDirectory(Path.Combine(profile, "Local Storage")); // must never be a target
        File.WriteAllText(Path.Combine(profile, "Cookies"), "x");
        string ext = Path.Combine(profile, @"Extensions\abcdef\1.0");
        Directory.CreateDirectory(ext);
        File.WriteAllText(Path.Combine(ext, "manifest.json"), "{\"name\":\"Cool Blocker\"}");

        var profiles = BrowserCaches.FindProfiles(_local, _local);
        var p = Assert.Single(profiles);
        Assert.Equal("Google Chrome", p.Browser);
        Assert.Equal(2, p.CacheRoots.Count);
        Assert.DoesNotContain(p.CacheRoots, r => r.Contains("Local Storage"));
        Assert.DoesNotContain(p.CacheRoots, r => r.EndsWith("Cache_Data")); // nested folder is not counted twice
        Assert.Equal(["Cool Blocker"], p.Extensions);

        var target = Assert.Single(BrowserCaches.Targets(profiles));
        Assert.Contains("chrome", target.BlockingProcesses!);
    }

    [Fact]
    public void No_browsers_gives_no_targets() => Assert.Empty(BrowserCaches.Targets(BrowserCaches.FindProfiles(_local, _local)));
}

public class ScanSummaryTests
{
    private static CheckResult R(Severity s, string t = "T") => new("x", t, s, "s");

    [Fact]
    public void Clean_scan_stays_quiet() => Assert.False(ScanSummary.Build([R(Severity.Ok), R(Severity.Skipped)]).ShouldNotify);

    [Fact]
    public void Problems_notify_and_name_the_worst()
    {
        var s = ScanSummary.Build([R(Severity.Warn, "Updates"), R(Severity.Critical, "Disk health")]);
        Assert.True(s.ShouldNotify);
        Assert.Equal(Severity.Critical, s.Level);
        Assert.Contains("Disk health", s.Message);
    }
}

public class ReportHeadlineTests
{
    [Fact]
    public void Html_report_includes_the_headline_and_encodes_it()
    {
        var html = ReportWriter.ToHtml([], DateTime.Now, "PC", "Windows", new ReportWriter.Headline(92, "Healthy <b>", "All good.", 2048));
        Assert.Contains("92 / 100", html);
        Assert.Contains("Healthy &lt;b&gt;", html);
        Assert.Contains("2 KB", html);
    }

    [Fact]
    public void Html_report_without_headline_still_works() =>
        Assert.Contains("WinDoctor report", ReportWriter.ToHtml([], DateTime.Now, "PC", "Windows"));
}
