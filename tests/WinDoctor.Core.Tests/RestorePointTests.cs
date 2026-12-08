using WinDoctor.Core.Audit;
using WinDoctor.Core.Models;
using WinDoctor.Core.Restore;
using Xunit;

namespace WinDoctor.Core.Tests;

public class RestorePointTests
{
    [Fact]
    public void Parses_an_array_newest_first()
    {
        var json = """
            [{"Sequence":3,"Description":"Old","Type":"MODIFY_SETTINGS","Created":"2026-11-01T10:00:00.0000000+00:00"},
             {"Sequence":4,"Description":"New","Type":"APPLICATION_INSTALL","Created":"2026-12-01T10:00:00.0000000+00:00"}]
            """;
        var p = RestorePoints.ParseJson(json);
        Assert.Equal(2, p.Count);
        Assert.Equal("New", p[0].Description);
        Assert.Equal("App install", p[0].Type);
    }

    [Fact]
    public void A_single_object_and_bom_are_handled() =>
        Assert.Single(RestorePoints.ParseJson("\uFEFF{\"Sequence\":1,\"Description\":\"x\",\"Type\":\"\",\"Created\":\"2026-12-01T10:00:00\"}"));

    [Fact]
    public void Empty_or_garbage_means_no_points()
    {
        Assert.Empty(RestorePoints.ParseJson(""));
        Assert.Empty(RestorePoints.ParseJson("nope"));
    }

    [Theory]
    [InlineData("WinDoctor 2026-12-08 22:00", true)]
    [InlineData("x'; calc; '", false)]
    [InlineData("", false)]
    public void Descriptions_are_plain_text_only(string d, bool ok) => Assert.Equal(ok, RestorePointDescription.TryCreate(d, out _));
}
