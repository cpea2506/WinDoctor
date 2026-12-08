using WinDoctor.Core.Startup;

namespace WinDoctor.Features.Startup;

/// <summary>
/// Wraps a startup item for display.
/// </summary>
/// <param name="item">The startup item to wrap.</param>
public sealed class StartupRow(StartupItem item)
{
    /// <summary>
    /// Gets the wrapped startup item.
    /// </summary>
    public StartupItem Item { get; } = item;

    /// <summary>
    /// Gets the item name.
    /// </summary>
    public string Name => Item.Name;

    /// <summary>
    /// Gets the command the item runs.
    /// </summary>
    public string Command => Item.Command;

    /// <summary>
    /// The program this entry starts, for Open location and Properties.
    /// </summary>
    public string PathForMenu { get; } = ResolveExe(item.Command);

    /// <summary>
    /// Gets whether the item has a file that can show a shell menu.
    /// </summary>
    public bool HasMenuPath => File.Exists(PathForMenu);
    private static string ResolveExe(string command) =>
        StartupScanner.ParseExecutable(command) is { } exe ? Environment.ExpandEnvironmentVariables(exe) : "";

    /// <summary>
    /// Gets or sets whether the item is enabled.
    /// </summary>
    public bool Enabled { get; set; } = item.Enabled;

    /// <summary>
    /// Gets whether the item can be turned on or off.
    /// </summary>
    public bool CanToggle => Item.CanToggle;

    /// <summary>
    /// Gets whether the item can be removed.
    /// </summary>
    public bool CanRemove => Item.CanRemove;

    /// <summary>
    /// Gets the scope of the item as display text.
    /// </summary>
    public string ScopeText => Item.Scope == StartupScope.User ? "You" : Strings.Get("S_ce832d9b31", "All users");

    /// <summary>
    /// Gets a note about the item, such as a missing program.
    /// </summary>
    public string Note => Item.ProgramMissing ? Strings.Get("S_d00252f96b", "Program not found") : "";

    /// <summary>
    /// Gets the tooltip for the toggle.
    /// </summary>
    public string ToggleTip => Item.CanToggle ? Strings.Get("S_ee4e7bfb0e", "Start with Windows") : Strings.Get("S_926869ed3e", "Change this in Task Manager as administrator");
}
