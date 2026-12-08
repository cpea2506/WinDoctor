using System.Globalization;
using System.Text.Json;

namespace WinDoctor.Core.Audit;

/// <summary>
/// One entry that is about to be removed, with the names of the files its backup is written to.
/// </summary>
/// <param name="Entry">The task or service to remove.</param>
/// <param name="BackupFile">The task's exported XML, or the service's "sc qc" output, relative to the backup folder.</param>
/// <param name="RegFile">For a service, the .reg export of its key (a restore file only), relative to the backup folder; null for a task.</param>
public sealed record RemovalPlanItem(AuditEntry Entry, string BackupFile, string? RegFile);

/// <summary>
/// What a backup folder holds about one removed entry, enough to put it back.
/// </summary>
/// <param name="Kind">Whether the entry was a task or a service.</param>
/// <param name="Id">The task or service name.</param>
/// <param name="Path">The task folder (empty for a service).</param>
/// <param name="DisplayName">The name shown in the list.</param>
/// <param name="PreviousStart">For a service, its start mode before removal.</param>
/// <param name="BackupFile">The exported definition, relative to the backup folder.</param>
/// <param name="RegFile">For a service, the .reg export, relative to the backup folder.</param>
/// <param name="BackupSha256">The SHA-256 of the backup file, written after the backup was made; null when it was not recorded.</param>
/// <param name="RegSha256">The SHA-256 of the .reg file, written after the backup was made; null when it was not recorded.</param>
public sealed record RemovalManifestItem(
    AuditKind Kind, string Id, string Path, string DisplayName, string PreviousStart, string BackupFile, string? RegFile,
    string? BackupSha256 = null, string? RegSha256 = null);

/// <summary>
/// The list of entries removed in one batch, saved as manifest.json beside their backups.
/// </summary>
/// <param name="CreatedUtc">When the batch was started.</param>
/// <param name="Items">The entries the batch tried to remove.</param>
public sealed record RemovalManifest(DateTime CreatedUtc, IReadOnlyList<RemovalManifestItem> Items);

/// <summary>
/// Where removal backups live and how they are named and described. No file here is ever executed by WinDoctor with administrator rights:
/// the backups are only read back as data (and imported with the system's own tools) when the user asks to restore.
/// </summary>
public static class RemovalBackup
{
    /// <summary>
    /// The file that lists what a backup folder holds.
    /// </summary>
    public const string ManifestFile = "manifest.json";

    /// <summary>
    /// The default folder that holds one subfolder per removal batch: %LocalAppData%\WinDoctor\removed-entries.
    /// </summary>
    public static string DefaultRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinDoctor", "removed-entries");

