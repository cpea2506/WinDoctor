using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Maintenance;

public sealed record MaintenanceAction(string Id, string Title, string Description, string Duration, string Script, bool NeedsRestart);

/// <summary>
/// Repair and reset tasks. Each runs behind its own UAC prompt; the exit code decides success.
/// </summary>
public static class MaintenanceActions
{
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

    public static async Task<(bool Success, string Message)> RunAsync(MaintenanceAction a, CancellationToken ct = default)
    {
        var (result, code) = await Elevation.RunPowerShellWithExitCodeAsync(a.Script, ct);

        return result switch
        {
            Elevation.Result.Declined => (false, "Administrator approval was declined. Nothing was changed."),
            Elevation.Result.Failed => (false, "Could not start the task."),
            _ when code == 0 => (true, a.NeedsRestart ? "Done. Restart your PC to finish." : "Done."),
            _ => (false, $"Finished with errors (exit code {code})."),
        };
    }
}
