using System.Diagnostics;
using System.Management;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Audit;

/// <summary>
/// Whether an audited item is a scheduled task or a service.
/// </summary>
public enum AuditKind
{
    /// <summary>
    /// A scheduled task.
    /// </summary>
    Task,

    /// <summary>
    /// A Windows service.
    /// </summary>
    Service,
}

/// <summary>
/// One non-Microsoft scheduled task or service, with what WinDoctor could learn about its program.
/// <paramref name="IsRunning"/> is null when the run state could not be read, which counts as "might be running" for any removal.
/// </summary>
public sealed record AuditEntry(
    AuditKind Kind, string Id, string Path, string DisplayName, string Command, string RunsAs,
    bool IsEnabled, string PreviousStart, DateTime? AddedUtc, bool BinaryMissing, bool? HasSignature, string Company, bool? IsRunning = null);

/// <summary>
/// An audited item with how unusual it looks and why.
/// </summary>
/// <param name="Entry">The audited task or service.</param>
/// <param name="Level">How much attention the item deserves.</param>
/// <param name="Reasons">The reasons the item was flagged.</param>
public sealed record AuditFinding(AuditEntry Entry, Severity Level, IReadOnlyList<string> Reasons);

/// <summary>
/// Pure rules that decide what looks unusual. Unit tested.
/// </summary>
public static class AuditRules
{
    /// <summary>
    /// How many days back an item counts as recently added.
    /// </summary>
    public const int RecentDays = 30;

    private static readonly string[] OddFolders =
    [
        @"\temp\", @"\tmp\", @"\downloads\", @"\users\public\", @"\appdata\local\temp\", @"\$recycle.bin\", @"\windows\temp\",
    ];

    /// <summary>
    /// The first quoted token, or the first word ending in .exe/.dll/.bat/.cmd/.ps1/.vbs, with variables expanded.
    /// </summary>
    public static string? ExtractProgram(string command)
    {
        var c = Environment.ExpandEnvironmentVariables(command.Trim());
        if (c.Length == 0)
        {
            return null;
        }

        if (c[0] == '"')
        {
            var end = c.IndexOf('"', 1);
            return end > 1 ? c[1..end] : null;
        }
        var m = Regex.Match(c, @"^.*?\.(exe|dll|bat|cmd|ps1|vbs|com)\b", RegexOptions.IgnoreCase);
        return m.Success ? m.Value : c.Split(' ')[0];
    }

    /// <summary>
    /// Returns whether the program lives in a folder that ordinary software rarely uses.
    /// </summary>
    public static bool IsOddLocation(string program)
    {
        var p = program.Replace('/', '\\').ToLowerInvariant();
        return OddFolders.Any(f => p.Contains(f));
    }

