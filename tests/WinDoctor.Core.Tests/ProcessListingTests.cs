using WinDoctor.Core.Processes;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ProcessListingTests
{
    private static readonly ProcessInfo[] Sample =
    [
        new(10, "chrome", 5.0, 900, 100, 10, @"C:\Apps\chrome.exe"),
        new(20, "Code", 30.0, 500, 300, 20, @"C:\Apps\Code.exe"),
        new(30, "alpha", 30.0, 700, 50, 5, null),
    ];

    [Theory]
    [InlineData("", true)]
    [InlineData("CHR", true)]
    [InlineData("10", true)]
    [InlineData("1", false)]
    [InlineData("apps", true)]
    [InlineData("zzz", false)]
    public void Search_matches_name_path_or_exact_pid(string query, bool expected) =>
        Assert.Equal(expected, ProcessListing.Matches(Sample[0], query));

    [Fact]
    public void A_process_without_a_path_still_matches_by_name() => Assert.True(ProcessListing.Matches(Sample[2], "alp"));

    [Fact]
    public void Cpu_sort_breaks_ties_by_memory() =>
        Assert.Equal([30, 20, 10], ProcessListing.Sort(Sample, ProcessSortKey.Cpu).Select(p => p.Id).ToArray());

    [Fact]
    public void Name_sort_ignores_case() =>
        Assert.Equal([30, 10, 20], ProcessListing.Sort(Sample, ProcessSortKey.Name).Select(p => p.Id).ToArray());

    [Fact]
    public void Memory_and_handles_sort_descending()
    {
        Assert.Equal([10, 30, 20], ProcessListing.Sort(Sample, ProcessSortKey.Memory).Select(p => p.Id).ToArray());
        Assert.Equal([20, 10, 30], ProcessListing.Sort(Sample, ProcessSortKey.Handles).Select(p => p.Id).ToArray());
    }

    [Fact]
    public void Filter_applies_search_then_sort() =>
        Assert.Equal([20], ProcessListing.Filter(Sample, "code", ProcessSortKey.Cpu).Select(p => p.Id).ToArray());
}
