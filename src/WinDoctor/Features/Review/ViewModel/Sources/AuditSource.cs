using WinDoctor.Core.Audit;
using WinDoctor.Core.Models;
using WinDoctor.Core.Platform;

namespace WinDoctor.Features.Review;

/// <summary>
/// Third-party scheduled tasks and services, unusual ones first. Disabling and re-enabling ask for administrator approval (one prompt),
/// only change the start setting, remember the original state for undo, and are verified by reading the result back.
/// </summary>
public sealed class AuditSource : IReviewSource, ISecondaryActionSource
{
    /// <summary>
    /// The heading of the review list.
    /// </summary>
    public string Title => Strings.Get("S_24b8663c97", "Tasks and services");

    /// <summary>
    /// The explanation shown above the list.
    /// </summary>
    public string Description => Strings.Get("S_a4840764e3", "Scheduled tasks and services that are not from Microsoft, with unusual ones first: a missing program, a temporary-folder location, or new and unsigned. Disabling asks for administrator approval, changes only the start setting (nothing is deleted or stopped now), and is recorded here so you can re-enable it.");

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

            return new ReviewRow
            {
                Title = e.DisplayName,
                Detail = detail,
                Bytes = 0,
                ValueText = off ? Strings.Get("S_f4f4473df8", "Disabled") : f.Level == Severity.Warn ? NeedsLook : Strings.Get("S_45e118d056", "Normal"),
                Payload = f,
            };
        }).ToList();

        return new ReviewScan(rows);
    }

    private static string NeedsLook => Strings.Get("S_ddb0e5f4b5", "Needs a look");

    /// <summary>
    /// Describes the scan in one sentence.
    /// </summary>
    public string Summarize(ReviewScan scan) =>
        scan.Rows.Count == 0
            ? Strings.Get("S_ba3d48080c", "Nothing to review. All clear.")
            : Strings.F("S_ab9379f380", "{0} third-party item(s); {1} need a look.", scan.Rows.Count, scan.Rows.Count(r => r.ValueText == NeedsLook));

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

    private static async Task<ReviewResult> ChangeAsync(IReadOnlyList<ReviewRow> chosen, bool disable, IProgress<string> progress, CancellationToken ct)
    {
        var undo = UndoLog.Load();
        var scripts = new List<string>();
        var targets = new List<AuditEntry>();

        foreach (var e in chosen.Select(r => ((AuditFinding)r.Payload!).Entry))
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
