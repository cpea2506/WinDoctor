using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Settings;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class UpdateTests
{
    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.0", "1.0")]
    [InlineData("v2.0.0-beta.1", "2.0.0")]
    public void Parse_version(string tag, string expected) => Assert.Equal(Version.Parse(expected), UpdateChecker.ParseVersion(tag));

    [Theory]
    [InlineData("latest")]
    [InlineData("")]
    [InlineData(null)]
    public void Bad_tags_are_null(string? tag) => Assert.Null(UpdateChecker.ParseVersion(tag));

    [Fact]
    public void Newer_comparison_ignores_missing_parts()
    {
        Assert.True(UpdateChecker.IsNewer(new Version(0, 2, 0), new Version(0, 1, 0, 0)));
        Assert.False(UpdateChecker.IsNewer(new Version(0, 1, 0), new Version(0, 1, 0, 0)));
        Assert.False(UpdateChecker.IsNewer(new Version(0, 1), new Version(0, 1, 0, 0)));
    }

    private static string Json(string tag, string url, bool draft = false, bool pre = false) =>
        $$"""{"tag_name":"{{tag}}","html_url":"{{url}}","draft":{{draft.ToString().ToLower()}},"prerelease":{{pre.ToString().ToLower()}},"body":"notes"}""";

    [Fact]
    public void Parses_a_good_release()
    {
        var r = UpdateChecker.ParseLatest(Json("v0.3.0", $"https://github.com/{UpdateChecker.Repo}/releases/tag/v0.3.0"));
        Assert.NotNull(r); Assert.Equal(new Version(0, 3, 0), r!.Version); Assert.Equal("notes", r.Notes);
    }

    [Fact]
    public void Rejects_draft_prerelease_foreign_url_and_garbage()
    {
        string ok = $"https://github.com/{UpdateChecker.Repo}/releases/tag/v1";
        Assert.Null(UpdateChecker.ParseLatest(Json("v1.0.0", ok, draft: true)));
        Assert.Null(UpdateChecker.ParseLatest(Json("v1.0.0", ok, pre: true)));
        Assert.Null(UpdateChecker.ParseLatest(Json("v1.0.0", "https://evil.example/x")));
        Assert.Null(UpdateChecker.ParseLatest("not json"));
        Assert.Null(UpdateChecker.ParseLatest("{}"));
    }
}

