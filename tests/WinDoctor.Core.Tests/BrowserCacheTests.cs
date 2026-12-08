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

