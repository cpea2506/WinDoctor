using WinDoctor.Core.Activation;
using Xunit;

namespace WinDoctor.Core.Tests;

public class LaunchArgumentTests
{
    [Theory]
    [InlineData(null, LaunchAction.None, false)]
    [InlineData("", LaunchAction.None, false)]
    [InlineData("--scan", LaunchAction.Scan, false)]
    [InlineData("--CLEAN", LaunchAction.Clean, false)]
    [InlineData("--background", LaunchAction.None, true)]
    [InlineData("--background --scan", LaunchAction.Scan, true)]
    [InlineData("action=scan;--settings", LaunchAction.Settings, false)]
    [InlineData("--format C: --nonsense", LaunchAction.None, false)]
    public void Parses_known_words_and_ignores_the_rest(string? args, LaunchAction action, bool bg)
    {
        var r = LaunchArguments.Parse(args);
        Assert.Equal(action, r.Action);
        Assert.Equal(bg, r.Background);
    }

    [Fact]
    public void Sign_in_command_is_quoted_and_hidden() =>
        Assert.Equal("\"C:\\Program Files\\WinDoctor\\WinDoctor.App.exe\" --background", LaunchArguments.SignInCommand(@"C:\Program Files\WinDoctor\WinDoctor.App.exe"));
}