    /// <summary>
    /// Returns whether the program belongs to Microsoft.
    /// </summary>
    public static bool IsMicrosoft(string company, string program)
    {
        if (company.Contains("Microsoft", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var p = program.ToLowerInvariant();
        return p.StartsWith(@"c:\windows\", StringComparison.Ordinal) && company.Length == 0;
    }

    /// <summary>
    /// Rates one audited item and lists why it looks unusual.
    /// </summary>
    public static AuditFinding Evaluate(AuditEntry e, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(e);

        var reasons = new List<string>();
        var level = Severity.Ok;
        void Flag(Severity s, string why) { reasons.Add(why); if (s > level && s != Severity.Skipped) { level = s; } }

        var program = ExtractProgram(e.Command) ?? "";
        if (e.BinaryMissing)
        {
            Flag(Severity.Warn, "The program it runs is missing, so it fails every time (a leftover from an uninstalled app).");
        }

        if (program.Length > 0 && IsOddLocation(program))
        {
            Flag(Severity.Warn, "It runs from a temporary or shared folder, which legitimate software rarely does.");
        }

        if (e.HasSignature == false && !e.BinaryMissing)
        {
            Flag(Severity.Ok, "Its program has no embedded digital signature.");
        }

        if (e.AddedUtc is { } added && (nowUtc - added).TotalDays <= RecentDays)
        {
            Flag(Severity.Ok, $"Added in the last {RecentDays} days.");
        }

        if (e.HasSignature == false && e.AddedUtc is { } a2 && (nowUtc - a2).TotalDays <= RecentDays && e.RunsAs.Contains("SYSTEM", StringComparison.OrdinalIgnoreCase))
        {
            Flag(Severity.Warn, "It is new, unsigned and runs with the highest privileges.");
        }

        return new AuditFinding(e, level, reasons);
    }

    /// <summary>
    /// Rates all items and orders them with the most worrying first.
    /// </summary>
    public static IReadOnlyList<AuditFinding> Rank(IEnumerable<AuditEntry> entries, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return entries.Select(e => Evaluate(e, nowUtc))
            .OrderByDescending(f => f.Level).ThenByDescending(f => f.Reasons.Count).ThenBy(f => f.Entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

/// <summary>
/// What WinDoctor changed, so it can be undone. Stored in %LocalAppData%\WinDoctor\undo.json.
/// <paramref name="BackupFolder"/> is set only for an entry that was removed: it names the folder under removed-entries that holds
/// the exported definition. Without it the record is a disable and <paramref name="PreviousStart"/> says how to re-enable.
/// </summary>
public sealed record UndoRecord(AuditKind Kind, string Id, string Path, string DisplayName, string PreviousStart, DateTime AtUtc, string? BackupFolder = null)
{
    /// <summary>
    /// True when this record is about the given task or service and is a disable record (a removal has nothing left to match).
    /// </summary>
    public bool Matches(AuditEntry e) =>
        BackupFolder is null && e.Kind == Kind && e.Id.Equals(Id, StringComparison.OrdinalIgnoreCase) && e.Path.Equals(Path, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Decides, after an elevated change, which items really changed and which undo records to keep. Pure.
/// </summary>
public static class AuditReconciler
{
    /// <summary>
    /// The result of reconciling a change.
    /// </summary>
    /// <param name="Changed">How many items actually changed.</param>
    /// <param name="RecordsToRemove">The undo records that no longer apply.</param>
    public sealed record Outcome(int Changed, IReadOnlyList<UndoRecord> RecordsToRemove);

    /// <param name="disable">True when the change was a disable, false for a re-enable.</param>
    /// <param name="targets">Items the change was attempted on.</param>
    /// <param name="after">What Windows reports now.</param>
    /// <param name="records">The undo log as it stands.</param>
    public static Outcome Reconcile(bool disable, IEnumerable<AuditEntry> targets, IReadOnlyList<AuditEntry> after, IReadOnlyList<UndoRecord> records)
    {
        var changed = 0;
        var remove = new List<UndoRecord>();
        foreach (var t in targets)
        {
            var now = after.FirstOrDefault(a => a.Kind == t.Kind && a.Id.Equals(t.Id, StringComparison.OrdinalIgnoreCase) && a.Path.Equals(t.Path, StringComparison.OrdinalIgnoreCase));
            var didChange = disable ? now is { IsEnabled: false } : now is { IsEnabled: true };
            if (didChange)
            {
                changed++;
            }

            var rec = records.FirstOrDefault(r => r.Matches(t));
            // A failed disable must not leave an undo record for something that never changed; a finished undo no longer needs one.
            if (rec is not null && ((disable && !didChange) || (!disable && didChange)))
            {
                remove.Add(rec);
            }
        }
        return new Outcome(changed, remove);
    }
}

/// <summary>
/// Reads and writes the log of items WinDoctor disabled, so they can be re-enabled.
/// </summary>
public static class UndoLog
{
    /// <summary>
    /// The default location of the undo log.
    /// </summary>
    public static string DefaultPath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinDoctor", "undo.json");

    /// <summary>
    /// Loads the undo records, or an empty list when none can be read.
    /// </summary>
    public static IReadOnlyList<UndoRecord> Load(string? path = null)
    {
        try
        {
            var p = path ?? DefaultPath;
            if (File.Exists(p))
            {
                return JsonSerializer.Deserialize<List<UndoRecord>>(File.ReadAllText(p)) ?? [];
            }
        }
        catch
        {
        }
        return [];
    }

    private static bool Save(IEnumerable<UndoRecord> all, string? path)
    {
        try
        {
            var p = path ?? DefaultPath;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
            var tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(all));
            File.Move(tmp, p, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Adds a record, keeping the earliest one for the same item (so undo restores the original state, not a later "disabled").
    /// </summary>
    public static bool Add(UndoRecord r, string? path = null)
    {
        var all = Load(path).ToList();
        if (all.Any(x => SameItem(x, r)))
        {
            return true;
        }

        all.Add(r);
        return Save(all, path);
    }

    /// <summary>
    /// Removes one record from the undo log and returns whether the log was saved.
    /// </summary>
    public static bool Remove(UndoRecord r, string? path = null) =>
        Save(Load(path).Where(x => !SameItem(x, r)), path);

    private static bool SameItem(UndoRecord x, UndoRecord r) =>
        x.Kind == r.Kind && x.Id.Equals(r.Id, StringComparison.OrdinalIgnoreCase) && x.Path.Equals(r.Path, StringComparison.OrdinalIgnoreCase)
        && string.Equals(x.BackupFolder, r.BackupFolder, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Builds the exact PowerShell run (behind UAC) to disable or re-enable an item. Names are validated and single-quoted.
/// </summary>
public static partial class AuditActions
{
    [GeneratedRegex(@"^[^\x00-\x1F""<>|*?]{1,256}$")]
    private static partial Regex SafeNameRegex();

    /// <summary>
    /// Returns whether the name is safe to place in a script.
    /// </summary>
    public static bool IsSafeName(string s) => SafeNameRegex().IsMatch(s);

    private static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    /// <summary>
    /// Maps a stored start mode to the value sc.exe expects.
    /// </summary>
    public static string ScStart(string previous) => previous switch
    {
        "AutomaticDelayed" => "delayed-auto",
        "Automatic" or "Auto" => "auto",
        "Boot" => "boot",
        "System" => "system",
        "Disabled" => "disabled",
        _ => "demand",
    };

    /// <summary>
    /// Null when the item cannot be changed safely.
    /// </summary>
    public static string? DisableScript(AuditEntry e)
    {
        if (!IsSafeName(e.Id) || (e.Kind == AuditKind.Task && !IsSafeName(e.Path)))
        {
            return null;
        }

        return e.Kind == AuditKind.Task
            ? $"Disable-ScheduledTask -TaskPath {Q(e.Path)} -TaskName {Q(e.Id)} -ErrorAction Stop | Out-Null"
            : $"sc.exe config {Q(e.Id)} start= disabled | Out-Null";
    }

    /// <summary>
    /// Builds the script that re-enables a previously disabled item, or null when its name is unsafe.
    /// </summary>
    public static string? EnableScript(UndoRecord r)
    {
        if (!IsSafeName(r.Id) || (r.Kind == AuditKind.Task && !IsSafeName(r.Path)))
        {
            return null;
        }

        return r.Kind == AuditKind.Task
            ? $"Enable-ScheduledTask -TaskPath {Q(r.Path)} -TaskName {Q(r.Id)} -ErrorAction Stop | Out-Null"
            : $"sc.exe config {Q(r.Id)} start= {ScStart(r.PreviousStart)} | Out-Null";
    }
}

/// <summary>
/// Reads tasks and services. Read-only; changes are made separately, one UAC prompt at a time.
/// </summary>
public static class SystemAuditReader
{
    /// <summary>
    /// Reads all non-Microsoft scheduled tasks and services.
    /// </summary>
    public static async Task<IReadOnlyList<AuditEntry>> ReadAsync(CancellationToken ct = default)
    {
        var tasks = await ReadTasksAsync(ct).ConfigureAwait(false);
        var services = await Task.Run(ReadServices, ct).ConfigureAwait(false);
        return tasks.Concat(services).ToList();
    }

    /// <summary>
    /// Pure: turns the JSON written by the task query into entries.
    /// </summary>
    public static IReadOnlyList<AuditEntry> ParseTasks(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var list = new List<AuditEntry>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return list;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
            foreach (var t in items)
            {
                string S(string n) => t.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                string name = S("Name"), path = S("Path"), exec = S("Execute"), args = S("Arguments");
                if (name.Length == 0 || path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var command = (exec + " " + args).Trim();
                DateTime? added = DateTime.TryParse(S("Date"), null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeLocal, out var d) ? d : null;
                var (missing, sig, company) = Inspect(command);
                if (AuditRules.IsMicrosoft(company, AuditRules.ExtractProgram(command) ?? ""))
                {
                    continue;
                }

                var enabled = !S("State").Equals("Disabled", StringComparison.OrdinalIgnoreCase);
                list.Add(new AuditEntry(AuditKind.Task, name, path, name, command, S("UserId"), enabled, "", added, missing, sig, company, TaskIsRunning(S("State"))));
            }
        }
        catch
        {
        }
        return list;
    }

    private static bool? TaskIsRunning(string state) =>
        state.Length == 0 ? null : state.Equals("Running", StringComparison.OrdinalIgnoreCase) || state.Equals("Unknown", StringComparison.OrdinalIgnoreCase);

    private static async Task<IReadOnlyList<AuditEntry>> ReadTasksAsync(CancellationToken ct)
    {
        const string script = "Get-ScheduledTask | ForEach-Object { $a = $_.Actions | Select-Object -First 1; " +
            "[pscustomobject]@{ Name=$_.TaskName; Path=$_.TaskPath; State=[string]$_.State; UserId=$_.Principal.UserId; " +
            "Date=[string]$_.Date; Execute=$a.Execute; Arguments=$a.Arguments } } | ConvertTo-Json -Compress";
        try
        {
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command -")
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p is null)
            {
                return [];
            }

            await p.StandardInput.WriteAsync("[Console]::OutputEncoding=[Text.Encoding]::UTF8; " + script).ConfigureAwait(false);
            p.StandardInput.Close();
            var json = await p.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
            return await Task.Run(() => ParseTasks(json), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return [];
        }
    }

    private static List<AuditEntry> ReadServices()
    {
        var list = new List<AuditEntry>();
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Name, DisplayName, PathName, StartMode, StartName, State FROM Win32_Service");
            foreach (ManagementBaseObject o in s.Get())
            {
                var name = o["Name"]?.ToString() ?? "";
                var path = o["PathName"]?.ToString() ?? "";
                var mode = o["StartMode"]?.ToString() ?? "";
                if (name.Length == 0 || path.Length == 0)
                {
                    continue;
                }

                var (missing, sig, company) = Inspect(path);
                if (AuditRules.IsMicrosoft(company, AuditRules.ExtractProgram(path) ?? ""))
                {
                    continue;
                }

                var prev = mode == "Auto" && IsDelayed(name) ? "AutomaticDelayed" : mode;
                DateTime? added = null;
                try
                {
                    if (AuditRules.ExtractProgram(path) is { } prog && File.Exists(prog))
                    {
                        added = File.GetCreationTimeUtc(prog);
                    }
                }
                catch
                {
                }
                list.Add(new AuditEntry(AuditKind.Service, name, "", o["DisplayName"]?.ToString() ?? name, path,
                    o["StartName"]?.ToString() ?? "", !mode.Equals("Disabled", StringComparison.OrdinalIgnoreCase), prev, added, missing, sig, company,
                    o["State"]?.ToString() is { Length: > 0 } state ? state.Equals("Running", StringComparison.OrdinalIgnoreCase) || state.EndsWith("Pending", StringComparison.OrdinalIgnoreCase) : null));
            }
        }
        catch
        {
        }
        return list;
    }

    private static bool IsDelayed(string service)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + service);
            return k?.GetValue("DelayedAutostart") is int i && i == 1;
        }
        catch
        {
            return false;
        }
    }

    private static (bool Missing, bool? Signed, string Company) Inspect(string command)
    {
        var prog = AuditRules.ExtractProgram(command);
        if (prog is null || !System.IO.Path.IsPathRooted(prog))
        {
            return (false, null, "");
        }

        if (!File.Exists(prog))
        {
            return (true, null, "");
        }

        var company = "";
        try
        {
            company = FileVersionInfo.GetVersionInfo(prog).CompanyName ?? "";
        }
        catch
        {
        }
        bool? signed;
        // X509CertificateLoader cannot read the Authenticode signature embedded in an .exe; CreateFromSignedFile can, so the obsolete warning is suppressed on this line only.
#pragma warning disable SYSLIB0057
        try
        {
            _ = X509Certificate.CreateFromSignedFile(prog);
            signed = true;
        }
#pragma warning restore SYSLIB0057
        catch (System.Security.Cryptography.CryptographicException)
        {
            signed = false;
        }
        catch
        {
            signed = null;
        }
        return (false, signed, company);
    }
}
