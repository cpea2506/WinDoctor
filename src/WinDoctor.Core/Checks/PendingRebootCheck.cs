using Microsoft.Win32;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Detects a restart that Windows is waiting for (the counterpart of "pending removals").
/// </summary>
public sealed class PendingRebootCheck : IDoctorCheck
{
    /// <inheritdoc/>
    public string Id => "pending-reboot";

    /// <inheritdoc/>
    public string Title => "Pending restart";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var reasons = new List<string>();
            if (KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
            {
                reasons.Add("Component servicing");
            }

            if (KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
            {
                reasons.Add("Windows Update");
            }

            using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager"))
            {
                if (k?.GetValue("PendingFileRenameOperations") is string[] { Length: > 0 })
                {
                    reasons.Add("Pending file operations");
                }
            }
            return Evaluate(reasons);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read restart state.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Judges the check from the reasons a restart is pending, if any.
    /// </summary>
    public CheckResult Evaluate(IReadOnlyList<string> reasons) =>
        reasons.Count == 0
            ? new CheckResult(Id, Title, Severity.Ok, "No restart is pending.")
            : new CheckResult(Id, Title, Severity.Warn,
                $"A restart is pending ({string.Join(", ", reasons)}).",
                string.Join(Environment.NewLine, reasons),
                "Restart your PC (use Restart, not Shut down, so Fast Startup does not skip it).");

    private static bool KeyExists(string path)
    {
        using var k = Registry.LocalMachine.OpenSubKey(path);
        return k is not null;
    }
}
