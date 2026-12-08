using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using Xunit;

namespace WinDoctor.Core.Tests;

public class LargeOldTests
{
    [Fact]
    public void Finds_large_old_files_only()
    {
        using var d = new TempDir();
        var old = DateTime.UtcNow.AddDays(-400);
        d.File("big-old.bin", 2000, old); d.File("big-new.bin", 2000); d.File("small-old.bin", 10, old);
        var r = LargeOldFiles.Scan([d.Path], minBytes: 1000, minAgeDays: 180);
        Assert.Equal("big-old.bin", r.Single().Name);
    }
}

