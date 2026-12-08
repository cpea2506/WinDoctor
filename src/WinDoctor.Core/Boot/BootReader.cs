using System.Diagnostics.Eventing.Reader;
using System.Text;
using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Boot;

public enum BootReadStatus { Ok, NeedsAdministrator, NoData, Declined, Failed }

public sealed record BootReadResult(BootReadStatus Status, BootReport Report, string Message);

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

            for (EventRecord? r = reader.ReadEvent(); r != null && n < maxEvents; r = reader.ReadEvent(), n++)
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
            return new BootReadResult(BootReadStatus.NeedsAdministrator, new BootReport([], []),
                "Windows only lets administrators read the boot performance log.");
        }
        catch (Exception ex) when (ex is EventLogNotFoundException or EventLogException)
        {
            return new BootReadResult(BootReadStatus.NoData, new BootReport([], []), "This PC has no boot performance log.");
        }
        catch (Exception ex)
        {
            return new BootReadResult(BootReadStatus.Failed, new BootReport([], []), ex.Message);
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
            var result = await Elevation.RunPowerShellAsync(script, ct);

            if (result == Elevation.Result.Declined)
            {
                return new BootReadResult(BootReadStatus.Declined, new BootReport([], []), "Administrator approval was declined, so nothing was read.");
            }

            if (result == Elevation.Result.Failed || !File.Exists(file))
            {
                return new BootReadResult(BootReadStatus.Failed, new BootReport([], []), "The elevated read did not complete.");
            }

            return Finish(await File.ReadAllTextAsync(file, ct));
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
            ? new BootReadResult(BootReadStatus.NoData, report, "Windows has not recorded any boot timings yet.")
            : new BootReadResult(BootReadStatus.Ok, report, "");
    }
}
