using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

public class WindowPlacementTests
{
    private static readonly WorkArea Main = new(0, 0, 1920, 1040);
    private static readonly WorkArea Second = new(1920, 0, 1920, 1040);

    [Fact]
    public void Visible_bounds_are_kept() =>
        Assert.Equal(new WindowBounds(100, 100, 1000, 700, false), WindowPlacement.Fit(new WindowBounds(100, 100, 1000, 700, false), [Main]));

    [Fact]
    public void A_window_on_a_missing_monitor_is_not_restored() =>
        Assert.Null(WindowPlacement.Fit(new WindowBounds(2500, 100, 1000, 700, false), [Main]));

    [Fact]
    public void A_window_hanging_off_the_edge_is_pulled_back()
    {
        var r = WindowPlacement.Fit(new WindowBounds(1500, 800, 1000, 700, false), [Main])!;
        Assert.Equal(920, r.X);
        Assert.Equal(340, r.Y);
    }

    [Fact]
    public void An_oversized_window_is_shrunk_to_the_monitor()
    {
        var r = WindowPlacement.Fit(new WindowBounds(0, 0, 5000, 3000, false), [Main])!;
        Assert.Equal(1920, r.Width);
        Assert.Equal(1040, r.Height);
    }

    [Fact]
    public void The_monitor_with_the_most_overlap_wins()
    {
        var r = WindowPlacement.Fit(new WindowBounds(1800, 100, 1000, 700, false), [Main, Second])!;
        Assert.True(r.X >= 1920);
    }

    [Fact]
    public void Nothing_saved_or_tiny_bounds_give_null()
    {
        Assert.Null(WindowPlacement.Fit(null, [Main]));
        Assert.Null(WindowPlacement.Fit(new WindowBounds(0, 0, 100, 100, false), [Main]));
    }
}