    /// <summary>
    /// The name of a batch folder: the UTC time, sortable, safe on every file system.
    /// </summary>
    public static string FolderName(DateTime utc) => utc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>
    /// Returns whether the text is a batch folder name made by <see cref="FolderName"/> (with an optional numeric suffix).
    /// Used before joining a name from the undo log to a path.
    /// </summary>
    public static bool IsFolderName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return System.Text.RegularExpressions.Regex.IsMatch(name, @"^\d{8}-\d{6}(-\d{1,3})?$");
    }

    /// <summary>
    /// Picks the folder for a new batch under <paramref name="root"/>, adding a suffix when one already exists for that second.
    /// </summary>
    public static string NewFolder(string root, DateTime utc)
    {
        ArgumentNullException.ThrowIfNull(root);

        var baseName = FolderName(utc);
        var path = Path.Combine(root, baseName);

        for (var i = 2; Directory.Exists(path); i++)
        {
            path = Path.Combine(root, baseName + "-" + i.ToString(CultureInfo.InvariantCulture));
        }

        return path;
    }

    /// <summary>
    /// Names the backup files for each entry. The names are generated from the entry's position, never from the entry's own text.
    /// </summary>
    public static IReadOnlyList<RemovalPlanItem> Plan(IReadOnlyList<AuditEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var items = new List<RemovalPlanItem>();

        for (var i = 0; i < entries.Count; i++)
        {
            var n = (i + 1).ToString("000", CultureInfo.InvariantCulture);
            var entry = entries[i];

            items.Add(entry.Kind == AuditKind.Task
                ? new RemovalPlanItem(entry, $"task-{n}.xml", null)
                : new RemovalPlanItem(entry, $"service-{n}.txt", $"service-{n}.reg"));
        }

        return items;
    }

    /// <summary>
    /// Describes a planned batch for manifest.json.
    /// </summary>
    public static RemovalManifest ToManifest(DateTime utc, IReadOnlyList<RemovalPlanItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return new RemovalManifest(utc, items.Select(i => new RemovalManifestItem(
            i.Entry.Kind, i.Entry.Id, i.Entry.Path, i.Entry.DisplayName, i.Entry.PreviousStart, i.BackupFile, i.RegFile)).ToList());
    }

    /// <summary>
    /// Turns a manifest into JSON.
    /// </summary>
    public static string Serialize(RemovalManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        return JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Reads a manifest from JSON, or returns null when it is not valid.
    /// </summary>
    public static RemovalManifest? Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            return JsonSerializer.Deserialize<RemovalManifest>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the SHA-256 of a file as lowercase hex, or null when it cannot be read.
    /// </summary>
    public static string? HashFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        try
        {
            using var stream = File.OpenRead(path);

            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Adds the SHA-256 of every backup file that exists to the manifest. Called after the backup was written.
    /// The hashes detect a damaged or edited backup; they cannot stop a program running as the same user from rewriting both the file and the manifest.
    /// </summary>
    public static RemovalManifest WithHashes(RemovalManifest manifest, string folder)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(folder);

        return manifest with
        {
            Items = manifest.Items.Select(i => i with
            {
                BackupSha256 = HashFile(Path.Combine(folder, i.BackupFile)),
                RegSha256 = i.RegFile is null ? null : HashFile(Path.Combine(folder, i.RegFile)),
            }).ToList(),
        };
    }

    /// <summary>
    /// Returns whether the backup files still match the hashes recorded for them. An item with no recorded hash is not blocked
    /// (the backup may predate hashing), but a recorded hash that does not match refuses the restore.
    /// </summary>
    public static bool MatchesRecordedHashes(string folder, RemovalManifestItem item)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(item);

        return Matches(Path.Combine(folder, item.BackupFile), item.BackupSha256)
            && (item.RegFile is null || Matches(Path.Combine(folder, item.RegFile), item.RegSha256));

        static bool Matches(string file, string? expected) =>
            expected is null || string.Equals(HashFile(file), expected, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks that a service .reg backup touches only that service's own key before it is imported with administrator rights.
    /// The backup folder is writable by the user, so a file that was swapped for something else is refused: every section must be
    /// the service key or one of its subkeys, and no section may delete a key.
    /// </summary>
    public static bool IsServiceRegFileSafe(string regText, string serviceName)
    {
        ArgumentNullException.ThrowIfNull(regText);
        ArgumentNullException.ThrowIfNull(serviceName);

        var lines = regText.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

        if (lines.Count < 2 || !(lines[0].Equals("Windows Registry Editor Version 5.00", StringComparison.Ordinal) || lines[0].Equals("REGEDIT4", StringComparison.Ordinal)))
        {
            return false;
        }

        var root = @"[HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\" + serviceName;
        var sections = 0;

        foreach (var line in lines.Where(l => l.StartsWith('[')))
        {
            sections++;

            if (!line.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !(line.Length == root.Length + 1 && line[^1] == ']' || line[root.Length] == '\\'))
            {
                return false;
            }
        }

        return sections > 0;
    }

    /// <summary>
    /// Writes manifest.json into the batch folder (creating the folder). Returns false when it could not be written.
    /// </summary>
    public static bool SaveManifest(string folder, RemovalManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(manifest);

        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ManifestFile), Serialize(manifest));

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Reads manifest.json from a batch folder, or returns null when it is missing or invalid.
    /// </summary>
    public static RemovalManifest? LoadManifest(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        try
        {
            var file = Path.Combine(folder, ManifestFile);

            return File.Exists(file) ? Deserialize(File.ReadAllText(file)) : null;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Builds the PowerShell that runs behind one UAC prompt to remove or restore entries. Every name is validated and single-quoted, and the
/// backup file names are generated by <see cref="RemovalBackup"/>, so no untrusted text is ever concatenated into a script.
/// An entry is deleted only after its backup file exists and is not empty.
/// </summary>
public static class RemovalScripts
{
    /// <summary>
    /// The most entries one prompt handles, which keeps the encoded command inside the Windows command-line limit.
    /// </summary>
    public const int MaxEntries = 8;

    private const string ServiceKeyRoot = @"HKLM\SYSTEM\CurrentControlSet\Services\";

    /// <summary>
    /// Builds the script that backs up and then removes the entries, or returns null when there are none, too many, or a name is unsafe.
    /// </summary>
    public static string? BuildRemove(string folder, IReadOnlyList<RemovalPlanItem> items)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count is 0 or > MaxEntries || !AuditActions.IsSafeName(folder))
        {
            return null;
        }

        var lines = new List<string>();

        foreach (var item in items)
        {
            var line = item.Entry.Kind == AuditKind.Task ? TaskRemove(folder, item) : ServiceRemove(folder, item);

            if (line is null)
            {
                return null;
            }

            lines.Add(line);
        }

        return string.Join("; ", lines);
    }

    /// <summary>
    /// Builds the script that puts one removed entry back from its backup, or returns null when a name is unsafe.
    /// </summary>
    public static string? BuildRestore(string folder, RemovalManifestItem item)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(item);

        if (!AuditActions.IsSafeName(folder) || !IsPlainFileName(item.BackupFile) || !AuditActions.IsSafeName(item.Id)
            || (item.Kind == AuditKind.Task && !AuditActions.IsSafeName(item.Path)))
        {
            return null;
        }

        if (item.Kind == AuditKind.Task)
        {
            return $"schtasks.exe /create /tn {Quote(item.Path + item.Id)} /xml {Quote(Path.Combine(folder, item.BackupFile))} /f | Out-Null";
        }

        return item.RegFile is { } reg && IsPlainFileName(reg)
            ? $"reg.exe import {Quote(Path.Combine(folder, reg))} | Out-Null"
            : null;
    }

    private static string? TaskRemove(string folder, RemovalPlanItem item)
    {
        var e = item.Entry;

        if (!AuditActions.IsSafeName(e.Id) || !AuditActions.IsSafeName(e.Path) || !e.Path.StartsWith('\\') || !e.Path.EndsWith('\\') || !IsPlainFileName(item.BackupFile))
        {
            return null;
        }

        var file = Quote(Path.Combine(folder, item.BackupFile));

        return $"try {{ schtasks.exe /query /tn {Quote(e.Path + e.Id)} /xml | Set-Content -LiteralPath {file} -Encoding Unicode; "
            + $"if ((Test-Path -LiteralPath {file}) -and ((Get-Item -LiteralPath {file}).Length -gt 0)) "
            + $"{{ Unregister-ScheduledTask -TaskPath {Quote(e.Path)} -TaskName {Quote(e.Id)} -Confirm:$false -ErrorAction Stop }} }} catch {{ }}";
    }

    private static string? ServiceRemove(string folder, RemovalPlanItem item)
    {
        var e = item.Entry;

        if (!AuditActions.IsSafeName(e.Id) || e.Id.IndexOfAny(['\\', '/']) >= 0 || !IsPlainFileName(item.BackupFile) || item.RegFile is not { } regName || !IsPlainFileName(regName))
        {
            return null;
        }

        var text = Quote(Path.Combine(folder, item.BackupFile));
        var reg = Quote(Path.Combine(folder, regName));

        return $"try {{ sc.exe qc {Quote(e.Id)} | Set-Content -LiteralPath {text} -Encoding UTF8; "
            + $"reg.exe export {Quote(ServiceKeyRoot + e.Id)} {reg} /y | Out-Null; $exported = ($LASTEXITCODE -eq 0); "
            + $"if ($exported -and (Test-Path -LiteralPath {text}) -and (Test-Path -LiteralPath {reg}) -and ((Get-Item -LiteralPath {reg}).Length -gt 0)) "
            + $"{{ sc.exe delete {Quote(e.Id)} | Out-Null }} }} catch {{ }}";
    }

    private static bool IsPlainFileName(string name) =>
        name.Length is > 0 and <= 64 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.');

    private static string Quote(string s) => "'" + s.Replace("'", "''") + "'";
}
