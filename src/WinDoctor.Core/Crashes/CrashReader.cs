using System.Diagnostics.Eventing.Reader;

namespace WinDoctor.Core.Crashes;

/// <summary>
/// One minidump file left by a crash.
/// </summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="ModifiedUtc">When the file was last written, in UTC.</param>
/// <param name="Bytes">The file size in bytes.</param>
public sealed record MinidumpInfo(string Path, DateTime ModifiedUtc, long Bytes);

/// <summary>
/// Result of reading the logs. <see cref="Notes"/> explains anything that could not be read, so the UI never shows a silent gap.
/// </summary>
public sealed record CrashReport(IReadOnlyList<CrashEvent> Events, IReadOnlyList<MinidumpInfo> Minidumps, IReadOnlyList<string> Notes);

/// <summary>
/// Reads crash events from the System and Application logs and lists minidumps. Reads only.
/// </summary>
public static class CrashReader
{
    /// <summary>
    /// The folder where Windows writes minidumps.
    /// </summary>
    public static string MinidumpFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");

    /// <summary>
    /// Reads crash events from the last number of days and lists the minidumps.
    /// </summary>
    public static CrashReport Read(int days, CancellationToken ct = default)
    {
        var events = new List<CrashEvent>();
        var notes = new List<string>();
        var ms = (long)TimeSpan.FromDays(days).TotalMilliseconds;

        Query("System",
            $"*[System[(EventID=41 or EventID=1001 or EventID=6008) and TimeCreated[timediff(@SystemTime) <= {ms}]]]",
            r =>
            {
                var provider = r.ProviderName ?? "";

                if (r.Id == 1001 && !provider.Contains("WER-SystemErrorReporting", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (r.Id == 41)
                {
                    // Kernel-Power 41: BugcheckCode is the first property; 0 means a hard reset or power loss, not a blue screen.
                    var code = r.Properties.Count > 0 ? CrashAnalyzer.ParseBugCheckCode("0x" + Convert.ToUInt32(r.Properties[0].Value ?? 0).ToString("X")) : null;
                    events.Add(code is not null
                        ? new CrashEvent(Utc(r), CrashKind.BlueScreen, "Blue screen", "Kernel-Power 41", code)
                        : new CrashEvent(Utc(r), CrashKind.UnexpectedShutdown, "Unexpected shutdown", "Kernel-Power 41"));
                }
                else if (r.Id == 1001)
                {
                    var text = r.Properties.Count > 0 ? r.Properties[0].Value?.ToString() ?? "" : "";
                    events.Add(new CrashEvent(Utc(r), CrashKind.BlueScreen, "Blue screen", "BugCheck 1001", CrashAnalyzer.ParseBugCheckCode(text)));
                }
                else
                {
                    events.Add(new CrashEvent(Utc(r), CrashKind.UnexpectedShutdown, "Unexpected shutdown", "Event 6008"));
                }
            }, notes, ct);

        Query("Application",
            $"*[System[(EventID=1000 or EventID=1002) and TimeCreated[timediff(@SystemTime) <= {ms}]]]",
            r =>
            {
                var provider = r.ProviderName ?? "";
                var app = Prop(r, 0);

                if (app.Length == 0)
                {
                    return;
                }

                if (r.Id == 1000 && provider == "Application Error")
                {
                    events.Add(new CrashEvent(Utc(r), CrashKind.AppCrash, app, Prop(r, 3), Prop(r, 6)));
                }
                else if (r.Id == 1002 && provider == "Application Hang")
                {
                    events.Add(new CrashEvent(Utc(r), CrashKind.AppHang, app));
                }
            }, notes, ct);

        // BugCheck 1001 and Kernel-Power 41 describe the same crash; keep the one that has the code.
        var deduped = events
            .OrderBy(e => e.TimeUtc)
            .GroupBy(e => e.Kind is CrashKind.BlueScreen or CrashKind.UnexpectedShutdown ? (e.TimeUtc.Ticks / TimeSpan.TicksPerMinute / 5, e.Kind) : (e.TimeUtc.Ticks, e.Kind))
            .Select(g => g.OrderByDescending(e => e.Code is not null).First())
            .ToList();

        return new CrashReport(deduped, ListMinidumps(notes), notes);
    }

    private static IReadOnlyList<MinidumpInfo> ListMinidumps(List<string> notes)
    {
        try
        {
            if (!Directory.Exists(MinidumpFolder))
            {
                return [];
            }

            return new DirectoryInfo(MinidumpFolder).EnumerateFiles("*.dmp")
                .Select(f => new MinidumpInfo(f.FullName, f.LastWriteTimeUtc, f.Length))
                .OrderByDescending(m => m.ModifiedUtc).ToList();
        }
        catch (UnauthorizedAccessException)
        {
            notes.Add("Windows keeps crash dump files in a folder only administrators can read, so they are not listed.");

            return [];
        }
        catch
        {
            return [];
        }
    }

    private static void Query(string log, string xpath, Action<EventRecord> handle, List<string> notes, CancellationToken ct)
    {
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, xpath));

            for (EventRecord? r = reader.ReadEvent(); r is not null; r = reader.ReadEvent())
            {
                ct.ThrowIfCancellationRequested();

                using (r)
                {
                    handle(r);
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            notes.Add($"The {log} log could not be read without administrator rights.");
        }
        catch (Exception ex)
        {
            notes.Add($"The {log} log could not be read: {ex.Message}");
        }
    }

    private static DateTime Utc(EventRecord r) => (r.TimeCreated ?? DateTime.Now).ToUniversalTime();
    private static string Prop(EventRecord r, int i) => i < r.Properties.Count ? r.Properties[i].Value?.ToString() ?? "" : "";
}
