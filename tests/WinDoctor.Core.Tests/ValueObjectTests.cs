using WinDoctor.Core.Models;
using WinDoctor.Core.Restore;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ValueObjectTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(100)]
    public void Percent_accepts_zero_to_one_hundred(int value) => Assert.Equal(value, new Percent(value).Value);

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Percent_rejects_values_out_of_range(int value) => Assert.Throws<ArgumentOutOfRangeException>(() => new Percent(value));

    [Theory]
    [InlineData(-40, 0)]
    [InlineData(140, 100)]
    [InlineData(73, 73)]
    public void Percent_clamp_pulls_values_into_range(int value, int expected) => Assert.Equal(expected, Percent.Clamp(value).Value);

    [Fact]
    public void Percent_values_with_the_same_number_are_equal() => Assert.Equal(new Percent(7), new Percent(7));

    [Fact]
    public void Package_id_keeps_its_text_and_equality()
    {
        var id = new WingetPackageId("Git.Git");

        Assert.Equal("Git.Git", id.Value);
        Assert.Equal(id, new WingetPackageId("Git.Git"));
        Assert.Equal("Git.Git", id.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("--source")]
    [InlineData("x; calc")]
    public void Package_id_rejects_unsafe_text(string text)
    {
        Assert.Throws<ArgumentException>(() => new WingetPackageId(text));
        Assert.False(WingetPackageId.TryCreate(text, out var id));
        Assert.Equal(default, id);
    }

    [Fact]
    public void Package_id_rejects_null() => Assert.Throws<ArgumentNullException>(() => new WingetPackageId(null!));

    [Fact]
    public void Restore_description_allows_plain_text_only()
    {
        Assert.True(RestorePointDescription.TryCreate("WinDoctor 2026-12-08 22:00", out var ok));
        Assert.Equal("WinDoctor 2026-12-08 22:00", ok.Value);
        Assert.False(RestorePointDescription.TryCreate("x'; calc; '", out _));
        Assert.False(RestorePointDescription.TryCreate(new string('a', RestorePointDescription.MaxLength + 1), out _));
    }
}
