using WinDoctor.Core.Audit;
using WinDoctor.Core.Models;
using WinDoctor.Core.Platform;

namespace WinDoctor.Features.Review;

/// <summary>
/// Third-party scheduled tasks and services, unusual ones first. Disabling and re-enabling ask for administrator approval (one prompt),
/// only change the start setting, remember the original state for undo, and are verified by reading the result back.
/// Entries that are not Microsoft's and are clearly unused (the program is gone, or the entry is already disabled) can also be removed:
/// <see cref="RemovalGuard"/> decides, a backup is written first, and removed entries are listed so they can be restored.
/// </summary>
public sealed class AuditSource : IReviewSource, ISecondaryActionSource, IDeleteActionSource, IRestoreActionSource
{
    /// <summary>
    /// The heading of the review list.
    /// </summary>
    public string Title => Strings.Get("S_24b8663c97", "Tasks and services");

    /// <summary>
    /// The explanation shown above the list.
    /// </summary>
    public string Description => Strings.Get("S_a4840764e3", "Scheduled tasks and services that are not from Microsoft, with unusual ones first: a missing program, a temporary-folder location, or new and unsigned. Disabling asks for administrator approval, changes only the start setting (nothing is deleted or stopped now), and is recorded here so you can re-enable it. Entries whose program is gone, or that are already disabled, can also be removed for good: WinDoctor backs each one up first and lists it here so you can restore it.");

    /// <summary>
    /// The label of the main action button.
    /// </summary>
    public string ActionText => Strings.Get("S_bdc16fe158", "Disable selected");

    /// <summary>
    /// The label of the secondary action button.
    /// </summary>
    public string SecondaryText => Strings.Get("S_576f304085", "Re-enable selected");

    /// <summary>
    /// The heading shown when there is nothing to review.
    /// </summary>
    public string EmptyTitle => Strings.Get("S_93be468085", "No third-party tasks or services");

    /// <summary>
    /// The message shown when there is nothing to review.
    /// </summary>
    public string EmptyMessage => Strings.Get("S_e5869f379e", "Every scheduled task and service on this PC is from Microsoft.");

