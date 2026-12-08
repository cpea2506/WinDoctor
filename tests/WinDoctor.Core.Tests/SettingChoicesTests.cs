using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

public class SettingChoicesTests
{
    [Theory]
    [InlineData("System", 0)]
    [InlineData("Light", 1)]
    [InlineData("Dark", 2)]
    [InlineData("nonsense", 0)]
    [InlineData(null, 0)]
    public void Theme_round_trips_through_its_position(string? saved, int index)
    {
        Assert.Equal(index, SettingChoices.IndexOf(SettingChoices.Themes, saved));

        if (saved is not null && index > 0)
        {
            Assert.Equal(saved, SettingChoices.At(SettingChoices.Themes, index));
        }
    }

    [Theory]
    [InlineData(-1, "Off")]
    [InlineData(1, "Daily")]
    [InlineData(2, "Weekly")]
    [InlineData(9, "Off")]
    public void Schedule_position_maps_to_a_value_and_bad_positions_fall_back(int index, string expected) =>
        Assert.Equal(expected, SettingChoices.At(SettingChoices.Schedules, index));
}
