using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace WinDoctor.Core.Platform;

/// <summary>
/// Runs one admin action behind a UAC prompt. The app itself never runs elevated.
/// </summary>
public static class Elevation
{
    private const int ErrorCancelled = 1223;

    public enum Result { Completed, Declined, Failed }

    public static async Task<Result> RunPowerShellAsync(string script, CancellationToken ct = default) =>
        (await RunPowerShellWithExitCodeAsync(script, ct).ConfigureAwait(false)).Result;

    public static async Task<(Result Result, int ExitCode)> RunPowerShellWithExitCodeAsync(string script, CancellationToken ct = default)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var psi = new ProcessStartInfo("powershell.exe",
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}")
        {
            Verb = "runas",
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        try
        {
            using var p = Process.Start(psi);

            if (p is null)
            {
                return (Result.Failed, -1);
            }

            await p.WaitForExitAsync(ct).ConfigureAwait(false);

            return (Result.Completed, p.ExitCode);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == ErrorCancelled)
        {
            return (Result.Declined, -1);
        }
        catch
        {
            return (Result.Failed, -1);
        }
    }

    /// <summary>
    /// Single-quoted PowerShell literal.
    /// </summary>
    public static string Quote(string s) => "'" + s.Replace("'", "''") + "'";
}
