namespace WinDoctor.Core.Activation;

/// <summary>
/// The action a launch request asks the app to perform.
/// </summary>
public enum LaunchAction
{
    /// <summary>
    /// Only open the app.
    /// </summary>
    None,

    /// <summary>
    /// Run a scan.
    /// </summary>
    Scan,

    /// <summary>
    /// Start a clean.
    /// </summary>
    Clean,

    /// <summary>
    /// Open the settings page.
    /// </summary>
    Settings,
}

/// <summary>
/// What a launch or activation asks for: from the command line, a jump list task or a toast button.
/// </summary>
public sealed record LaunchRequest(LaunchAction Action, bool Background)
{
    /// <summary>
    /// Gets the request used when the app is launched with no arguments.
    /// </summary>
    public static readonly LaunchRequest Default = new(LaunchAction.None, false);
}

/// <summary>
/// Parses and names the command-line arguments the app accepts.
/// </summary>
public static class LaunchArguments
{
    /// <summary>
    /// The command-line switches that select a launch action or background start.
    /// </summary>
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
