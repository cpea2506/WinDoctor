using System.Diagnostics.Eventing.Reader;
using System.Text;
using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Boot;

public enum BootReadStatus { Ok, NeedsAdministrator, NoData, Declined, Failed }

/// <summary>
/// The outcome of reading the boot log. Made only through the factory methods.
/// </summary>
public sealed record BootReadResult
{
    private static readonly BootReport Empty = new([], []);

    private BootReadResult(BootReadStatus status, BootReport report, string message)
    {
        Status = status;
        Report = report;
        Message = message;
    }

    public BootReadStatus Status { get; }

    public BootReport Report { get; }

    public string Message { get; }

    public bool IsSuccess => Status == BootReadStatus.Ok;

    public static BootReadResult Read(BootReport report) => new(BootReadStatus.Ok, report, "");

    public static BootReadResult NoData(string message, BootReport? report = null) => new(BootReadStatus.NoData, report ?? Empty, message);

    public static BootReadResult NeedsAdministrator() =>
        new(BootReadStatus.NeedsAdministrator, Empty, "Windows only lets administrators read the boot performance log.");

    public static BootReadResult Declined() =>
        new(BootReadStatus.Declined, Empty, "Administrator approval was declined, so nothing was read.");

    public static BootReadResult Failed(string message) => new(BootReadStatus.Failed, Empty, message);
}

/// <summary>
/// Reads the boot performance log. Windows restricts it to administrators on most PCs, so a second read can ask for approval.
/// </summary>
public static class BootReader
{
    private const string Query = "*[System[(EventID=100 or EventID=101)]]";

    /// <summary>
    /// Reads without elevation. Returns NeedsAdministrator when the log is locked.
    /// </summary>
    public static BootReadResult ReadDirect(int maxEvents = 60)
    {
        try
        {
            var sb = new StringBuilder();
            using var reader = new EventLogReader(new EventLogQuery(BootAnalyzer.LogName, PathType.LogName, Query) { ReverseDirection = true });
            var n = 0;

            for (EventRecord? r = reader.ReadEvent(); r is not null && n < maxEvents; r = reader.ReadEvent(), n++)
            {
                using (r)
                {
                    sb.AppendLine(r.ToXml());
                }
            }

            return Finish(sb.ToString());
        }
        catch (UnauthorizedAccessException)
        {
            return BootReadResult.NeedsAdministrator();
        }
        catch (Exception ex) when (ex is EventLogNotFoundException or EventLogException)
        {
            return BootReadResult.NoData("This PC has no boot performance log.");
        }
        catch (Exception ex)
        {
            return BootReadResult.Failed(ex.Message);
        }
    }

    /// <summary>
    /// One UAC prompt, read-only: exports the log to a temp file that the app then parses and deletes.
    /// </summary>
    public static async Task<BootReadResult> ReadElevatedAsync(CancellationToken ct = default)
    {
        var file = Path.Combine(Path.GetTempPath(), "windoctor-boot-" + Guid.NewGuid().ToString("N") + ".xml");

        try
        {
            var script = $"wevtutil qe {BootAnalyzer.LogName} /q:{Elevation.Quote(Query)} /c:60 /rd:true /f:xml | Out-File -LiteralPath {Elevation.Quote(file)} -Encoding utf8";
            var result = await Elevation.RunPowerShellAsync(script, ct).ConfigureAwait(false);

            if (result == Elevation.Result.Declined)
            {
                return BootReadResult.Declined();
            }

            if (result == Elevation.Result.Failed || !File.Exists(file))
            {
                return BootReadResult.Failed("The elevated read did not complete.");
            }

            return Finish(await File.ReadAllTextAsync(file, ct).ConfigureAwait(false));
        }
        finally
        {
            try
            {
                File.Delete(file);
            }
            catch
            {
            }
        }
    }

    private static BootReadResult Finish(string xml)
    {
        var report = BootAnalyzer.Parse(xml);

        return report.Boots.Count == 0 && report.Apps.Count == 0
            ? BootReadResult.NoData("Windows has not recorded any boot timings yet.", report)
            : BootReadResult.Read(report);
    }
}
