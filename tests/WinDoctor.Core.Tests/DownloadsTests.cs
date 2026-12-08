using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using Xunit;

namespace WinDoctor.Core.Tests;

public class DownloadsTests
{
    [Theory]
    [InlineData("setup.exe", DownloadKind.Installer)]
    [InlineData("pkg.MSIX", DownloadKind.Installer)]
    [InlineData("a.zip", DownloadKind.Archive)]
    [InlineData("notes.pdf", DownloadKind.Other)]
    public void Classify(string name, DownloadKind kind) => Assert.Equal(kind, DownloadsAudit.Classify(name));

    [Fact]
    public void Stale_after_90_days()
    {
        var now = DateTime.UtcNow;
        Assert.True(DownloadsAudit.IsStale(now.AddDays(-91), now));
        Assert.False(DownloadsAudit.IsStale(now.AddDays(-10), now));
    }

    [Fact]
    public void Scan_returns_only_old_finished_items()
    {
        using var d = new TempDir();
        var old = DateTime.UtcNow.AddDays(-200);
        d.File("old.exe", 20, old); d.File("new.exe", 20); d.File("old.crdownload", 20, old);
        var items = DownloadsAudit.Scan(d.Path);
        Assert.Equal("old.exe", items.Single().Name);
        Assert.Equal(DownloadKind.Installer, items[0].Kind);
    }
}

