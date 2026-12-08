using WinDoctor.Core.Apps;
using WinDoctor.Core.Audit;
using WinDoctor.Core.Boot;
using WinDoctor.Core.Crashes;
using WinDoctor.Core.Network;
using WinDoctor.Core.Processes;
using WinDoctor.Core.Restore;
using WinDoctor.Core.Search;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class NullGuardTests
{
    [Fact]
    public void Parsers_reject_null_input()
    {
        Assert.Throws<ArgumentNullException>(() => WingetUpgrades.Parse(null!));
        Assert.Throws<ArgumentNullException>(() => BootAnalyzer.Parse(null!));
        Assert.Throws<ArgumentNullException>(() => SystemAuditReader.ParseTasks(null!));
        Assert.Throws<ArgumentNullException>(() => NetworkInfo.ParseWifi(null!));
        Assert.Throws<ArgumentNullException>(() => RestorePoints.ParseJson(null!));
    }

    [Fact]
    public void Analyzers_reject_null_collections()
    {
        Assert.Throws<ArgumentNullException>(() => CrashAnalyzer.Group(null!, DateTime.UtcNow));
        Assert.Throws<ArgumentNullException>(() => AuditRules.Rank(null!, DateTime.UtcNow));
        Assert.Throws<ArgumentNullException>(() => InstalledApps.Filter(null!, ""));
        Assert.Throws<ArgumentNullException>(() => ProcessListing.Filter(null!, "", ProcessSortKey.Cpu));
    }

    [Fact]
    public void Search_rejects_a_null_query() => Assert.Throws<ArgumentNullException>(() => CommandSearch.Score(null!, "Title"));
}
