using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Formatting;
using Xunit;

namespace WinDoctor.Core.Tests;

public class FormattingTests
{
    [Theory]
    [InlineData(10, RelativeUnit.JustNow, 0)]
    [InlineData(90, RelativeUnit.Minutes, 1)]
    [InlineData(3 * 3600 + 5, RelativeUnit.Hours, 3)]
    [InlineData(2 * 86400 + 5, RelativeUnit.Days, 2)]
    public void Ago_picks_the_largest_whole_unit(int seconds, RelativeUnit unit, int count) =>
        Assert.Equal(new RelativeAmount(unit, count), RelativeTime.Ago(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Uptime_shows_days_and_hours_from_one_day_up()
    {
        Assert.Equal((1, 3, 0), RelativeTime.Uptime(TimeSpan.FromHours(27)));
        Assert.Equal((0, 5, 14), RelativeTime.Uptime(new TimeSpan(5, 14, 0)));
    }

    [Fact]
    public void Memory_uses_gigabytes_from_one_gigabyte_and_megabytes_below()
    {
        Assert.Equal("512 MB", FileSize.Memory(512L << 20));
        Assert.Equal(FileSize.Gigabytes(3L << 30), FileSize.Memory(3L << 30));
        Assert.EndsWith(" GB", FileSize.Gigabytes(1L << 30));
    }
}