    /// <summary>
    /// Reads the third-party scheduled tasks and services, unusual ones first.
    /// </summary>
    public async Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct)
    {
        var entries = await SystemAuditReader.ReadAsync(ct);
        var undo = UndoLog.Load();
        var rows = AuditRules.Rank(entries, DateTime.UtcNow).Select(f =>
        {
            var e = f.Entry;
            var u = undo.FirstOrDefault(x => x.Matches(e));
            var off = !e.IsEnabled;
            var kind = e.Kind == AuditKind.Task ? Strings.Get("Audit_kindTask", "Scheduled task") : Strings.Get("Audit_kindService", "Service");
            var command = e.Command.Length > 0 ? e.Command : Strings.Get("Audit_noProgram", "no program listed");
            var detail = $"{kind} · {command}";

            if (f.Reasons.Count > 0)
            {
                detail += " · " + string.Join(" ", f.Reasons);
            }

            if (u is not null && off)
            {
                detail += Strings.F("S_09484393d6", " · Disabled by WinDoctor on {0:d MMM yyyy}. Tick it and press Re-enable to undo.", u.AtUtc.ToLocalTime());
            }

            var decision = RemovalGuard.Check(e);

            if (decision.IsAllowed)
            {
                detail += Strings.F("Audit_canRemove", " · Can be removed: {0}.", decision.Reason);
            }

            return new ReviewRow
            {
                Title = e.DisplayName,
                Detail = detail,
                Bytes = 0,
                ValueText = off ? Strings.Get("S_f4f4473df8", "Disabled") : f.Level == Severity.Warn ? NeedsLook : Strings.Get("S_45e118d056", "Normal"),
                Payload = f,
            };
        }).ToList();

        // Entries WinDoctor removed earlier stay listed (until restored) so the user can put them back.
        foreach (var r in undo.Where(x => x.BackupFolder is not null && !entries.Any(e => e.Kind == x.Kind && e.Id.Equals(x.Id, StringComparison.OrdinalIgnoreCase) && e.Path.Equals(x.Path, StringComparison.OrdinalIgnoreCase))))
        {
            rows.Add(new ReviewRow
            {
                Title = r.DisplayName,
                Detail = Strings.F("Audit_removedDetail", "{0} · Removed by WinDoctor on {1:d MMM yyyy}. Tick it and press Restore removed entries to put it back.", r.Kind == AuditKind.Task ? Strings.Get("Audit_kindTask", "Scheduled task") : Strings.Get("Audit_kindService", "Service"), r.AtUtc.ToLocalTime()),
                Bytes = 0,
                ValueText = Strings.Get("Audit_removed", "Removed"),
                Payload = r,
            });
        }

        return new ReviewScan(rows);
    }

    private static string NeedsLook => Strings.Get("S_ddb0e5f4b5", "Needs a look");

    /// <summary>
    /// Describes the scan in one sentence.
    /// </summary>
    public string Summarize(ReviewScan scan)
    {
        var live = scan.Rows.Count(r => r.Payload is AuditFinding);

        return live == 0
            ? Strings.Get("S_ba3d48080c", "Nothing to review. All clear.")
            : Strings.F("S_ab9379f380", "{0} third-party item(s); {1} need a look.", live, scan.Rows.Count(r => r.ValueText == NeedsLook));
    }

    /// <summary>
    /// Whether the list shows sizes (it does, though every row is zero).
    /// </summary>
    public bool ShowsSize => true;

    /// <summary>
    /// Returns the text of the confirmation dialog for disabling items.
    /// </summary>
    public string ConfirmBody(int count, long bytes) =>
        Strings.F("S_8c638fd098", "{0} item(s) will be set to disabled. Windows asks for administrator approval. Nothing is deleted, and a running service keeps running until the next restart. You can undo this with Re-enable selected.", count);

    /// <summary>
    /// Disables the chosen tasks and services.
    /// </summary>
    public Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct) => ChangeAsync(chosen, disable: true, progress, ct);

    /// <summary>
    /// Re-enables ticked items that WinDoctor disabled earlier.
    /// </summary>
    public Task<ReviewResult> SecondaryAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct) => ChangeAsync(chosen, disable: false, progress, ct);

    /// <summary>
    /// The label of the remove button.
    /// </summary>
    public string DeleteText => Strings.Get("Audit_removeText", "Remove selected");

    /// <summary>
    /// The label of the restore button.
    /// </summary>
    public string RestoreText => Strings.Get("Audit_restoreText", "Restore removed entries");

    /// <summary>
    /// Keeps the ticked entries the guard allows (at most one batch) and builds a confirmation that names each of them.
    /// </summary>
    public DeletePlan PrepareDelete(IReadOnlyList<ReviewRow> chosen)
    {
        var allowed = new List<ReviewRow>();
        var refused = new List<string>();

        foreach (var row in chosen.Where(r => r.Payload is AuditFinding))
        {
            var decision = RemovalGuard.Check(((AuditFinding)row.Payload!).Entry);

            if (decision.IsAllowed)
            {
                allowed.Add(row);
            }
            else
            {
                refused.Add(decision.Reason);
            }
        }

        if (allowed.Count == 0)
        {
            var why = refused.Count > 0 ? " " + refused[0] : "";

            return new DeletePlan([], "", Strings.Get("Audit_nothingRemovable", "Nothing to remove: Remove is offered only for entries that are not from Microsoft and are clearly unused (their program is gone, or they are already disabled). Use Disable for the others.") + why);
        }

        var batch = allowed.Take(RemovalScripts.MaxEntries).ToList();
        var names = string.Join("\n", batch.Select(r => "• " + r.Title + " (" + r.ValueText + ")"));
        var skipped = chosen.Count - batch.Count;
        var body = Strings.F("Audit_removeConfirm", "These {0} entry(ies) will be deleted:\n{1}\n\nWindows asks for administrator approval once. Each entry is backed up first to %LOCALAPPDATA%\\WinDoctor\\removed-entries, and Restore removed entries puts it back.", batch.Count, names);

        if (skipped > 0)
        {
            body += "\n\n" + Strings.F("Audit_removeSkipped", "{0} other ticked item(s) are not removed: they are not eligible, or are beyond the {1} per batch.", skipped, RemovalScripts.MaxEntries);
        }

        return new DeletePlan(batch, body);
    }

    /// <summary>
    /// Backs up and removes the entries, then reads Windows again to see what really went away.
    /// </summary>
    public async Task<ReviewResult> DeleteAsync(IReadOnlyList<ReviewRow> rows, IProgress<string> progress, CancellationToken ct)
    {
        // The guard runs again here with a fresh look at the files, so a stale list cannot remove anything that changed since the scan.
        var entries = rows.Select(r => r.Payload).OfType<AuditFinding>().Select(f => f.Entry).Where(e => RemovalGuard.Check(e).IsAllowed).Take(RemovalScripts.MaxEntries).ToList();
        var now = DateTime.UtcNow;
        var folder = RemovalBackup.NewFolder(RemovalBackup.DefaultRoot, now);
        var plan = RemovalBackup.Plan(entries);
        var script = RemovalScripts.BuildRemove(folder, plan);

        if (script is null || !RemovalBackup.SaveManifest(folder, RemovalBackup.ToManifest(now, plan)))
        {
            return new ReviewResult(Strings.Get("Audit_removeNoBackup", "Nothing was removed: the backup folder could not be prepared."), NoticeLevel.Error, Rescan: false);
        }

        progress.Report(Strings.Get("S_8bf526df26", "Waiting for administrator approval…"));
        var result = await Elevation.RunPowerShellAsync(script, ct);

        progress.Report(Strings.Get("S_52326b87ca", "Checking the result…"));
        var after = await SystemAuditReader.ReadAsync(ct);
        // Record what the backup files hold now, so a restore can tell if they were damaged or changed since.
        RemovalBackup.SaveManifest(folder, RemovalBackup.WithHashes(RemovalBackup.ToManifest(now, plan), folder));
        var removed = entries.Where(e => !after.Any(a => a.Kind == e.Kind && a.Id.Equals(e.Id, StringComparison.OrdinalIgnoreCase) && a.Path.Equals(e.Path, StringComparison.OrdinalIgnoreCase))).ToList();

        foreach (var e in removed)
        {
            UndoLog.Add(new UndoRecord(e.Kind, e.Id, e.Path, e.DisplayName, e.PreviousStart, now, System.IO.Path.GetFileName(folder)));
        }

        if (removed.Count == 0)
        {
            TryDeleteFolder(folder);

            return new ReviewResult(result == Elevation.Result.Declined
                ? Strings.Get("S_042851aa1e", "Administrator approval was declined, so nothing was changed.")
                : Strings.F("Audit_removeNone", "Nothing could be confirmed as removed. Windows refused, or a service is waiting for a restart to disappear. Any backup is in {0}.", folder), NoticeLevel.Warning);
        }

        var message = Strings.F("Audit_removeDone", "Removed {0} of {1} entry(ies). Backup: {2}.", removed.Count, entries.Count, folder);

        if (removed.Count < entries.Count)
        {
            message += Strings.Get("Audit_removeSome", " The rest could not be removed (a service may disappear after a restart).");
        }

        return new ReviewResult(message, removed.Count == entries.Count ? NoticeLevel.Success : NoticeLevel.Warning);
    }

    /// <summary>
    /// Returns the text of the confirmation dialog for restoring removed entries.
    /// </summary>
    public string RestoreConfirmBody(int count) =>
        Strings.F("Audit_restoreConfirm", "{0} ticked item(s) that WinDoctor removed will be put back from their backups. Windows asks for administrator approval. A restored service comes back after you restart Windows.", count);

    /// <summary>
    /// Recreates ticked entries that WinDoctor removed: tasks from their exported XML, services by importing their backed-up key.
    /// </summary>
    public async Task<ReviewResult> RestoreAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct)
    {
        var scripts = new List<string>();
        var targets = new List<UndoRecord>();

        foreach (var rec in chosen.Select(r => r.Payload).OfType<UndoRecord>().Where(r => r.BackupFolder is not null))
        {
            if (!RemovalBackup.IsFolderName(rec.BackupFolder!))
            {
                continue;
            }

            var folder = System.IO.Path.Combine(RemovalBackup.DefaultRoot, rec.BackupFolder!);
            var item = RemovalBackup.LoadManifest(folder)?.Items.FirstOrDefault(i => i.Kind == rec.Kind && i.Id.Equals(rec.Id, StringComparison.OrdinalIgnoreCase) && i.Path.Equals(rec.Path, StringComparison.OrdinalIgnoreCase));

            if (item is not null && (!RemovalBackup.MatchesRecordedHashes(folder, item) || !IsRestoreFileTrusted(folder, item)))
            {
                continue;
            }

            if (item is not null && RemovalScripts.BuildRestore(folder, item) is { } script)
            {
                scripts.Add($"try {{ {script} }} catch {{ }}");
                targets.Add(rec);
            }
        }

        if (targets.Count == 0)
        {
            return new ReviewResult(Strings.Get("Audit_restoreNothing", "Nothing to restore: tick entries marked Removed whose backup is still there."), NoticeLevel.Info, Rescan: false);
        }

        progress.Report(Strings.Get("S_8bf526df26", "Waiting for administrator approval…"));
        var result = await Elevation.RunPowerShellAsync(string.Join("; ", scripts), ct);

        progress.Report(Strings.Get("S_52326b87ca", "Checking the result…"));
        var after = await SystemAuditReader.ReadAsync(ct);
        var restored = targets.Where(t => t.Kind == AuditKind.Task
            ? after.Any(a => a.Kind == t.Kind && a.Id.Equals(t.Id, StringComparison.OrdinalIgnoreCase) && a.Path.Equals(t.Path, StringComparison.OrdinalIgnoreCase))
            : ServiceKeyExists(t.Id)).ToList();

        foreach (var t in restored)
        {
            UndoLog.Remove(t);
        }

        var message = result == Elevation.Result.Declined
            ? Strings.Get("S_042851aa1e", "Administrator approval was declined, so nothing was changed.")
            : Strings.F("Audit_restoreDone", "Restored {0} of {1} entry(ies).", restored.Count, targets.Count)
              + (restored.Any(t => t.Kind == AuditKind.Service) ? Strings.Get("Audit_restoreRestart", " Restart Windows for a restored service to appear.") : "");

        return new ReviewResult(message, restored.Count == targets.Count ? NoticeLevel.Success : NoticeLevel.Warning);
    }

    // The backup folder is writable by the user, so a service .reg file is checked before it is imported as administrator.
    private static bool IsRestoreFileTrusted(string folder, RemovalManifestItem item)
    {
        if (item.Kind != AuditKind.Service || item.RegFile is null)
        {
            return true;
        }

        try
        {
            return RemovalBackup.IsServiceRegFileSafe(File.ReadAllText(System.IO.Path.Combine(folder, item.RegFile)), item.Id);
        }
        catch
        {
            return false;
        }
    }

    private static bool ServiceKeyExists(string name)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name);

            return key is not null;
        }
        catch
        {
            return false;
        }
    }

    // Only an empty batch folder (just manifest.json) is cleaned up. Once any backup file exists it stays, because a service that
    // is marked for deletion can still be listed now and vanish at the next restart.
    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.EnumerateFileSystemEntries(folder).All(f => System.IO.Path.GetFileName(f) == RemovalBackup.ManifestFile))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch
        {
        }
    }

    private static async Task<ReviewResult> ChangeAsync(IReadOnlyList<ReviewRow> chosen, bool disable, IProgress<string> progress, CancellationToken ct)
    {
        var undo = UndoLog.Load();
        var scripts = new List<string>();
        var targets = new List<AuditEntry>();

        foreach (var e in chosen.Select(r => r.Payload).OfType<AuditFinding>().Select(f => f.Entry))
        {
            if (disable)
            {
                if (!e.IsEnabled)
                {
                    continue;
                }

                if (AuditActions.DisableScript(e) is not { } s)
                {
                    continue;
                }
                // Remember the original state before touching anything.
                UndoLog.Add(new UndoRecord(e.Kind, e.Id, e.Path, e.DisplayName, e.PreviousStart, DateTime.UtcNow));
                scripts.Add(s); targets.Add(e);
            }
            else
            {
                var u = undo.FirstOrDefault(x => x.Matches(e));

                if (u is null || AuditActions.EnableScript(u) is not { } s)
                {
                    continue;
                }

                scripts.Add(s); targets.Add(e);
            }
        }

        if (targets.Count == 0)
        {
            return new ReviewResult(disable
                ? Strings.Get("S_b819dadc2e", "Nothing to disable: the ticked items are already disabled.")
                : Strings.Get("S_f5bcaca92f", "Nothing to re-enable: only items WinDoctor disabled can be undone here."), NoticeLevel.Info, Rescan: false);
        }

        progress.Report(Strings.Get("S_8bf526df26", "Waiting for administrator approval…"));
        var result = await Elevation.RunPowerShellAsync(string.Join("; ", scripts.Select(s => $"try {{ {s} }} catch {{ }}")), ct);

        // Verify what Windows really did, then keep undo records only for items that are really disabled.
        progress.Report(Strings.Get("S_52326b87ca", "Checking the result…"));
        var after = await SystemAuditReader.ReadAsync(ct);
        var outcome = AuditReconciler.Reconcile(disable, targets, after, UndoLog.Load());

        foreach (var rec in outcome.RecordsToRemove)
        {
            UndoLog.Remove(rec);
        }

        var done = outcome.Changed;
        var message = result == Elevation.Result.Declined
            ? Strings.Get("S_042851aa1e", "Administrator approval was declined, so nothing was changed.")
            : Strings.F("S_a8c61ea91b", "{0} {1} of {2} item(s).", disable ? Strings.Get("Audit_disabledVerb", "Disabled") : Strings.Get("Audit_reenabledVerb", "Re-enabled"), done, targets.Count)
              + (done < targets.Count ? Strings.Get("Audit_refused", " Windows refused the rest.") : "");

        return new ReviewResult(message, done == targets.Count ? NoticeLevel.Success : NoticeLevel.Warning);
    }
}
