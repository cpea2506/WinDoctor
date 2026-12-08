using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace WinDoctor.Core.Updates;

public sealed record WingetPackage(string Name, string Id, string Version, string Available, string Source, bool NeedsExplicitTarget);

public enum WingetStatus { Ok, NotInstalled, Failed }

public sealed record WingetListResult(WingetStatus Status, IReadOnlyList<WingetPackage> Packages, string Message);

/// <summary>
/// Lists and installs app updates through the Windows Package Manager. Nothing runs until the user picks packages and confirms.
/// </summary>
public static partial class WingetUpgrades
{
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._+\-]{0,127}$")]
    private static partial Regex IdRegex();

    /// <summary>
    /// Package ids are passed to a process, so only plain id characters are accepted.
    /// </summary>
    public static bool IsSafeId(string id) => IdRegex().IsMatch(id);

    /// <summary>
    /// Parses the table printed by "winget upgrade". Columns are found from the header's offsets, spinner noise and
    /// progress characters are ignored, and the second table (packages needing explicit targeting) is flagged.
    /// </summary>
    public static IReadOnlyList<WingetPackage> Parse(string output)
    {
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

            if (cols == null || IsHeader(line))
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

            var id = Cell(1);
            if (!IsSafeId(id))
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

    public static async Task<WingetListResult> ListAsync(CancellationToken ct = default)
    {
        var (code, text) = await RunAsync(["upgrade", "--include-unknown", "--accept-source-agreements", "--disable-interactivity"], ct);
        if (code == int.MinValue)
        {
            return new WingetListResult(WingetStatus.NotInstalled, [], "The Windows Package Manager (winget) is not available on this PC.");
        }

        var packages = Parse(text);
        if (packages.Count == 0 && code != 0 && !text.Contains("No installed package", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("No applicable", StringComparison.OrdinalIgnoreCase))
        {
            return new WingetListResult(WingetStatus.Failed, [], $"winget could not check for updates (exit code {code}).");
        }

        return new WingetListResult(WingetStatus.Ok, packages, "");
    }

    /// <summary>
    /// Upgrades one package by exact id. Returns the winget exit code (0 means success).
    /// </summary>
    public static async Task<int> UpgradeAsync(string id, CancellationToken ct = default)
    {
        if (!IsSafeId(id))
        {
            return -1;
        }

        var (code, _) = await RunAsync(["upgrade", "--id", id, "--exact", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"], ct);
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
            if (p == null)
            {
                return (int.MinValue, "");
            }

            var read = p.StandardOutput.ReadToEndAsync(ct);
            p.StandardError.ReadToEndAsync(ct).Ignore();
            await p.WaitForExitAsync(ct);
            return (p.ExitCode, await read);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (int.MinValue, "");
        }
    }

    private static void Ignore(this Task t) => t.ContinueWith(_ => { }, TaskScheduler.Default);
}
