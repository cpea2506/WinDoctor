using Microsoft.UI.Xaml;
using WinDoctor.Core.Startup;

namespace WinDoctor.App.ViewModels;

public sealed class StartupRow(StartupItem item)
{
    public StartupItem Item { get; } = item;
    public string Name => Item.Name;
    public string Command => Item.Command;
    /// <summary>The program this entry starts, for Open location and Properties.</summary>
    public string PathForMenu { get; } = ResolveExe(item.Command);
    public bool HasMenuPath => File.Exists(PathForMenu);
    private static string ResolveExe(string command) =>
        StartupScanner.ParseExecutable(command) is { } exe ? Environment.ExpandEnvironmentVariables(exe) : "";

    public bool Enabled { get; set; } = item.Enabled;
    public bool CanToggle => Item.CanToggle;
    public Visibility CanRemove => Item.CanRemove ? Visibility.Visible : Visibility.Collapsed;
    public string ScopeText => Item.Scope == StartupScope.User ? "You" : Strings.Get("S_ce832d9b31", "All users");
    public string Note => Item.ProgramMissing ? Strings.Get("S_d00252f96b", "Program not found") : "";
    public string ToggleTip => Item.CanToggle ? Strings.Get("S_ee4e7bfb0e", "Start with Windows") : Strings.Get("S_926869ed3e", "Change this in Task Manager as administrator");
}
