using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Maintenance;

/// <summary>
/// One repair or reset task.
/// </summary>
/// <param name="Id">A stable identifier.</param>
/// <param name="Title">The short name shown to the user.</param>
/// <param name="Description">What the task does and its side effects.</param>
/// <param name="Duration">A rough estimate of how long it takes.</param>
/// <param name="Script">The elevated PowerShell script that does the work.</param>
/// <param name="NeedsRestart">Whether Windows must restart for the change to take effect.</param>
public sealed record MaintenanceAction(string Id, string Title, string Description, string Duration, string Script, bool NeedsRestart);

/// <summary>
/// Repair and reset tasks. Each runs behind its own UAC prompt; the exit code decides success.
/// </summary>
public static class MaintenanceActions
{
    /// <summary>
    /// Every maintenance task the app offers.
    /// </summary>
    public static IReadOnlyList<MaintenanceAction> All { get; } =
    [
        new("sfc", "Check system files",
            "Runs System File Checker and repairs damaged Windows files.",
            "5 to 15 minutes", "sfc /scannow; exit $LASTEXITCODE", false),
        new("dism-restore", "Repair Windows image",
            "Runs DISM RestoreHealth to fix the component store. Needs internet access.",
            "10 to 30 minutes", "DISM /Online /Cleanup-Image /RestoreHealth; exit $LASTEXITCODE", false),
        new("dism-cleanup", "Clean up old update files",
            "Removes superseded components from the WinSxS folder. Installed updates can no longer be uninstalled.",
            "5 to 20 minutes", "DISM /Online /Cleanup-Image /StartComponentCleanup; exit $LASTEXITCODE", false),
        new("search", "Rebuild search index",
            "Deletes the search index so Windows builds a fresh one. Search results are limited for a while.",
            "A few seconds, then indexes in the background",
            "$ErrorActionPreference='Stop'; Stop-Service WSearch -Force; " +
            "Remove-Item \"$env:ProgramData\\Microsoft\\Search\\Data\\Applications\\Windows\\Windows.edb\" -Force; " +
            "Start-Service WSearch", false),
        new("defender-scan", "Run a Defender quick scan",
            "Starts a Microsoft Defender quick scan. Results appear in Windows Security.",
            "1 to 10 minutes", "$ErrorActionPreference='Stop'; Start-MpScan -ScanType QuickScan", false),
        new("dns", "Flush DNS cache",
            "Clears cached website addresses. Helps when a site will not load after a network change.",
            "Seconds", "ipconfig /flushdns; exit $LASTEXITCODE", false),
        new("winsock", "Reset network stack",
            "Resets Winsock to defaults. Fixes odd connection problems. VPN and proxy apps may need re-setup.",
            "Seconds", "netsh winsock reset; exit $LASTEXITCODE", true),
        new("wu-reset", "Reset Windows Update",
            "Stops update services and renames the update cache so Windows rebuilds it. Fixes stuck updates.",
            "1 to 2 minutes",
            "$ErrorActionPreference='Stop'; $s='wuauserv','bits','cryptsvc','msiserver'; " +
            "$s | ForEach-Object { Stop-Service $_ -Force }; $t=Get-Date -Format yyyyMMddHHmmss; " +
            "Rename-Item \"$env:SystemRoot\\SoftwareDistribution\" \"SoftwareDistribution.$t.bak\"; " +
            "Rename-Item \"$env:SystemRoot\\System32\\catroot2\" \"catroot2.$t.bak\"; " +
            "$s | ForEach-Object { Start-Service $_ }", false),
    ];

    /// <summary>
    /// Runs a task behind a UAC prompt and reports how it ended.
    /// </summary>
    public static async Task<MaintenanceResult> RunAsync(MaintenanceAction a, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(a);

        var (result, code) = await Elevation.RunPowerShellWithExitCodeAsync(a.Script, ct).ConfigureAwait(false);

        return result switch
        {
            Elevation.Result.Declined => MaintenanceResult.Declined(),
            Elevation.Result.Failed => MaintenanceResult.CouldNotStart(),
            _ when code == 0 => MaintenanceResult.Succeeded(a.NeedsRestart),
            _ => MaintenanceResult.FinishedWithErrors(code),
        };
    }
}
