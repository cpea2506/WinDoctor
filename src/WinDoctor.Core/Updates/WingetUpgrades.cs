using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace WinDoctor.Core.Updates;

/// <summary>
/// A package with an upgrade available through winget.
/// </summary>
/// <param name="Name">The display name.</param>
/// <param name="Id">The winget package id.</param>
/// <param name="Version">The installed version.</param>
/// <param name="Available">The version available to install.</param>
/// <param name="Source">The winget source the package comes from.</param>
/// <param name="NeedsExplicitTarget">Whether the upgrade must name the package explicitly.</param>
public sealed record WingetPackage(string Name, WingetPackageId Id, string Version, string Available, string Source, bool NeedsExplicitTarget);

/// <summary>
/// Whether winget could be run and listed packages.
/// </summary>
public enum WingetStatus
{
    /// <summary>
    /// The list was read.
    /// </summary>
    Ok,

    /// <summary>
    /// Winget is not installed.
    /// </summary>
    NotInstalled,

    /// <summary>
    /// Winget ran but the list could not be read.
    /// </summary>
    Failed,
}

/// <summary>
/// The outcome of asking winget what can be updated. Made only through the factory methods, so a result always matches its status.
/// </summary>
public sealed record WingetListResult
{
    private WingetListResult(WingetStatus status, IReadOnlyList<WingetPackage> packages, string message)
    {
        Status = status;
        Packages = packages;
        Message = message;
    }

    /// <summary>
    /// Whether the list was read.
    /// </summary>
    public WingetStatus Status { get; }

    /// <summary>
    /// The packages with upgrades available.
    /// </summary>
    public IReadOnlyList<WingetPackage> Packages { get; }

    /// <summary>
    /// Why listing failed; empty when it worked.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Whether the list was read successfully.
    /// </summary>
    public bool IsSuccess => Status == WingetStatus.Ok;

    /// <summary>
    /// Creates a successful result holding the packages.
    /// </summary>
    public static WingetListResult Listed(IReadOnlyList<WingetPackage> packages) => new(WingetStatus.Ok, packages, "");

    /// <summary>
    /// Creates a result for when winget is not installed.
    /// </summary>
    public static WingetListResult NotInstalled() =>
        new(WingetStatus.NotInstalled, [], "The Windows Package Manager (winget) is not available on this PC.");

    /// <summary>
    /// Creates a failed result with a message.
    /// </summary>
    public static WingetListResult Failed(string message) => new(WingetStatus.Failed, [], message);
}

/// <summary>
/// Lists and installs app updates through the Windows Package Manager. Nothing runs until the user picks packages and confirms.
/// </summary>
public static partial class WingetUpgrades
{
    /// <summary>
    /// Parses the table printed by "winget upgrade". Columns are found from the header's offsets, spinner noise and
    /// progress characters are ignored, and the second table (packages needing explicit targeting) is flagged.
    /// </summary>
    public static IReadOnlyList<WingetPackage> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var result = new List<WingetPackage>();
        int[]? cols = null;
        bool explicitTable = false, seenFirst = false;

        foreach (var raw in output.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Contains('\r') ? raw[(raw.LastIndexOf('\r') + 1)..] : raw;
            line = line.TrimEnd();
            if (line.Trim().Length <= 1)
            {
                continue; // spinner frames and blanks
            }

            if (cols is null || IsHeader(line))
            {
                if (IsHeader(line))
                {
                    if (seenFirst)
                    {
                        explicitTable = true;
                    }

                    seenFirst = true;
                    cols = new[] { Col(line, "Name"), Col(line, "Id"), Col(line, "Version"), Col(line, "Available"), Col(line, "Source") };
                    continue;
                }
                continue;
            }

            if (line.StartsWith("---", StringComparison.Ordinal))
            {
                continue;
            }

            if (line.Contains("upgrades available", StringComparison.OrdinalIgnoreCase)
                || line.Contains("upgrade available", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("The following packages", StringComparison.OrdinalIgnoreCase)
                || line.Length <= cols[1])
            {
                continue;
            }

            string Cell(int i)
            {
                var start = cols[i];
                if (start < 0 || start >= line.Length)
                {
                    return "";
                }

                var end = i + 1 < cols.Length && cols[i + 1] >= 0 ? Math.Min(cols[i + 1], line.Length) : line.Length;
                return line[start..Math.Max(start, end)].Trim();
            }

            if (!WingetPackageId.TryCreate(Cell(1), out var id))
            {
                continue;
            }

            result.Add(new WingetPackage(Cell(0), id, Cell(2), Cell(3), Cell(4), explicitTable));
        }
        return result;
    }

    private static bool IsHeader(string line) =>
        line.StartsWith("Name", StringComparison.Ordinal) && Col(line, "Id") > 0 && Col(line, "Version") > 0 && Col(line, "Available") > 0;

    private static int Col(string header, string name)
    {
        var m = Regex.Match(header, @"(?<=^|\s)" + name + @"(?=\s|$)");
        return m.Success ? m.Index : -1;
    }

    /// <summary>
    /// How long listing may take before WinDoctor stops waiting. Updating a package has no limit, because installers can be slow.
    /// </summary>
    public static readonly TimeSpan ListTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Lists the packages that have upgrades available.
    /// </summary>
    public static async Task<WingetListResult> ListAsync(CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ListTimeout);

        int code;
        string text;

        try
        {
            (code, text) = await RunAsync(["upgrade", "--include-unknown", "--accept-source-agreements", "--disable-interactivity"], timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return WingetListResult.Failed("winget did not answer in time.");
        }

        if (code == int.MinValue)
        {
            return WingetListResult.NotInstalled();
        }

        var packages = Parse(text);
        if (packages.Count == 0 && code != 0 && !text.Contains("No installed package", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("No applicable", StringComparison.OrdinalIgnoreCase))
        {
            return WingetListResult.Failed($"winget could not check for updates (exit code {code}).");
        }

        return WingetListResult.Listed(packages);
    }

    /// <summary>
    /// Upgrades one package by exact id. Returns the winget exit code (0 means success).
    /// </summary>
    public static async Task<int> UpgradeAsync(WingetPackageId id, CancellationToken ct = default)
    {
        var (code, _) = await RunAsync(["upgrade", "--id", id.Value, "--exact", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"], ct).ConfigureAwait(false);
        return code;
    }

    private static async Task<(int Code, string Output)> RunAsync(string[] args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("winget")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        try
        {
            using var p = Process.Start(psi);
            if (p is null)
            {
                return (int.MinValue, "");
            }

            var read = p.StandardOutput.ReadToEndAsync(ct);
            p.StandardError.ReadToEndAsync(ct).Ignore();

            try
            {
                await p.WaitForExitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Do not leave winget running after the caller gave up.
                KillQuietly(p);

                throw;
            }

            return (p.ExitCode, await read.ConfigureAwait(false));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (int.MinValue, "");
        }
    }

    private static void KillQuietly(Process p)
    {
        try
        {
            if (!p.HasExited)
            {
                p.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static void Ignore(this Task t) => t.ContinueWith(_ => { }, TaskScheduler.Default);
}
