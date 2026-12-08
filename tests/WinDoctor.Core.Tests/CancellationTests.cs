using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Network;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class CancellationTests
{
    [Fact]
    public async Task Recycling_stops_when_the_token_is_already_cancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Cleaner.RecycleAsync([(Path.Combine(Path.GetTempPath(), "windoctor-never-exists"), 1)], _ => null, cts.Token));
    }

    [Fact]
    public async Task Recycling_rejects_null_arguments()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => Cleaner.RecycleAsync(null!, _ => null));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Cleaner.RecycleAsync([], (Func<string, string?>)null!));
    }

    [Fact]
    public void Slow_external_tools_have_a_time_limit()
    {
        Assert.True(WingetUpgrades.ListTimeout > TimeSpan.Zero);
        Assert.True(NetworkInfo.WifiTimeout > TimeSpan.Zero);
    }
}
