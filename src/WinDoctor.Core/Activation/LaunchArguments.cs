namespace WinDoctor.Core.Activation;

public enum LaunchAction { None, Scan, Clean, Settings }

/// <summary>
/// What a launch or activation asks for: from the command line, a jump list task or a toast button.
/// </summary>
public sealed record LaunchRequest(LaunchAction Action, bool Background)
{
    public static readonly LaunchRequest Default = new(LaunchAction.None, false);
}

public static class LaunchArguments
{
    public const string Scan = "--scan", Clean = "--clean", Settings = "--settings", Background = "--background";

    /// <summary>
    /// Parses a command line or toast argument string. Unknown words are ignored, so a bad argument can never do more than open the app.
    /// </summary>
    public static LaunchRequest Parse(string? args)
    {
        if (string.IsNullOrWhiteSpace(args))
        {
            return LaunchRequest.Default;
        }

        var action = LaunchAction.None; var background = false;

        foreach (var raw in args.Split([' ', ';', '&'], StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.Trim().ToLowerInvariant())
            {
                case Scan: action = LaunchAction.Scan; break;
                case Clean: action = LaunchAction.Clean; break;
                case Settings: action = LaunchAction.Settings; break;
                case Background: background = true; break;
            }
        }

        return new LaunchRequest(action, background);
    }

    /// <summary>
    /// The command stored for "start at sign-in": quoted path, started hidden.
    /// </summary>
    public static string SignInCommand(string exePath) => $"\"{exePath}\" {Background}";
}
