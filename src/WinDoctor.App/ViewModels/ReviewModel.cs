using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using WinDoctor.Core.Duplicates;
using WinDoctor.Core.Updates;
using WinDoctor.Core.Audit;
using WinDoctor.Core.Leftovers;
using WinDoctor.Core.Platform;

namespace WinDoctor.App.ViewModels;

public enum ReviewKind { Clean, Downloads, LargeOld, Leftovers, Developer, Duplicates, Browsers, Updates, Audit }

/// <summary>One row the user can tick. Payload carries the thing to act on.</summary>
public sealed partial class ReviewRow : ObservableObject
{
    [ObservableProperty] private bool _isSelected;

    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required long Bytes { get; init; }
    public string? Path { get; init; }
    public bool IsEnabled { get; init; } = true;
    public object? Payload { get; init; }
    /// <summary>Shown instead of the size when set (for example "1.2 -> 1.3" for an app update).</summary>
    public string? ValueText { get; init; }
    public string SizeText => ValueText ?? FileSize.Format(Bytes);
    public bool HasPath => Path != null;
}

/// <summary>Scan, tick, confirm, remove: shared by Clean, Downloads and Large &amp; old.</summary>
public sealed partial class ReviewModel : ObservableObject
{
    private readonly ReviewKind _kind;
    private CancellationTokenSource? _cts;

    public ReviewModel(ReviewKind kind)
    {
        _kind = kind;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsScanning)) Platform.TaskbarButton.SetBusy(IsScanning);
        };
        (Title, Description, ActionText) = kind switch
        {
            ReviewKind.Clean => (Strings.Get("S_fa893d87e1", "Clean"), Strings.Get("S_26410f9182", "Temporary files and caches that Windows and your apps rebuild when needed. These are deleted permanently."), Strings.Get("S_43d8dd528e", "Clean selected")),
            ReviewKind.Downloads => (Strings.Get("S_a862c2b21b", "Downloads"), Strings.F("S_31aa132fa1", "Items in Downloads that you have not touched for {0} days. They go to the Recycle Bin, so you can restore them.", DownloadsAudit.StaleDays), Strings.Get("S_9176708b1e", "Move to Recycle Bin")),
            ReviewKind.Leftovers => (Strings.Get("S_79dfeb52ec", "Leftovers"), Strings.F("S_bb2ba641cc", "App data folders with no matching installed app, untouched for {0} days. This is a best guess, so check each one. They go to the Recycle Bin.", LeftoverFinder.MinAgeDays), Strings.Get("S_9176708b1e", "Move to Recycle Bin")),
            ReviewKind.Duplicates => (Strings.Get("S_889a9cca7b", "Duplicates"), Strings.F("S_bb47592474", "Identical files in your personal folders (at least {0} KB). The oldest copy of each is kept and not listed. Program and package folders (node_modules, .git, PowerShell modules, build output) are skipped. Ticked copies go to the Recycle Bin, so you can restore them.", DuplicateFinder.DefaultMinBytes / 1024), Strings.Get("S_9176708b1e", "Move to Recycle Bin")),
            ReviewKind.Browsers => (Strings.Get("S_029b916890", "Browser cache"), Strings.Get("S_fb353a78c4", "Cached web content for Edge, Chrome, Brave and Firefox. Cookies, history, passwords and extensions are not touched. The browser must be closed. Deleted permanently; browsers rebuild it."), Strings.Get("S_43d8dd528e", "Clean selected")),
            ReviewKind.Audit => (Strings.Get("S_24b8663c97", "Tasks and services"), Strings.Get("S_a4840764e3", "Scheduled tasks and services that are not from Microsoft, with unusual ones first: a missing program, a temporary-folder location, or new and unsigned. Disabling asks for administrator approval, changes only the start setting (nothing is deleted or stopped now), and is recorded here so you can re-enable it."), Strings.Get("S_bdc16fe158", "Disable selected")),
            ReviewKind.Updates => (Strings.Get("S_16213f85d7", "App updates"), Strings.Get("S_171a9ce999", "Apps with a newer version in the Windows Package Manager (winget). Tick the ones to update. Some installers ask for administrator approval or close the app first."), Strings.Get("S_45f73b8dc9", "Update selected")),
            ReviewKind.Developer => (Strings.Get("S_eb5c1e6a20", "Developer data"), Strings.Get("S_05c6be1f56", "Package and build caches (NuGet, npm, pip, Gradle, Cargo, VS Code). Tools download them again when needed, so the next build is slower. Deleted permanently."), Strings.Get("S_43d8dd528e", "Clean selected")),
            _ => (Strings.Get("S_9c6b5bc8fb", "Large and old"), Strings.F("S_19d190d99f", "Files over {0} MB in your personal folders, untouched for {1} days. They go to the Recycle Bin.", LargeOldFiles.MinBytes / (1024 * 1024), LargeOldFiles.MinAgeDays), Strings.Get("S_9176708b1e", "Move to Recycle Bin")),
        };
        IsDeletePermanent = kind is ReviewKind.Clean or ReviewKind.Developer or ReviewKind.Browsers;
        EmptyTitle = kind switch
        {
            ReviewKind.Clean => Strings.Get("S_9012295c16", "Nothing to clean"),
            ReviewKind.Downloads => Strings.Get("S_bb57e0ee9c", "Downloads is tidy"),
            ReviewKind.Leftovers => Strings.Get("S_5e90064fab", "No leftovers found"),
            ReviewKind.Developer => Strings.Get("S_22496df956", "No developer caches found"),
            ReviewKind.Duplicates => Strings.Get("S_9ca6c2899f", "No duplicates found"),
            ReviewKind.Browsers => Strings.Get("S_806992662d", "No browser caches found"),
            ReviewKind.Updates => Strings.Get("S_f518031748", "Everything is up to date"),
            ReviewKind.Audit => Strings.Get("S_93be468085", "No third-party tasks or services"),
            _ => Strings.Get("S_6f1f9b4fa2", "No large old files"),
        };
        EmptyMessage = kind switch
        {
            ReviewKind.Clean => Strings.Get("S_461b8cd5d0", "Temporary files and caches are already small. Scan again later."),
            ReviewKind.Downloads => Strings.Get("S_23f6ce793f", "Nothing in Downloads has gone untouched long enough to suggest."),
            ReviewKind.Leftovers => Strings.Get("S_a1b01ad97a", "Every app data folder matches an installed app or is too recent to flag."),
            ReviewKind.Developer => Strings.Get("S_85d79165b3", "None of the supported tools has a cache here, or they are already empty."),
            ReviewKind.Duplicates => Strings.Get("S_4b9794fc01", "No two files in your personal folders have identical content."),
            ReviewKind.Browsers => Strings.Get("S_aed3c5d02c", "No supported browser profile was found, or the caches are already empty."),
            ReviewKind.Updates => Strings.Get("S_a6d4852fa6", "winget did not find newer versions of your installed apps."),
            ReviewKind.Audit => Strings.Get("S_e5869f379e", "Every scheduled task and service on this PC is from Microsoft."),
            _ => Strings.Get("S_e0a7cc4b95", "No big files have sat untouched in your personal folders."),
        };
        Status = Strings.Get("S_c7009ae7dd", "Press Scan to look.");
        ResultMessage = "";
        Rows.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null) foreach (ReviewRow r in e.NewItems) r.PropertyChanged += OnRowChanged;
        };
    }

    public string Title { get; }
    public string Description { get; }
    public string ActionText { get; }
    public bool IsDeletePermanent { get; }
    /// <summary>Optional second action (only on the audit page: undo).</summary>
    public string SecondaryText => _kind == ReviewKind.Audit ? Strings.Get("S_576f304085", "Re-enable selected") : "";
    public bool HasSecondary => SecondaryText.Length > 0;
    public string EmptyTitle { get; }
    public string EmptyMessage { get; }
    public BulkCollection<ReviewRow> Rows { get; } = [];

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasScanned;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _showLoading;
    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private string _status;
    [ObservableProperty] private string _selectionText = "";
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _resultMessage;
    [ObservableProperty] private InfoBarSeverity _resultSeverity = InfoBarSeverity.Success;
    [ObservableProperty] private bool _hasResult;

    public long SelectedBytes => Rows.Where(r => r.IsSelected).Sum(r => r.Bytes);
    public int SelectedCount => Rows.Count(r => r.IsSelected);

    private void OnRowChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReviewRow.IsSelected)) UpdateSelection();
    }

    private void UpdateSelection()
    {
        HasSelection = SelectedCount > 0;
        SelectionText = !HasSelection ? Strings.Get("S_3d95f46c04", "Nothing selected")
            : _kind == ReviewKind.Updates ? Strings.F("S_e5084bffcc", "{0} selected", SelectedCount)
            : Strings.F("S_d153226c18", "{0} selected · {1}", SelectedCount, FileSize.Format(SelectedBytes));
    }

    public void SelectAll(bool on)
    {
        foreach (var r in Rows.Where(r => r.IsEnabled)) r.IsSelected = on;
    }

    public async Task ScanAsync()
    {
        if (IsBusy) return;
        IsBusy = true; HasResult = false; Status = Strings.Get("S_36c4a06fc2", "Scanning…");
        ShowLoading = Rows.Count == 0; IsEmpty = false; IsScanning = true;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            var progress = new Progress<string>(s => { if (IsBusy) Status = s; });
            var rows = _kind == ReviewKind.Updates ? await BuildUpdateRowsAsync(ct) : _kind == ReviewKind.Audit ? await BuildAuditRowsAsync(ct) : await Task.Run(() => BuildRows(ct, progress), ct);
            Rows.ReplaceAll(rows);
            foreach (var r in rows) r.PropertyChanged += OnRowChanged; // a Reset carries no NewItems, so subscribe here
            HasScanned = true;
            IsEmpty = rows.Count == 0 && !(_kind == ReviewKind.Updates && _updateProblem != null);
            long total = rows.Where(r => r.IsEnabled).Sum(r => r.Bytes);
            Status = _kind == ReviewKind.Updates && _updateProblem != null ? _updateProblem
                : rows.Count == 0 ? Strings.Get("S_ba3d48080c", "Nothing to review. All clear.")
                : _kind == ReviewKind.Updates ? Strings.F("S_c56acb936f", "{0} update(s) available.", rows.Count)
                : _kind == ReviewKind.Audit ? Strings.F("S_ab9379f380", "{0} third-party item(s); {1} need a look.", rows.Count, rows.Count(r => r.ValueText == "Needs a look"))
                : Strings.F("S_cc632a80bd", "{0} can be freed across {1} item(s).", FileSize.Format(total), rows.Count(r => r.IsEnabled));
            UpdateSelection();
        }
        catch (OperationCanceledException) { Status = Strings.Get("S_0e33a6eb0e", "Scan cancelled."); }
        catch (Exception ex) { Status = Strings.F("S_d55f05f713", "Scan failed: {0}", ex.Message); }
        finally { IsBusy = false; ShowLoading = false; IsScanning = false; }
    }

    public void CancelScan() => _cts?.Cancel();

    private IReadOnlyList<DuplicateSet> _dupSets = [];
    private readonly List<string> _extraRoots = [];

    /// <summary>Large files and duplicates can also scan a folder the user drops on the page.</summary>
    public bool AcceptsDrops => _kind is ReviewKind.Duplicates or ReviewKind.LargeOld;

    public string DropHint => AcceptsDrops ? Strings.Get("Drop_hint", "Tip: drag a folder onto this page to include it in the scan.") : "";

    private IEnumerable<string> ScanRoots() => KnownFolders.PersonalFolders().Concat(_extraRoots);

    /// <summary>Adds a dropped folder (reading only) and scans again. Removal still goes through the same guards, which only accept files inside your profile.</summary>
    public async Task AddRootAsync(string folder)
    {
        if (!AcceptsDrops || !Directory.Exists(folder) || _extraRoots.Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
        _extraRoots.Add(folder);
        await ScanAsync();
    }
    private string? _updateProblem;

    private static bool Same(AuditEntry e, UndoRecord u) =>
        e.Kind == u.Kind && e.Id.Equals(u.Id, StringComparison.OrdinalIgnoreCase) && e.Path.Equals(u.Path, StringComparison.OrdinalIgnoreCase);

    private async Task<List<ReviewRow>> BuildAuditRowsAsync(CancellationToken ct)
    {
        var entries = await SystemAuditReader.ReadAsync(ct);
        var undo = UndoLog.Load();
        return AuditRules.Rank(entries, DateTime.UtcNow).Select(f =>
        {
            var e = f.Entry;
            var u = undo.FirstOrDefault(x => Same(e, x));
            bool off = !e.IsEnabled;
            string detail = $"{(e.Kind == AuditKind.Task ? Strings.Get("Audit_kindTask", "Scheduled task") : Strings.Get("Audit_kindService", "Service"))} · {(e.Command.Length > 0 ? e.Command : Strings.Get("Audit_noProgram", "no program listed"))}";
            if (f.Reasons.Count > 0) detail += " · " + string.Join(" ", f.Reasons);
            if (u != null && off) detail += Strings.F("S_09484393d6", " · Disabled by WinDoctor on {0:d MMM yyyy}. Tick it and press Re-enable to undo.", u.AtUtc.ToLocalTime());
            return new ReviewRow
            {
                Title = e.DisplayName,
                Detail = detail,
                Bytes = 0,
                ValueText = off ? Strings.Get("S_f4f4473df8", "Disabled") : f.Level == Core.Models.Severity.Warn ? Strings.Get("S_ddb0e5f4b5", "Needs a look") : Strings.Get("S_45e118d056", "Normal"),
                Payload = f,
            };
        }).ToList();
    }

    private async Task<List<ReviewRow>> BuildUpdateRowsAsync(CancellationToken ct)
    {
        var r = await WingetUpgrades.ListAsync(ct);
        _updateProblem = r.Status == WingetStatus.Ok ? null : r.Message;
        return r.Packages.Select(p => new ReviewRow
        {
            Title = p.Name,
            Detail = p.NeedsExplicitTarget ? Strings.F("S_68365ba237", "{0} · winget lists this one separately (pinned or version not detected); it can still be updated by name", p.Id) : p.Id,
            Bytes = 0,
            ValueText = p.Available.Length > 0 ? $"{p.Version} → {p.Available}" : p.Version,
            Payload = p,
        }).ToList();
    }

    private List<ReviewRow> BuildRows(CancellationToken ct, IProgress<string> progress)
    {
        switch (_kind)
        {
            case ReviewKind.Duplicates:
                var scan = DuplicateFinder.Find(ScanRoots(), DuplicateFinder.DefaultMinBytes, progress, ct);
                _dupSets = scan.Sets;
                return scan.Sets.SelectMany(s => s.Extras.Select(f => new ReviewRow
                {
                    Title = System.IO.Path.GetFileName(f.Path),
                    Detail = Strings.F("S_7d0340d63c", "{0} · same as {1}", f.Path, s.Keeper.Path),
                    Bytes = f.Bytes,
                    Path = f.Path,
                    Payload = f,
                })).ToList();

            case ReviewKind.Browsers:
                var profiles = BrowserCaches.FindProfiles(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
                return BrowserCaches.Targets(profiles).Select(t =>
                {
                    ct.ThrowIfCancellationRequested();
                    progress.Report(Strings.F("S_944f377a2a", "Checking {0}…", t.Title));
                    var c = CleanRules.Scan(t);
                    var mine = profiles.Where(p => t.Title.StartsWith(p.Browser, StringComparison.Ordinal)).ToList();
                    int ext = mine.Sum(p => p.Extensions.Count);
                    string extText = ext > 0 ? Strings.F("S_cf3d43c73b", " {0} extension(s) installed: {1}{2}.", ext, string.Join(", ", mine.SelectMany(p => p.Extensions).Take(6)), (ext > 6 ? ", …" : "")) : "";
                    bool usable = c.SkipReason == null;
                    return new ReviewRow
                    {
                        Title = t.Title,
                        Detail = (usable ? t.Description : $"{t.Description} {c.SkipReason}") + extText,
                        Bytes = c.Bytes,
                        IsEnabled = usable,
                        Payload = c,
                    };
                }).Where(r => !r.IsEnabled || ((CleanCandidate)r.Payload!).Children.Count > 0).OrderByDescending(r => r.Bytes).ToList();

            case ReviewKind.Leftovers:
                var nowL = DateTime.UtcNow;
                return LeftoverFinder.Scan(nowL, ct: ct).Select(l => new ReviewRow
                {
                    Title = l.Name,
                    Detail = Strings.F("S_59b0a6fcbf", "{0} · last changed {1} days ago", l.Path, (int)(nowL - l.LastWriteUtc).TotalDays),
                    Bytes = l.Bytes,
                    Path = l.Path,
                    Payload = l,
                }).ToList();

            case ReviewKind.Clean:
            case ReviewKind.Developer:
                return (_kind == ReviewKind.Clean ? CleanRules.Defaults() : CleanRules.DeveloperTargets()).Select(t =>
                {
                    ct.ThrowIfCancellationRequested();
                    progress.Report(Strings.F("S_944f377a2a", "Checking {0}…", t.Title));
                    var c = CleanRules.Scan(t);
                    bool usable = c.SkipReason == null;
                    return new ReviewRow
                    {
                        Title = t.Title,
                        Detail = usable ? $"{t.Description}{(t.RequiresAdmin ? Strings.Get("Review_needsAdmin", " (asks for administrator approval)") : "")}" : $"{t.Description} {c.SkipReason}",
                        Bytes = c.Bytes,
                        IsEnabled = usable,
                        Payload = c,
                    };
                }).Where(r => !r.IsEnabled || ((CleanCandidate)r.Payload!).Children.Count > 0).OrderByDescending(r => r.Bytes).ToList();

            case ReviewKind.Downloads:
                var now = DateTime.UtcNow;
                return DownloadsAudit.Scan(KnownFolders.Downloads, now).Select(d => new ReviewRow
                {
                    Title = d.Name,
                    Detail = Strings.F("S_4630c36deb", "{0}, last used {1} days ago", d.Kind, d.AgeDays(now)),
                    Bytes = d.Bytes,
                    Path = d.Path,
                    Payload = d,
                }).ToList();

            default:
                var nowU = DateTime.UtcNow;
                return LargeOldFiles.Scan(ScanRoots().Distinct(StringComparer.OrdinalIgnoreCase), nowU, ct: ct)
                    .Select(f => new ReviewRow
                    {
                        Title = f.Name,
                        Detail = Strings.F("S_32ab66fdf7", "{0} · untouched {1} days", f.Path, (int)(nowU - f.ModifiedUtc).TotalDays),
                        Bytes = f.Bytes,
                        Path = f.Path,
                        Payload = f,
                    }).ToList();
        }
    }

    /// <summary>What the confirmation dialog tells the user, specific to what is about to happen.</summary>
    public string ConfirmBody()
    {
        if (_kind == ReviewKind.Audit)
            return Strings.F("S_8c638fd098", "{0} item(s) will be set to disabled. Windows asks for administrator approval. Nothing is deleted, and a running service keeps running until the next restart. You can undo this with Re-enable selected.", SelectedCount);
        if (_kind == ReviewKind.Updates)
            return Strings.F("S_4ba8ef51d4", "{0} app(s) will be updated through winget. Installers may ask for administrator approval or close the app.", SelectedCount);
        string what = IsDeletePermanent
            ? Strings.Get("S_dbcf575531", "These files are deleted permanently. Apps and Windows rebuild them when needed.")
            : Strings.Get("S_5e398859e9", "They are moved to the Recycle Bin, so you can restore them.");
        return Strings.F("S_4491fdcf88", "{0} item(s), {1}.\n{2}", SelectedCount, FileSize.Format(SelectedBytes), what);
    }

    public async Task RemoveSelectedAsync()
    {
        if (IsBusy || !HasSelection) return;
        IsBusy = true; HasResult = false;
        try
        {
            var chosen = Rows.Where(r => r.IsSelected).ToList();
            if (_kind == ReviewKind.Updates)
            {
                await UpdateSelectedAsync(chosen);
                return;
            }
            if (_kind == ReviewKind.Audit)
            {
                await ChangeAuditAsync(chosen, disable: true);
                return;
            }

            var items = chosen.Where(r => r.Path != null).Select(r => (r.Path!, r.Bytes));
            var extraNotes = new List<string>();
            if (_kind == ReviewKind.Duplicates)
            {
                // Whatever the user ticked, one copy of every set stays.
                var (allowed, notes) = DuplicateFinder.EnforceKeeper(_dupSets, chosen.Select(r => r.Path!));
                var allowedSet = new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase);
                items = chosen.Where(r => allowedSet.Contains(r.Path!)).Select(r => (r.Path!, r.Bytes));
                extraNotes.AddRange(notes);
            }

            CleanOutcome outcome = _kind switch
            {
                ReviewKind.Clean or ReviewKind.Developer or ReviewKind.Browsers =>
                    await Cleaner.CleanAsync(chosen.Select(r => (CleanCandidate)r.Payload!)),
                ReviewKind.Leftovers =>
                    await Cleaner.RecycleAsync(items, p => DeletionGuard.RejectLeftover(p, Core.Leftovers.LeftoverFinder.Roots())),
                _ => await Cleaner.RecycleAsync(items, KnownFolders.UserProfile),
            };

            // Real history for the Overview chart: only what was actually removed.
            CleanHistory.Add(new CleanEntry(DateTime.UtcNow, outcome.FreedBytes, outcome.Removed, Title));

            string verb = IsDeletePermanent ? Strings.Get("Review_cleaned", "Cleaned") : Strings.Get("S_e0887c7ba8", "Moved to Recycle Bin:");
            ResultMessage = Strings.F("S_d24eaa9dbc", "{0} {1} ({2} item(s)).", verb, FileSize.Format(outcome.FreedBytes), outcome.Removed);
            var allNotes = outcome.Notes.Concat(extraNotes).ToList();
            if (allNotes.Count > 0) ResultMessage += " " + string.Join(" ", allNotes.Take(2));
            ResultSeverity = outcome.Failed > 0 || outcome.AdminDeclined ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
            HasResult = true;
        }
        catch (Exception ex)
        {
            ResultMessage = Strings.F("S_e2ace6b4d0", "Could not finish: {0}", ex.Message);
            ResultSeverity = InfoBarSeverity.Error;
            HasResult = true;
        }
        finally { IsBusy = false; }
        await ScanAsync_KeepResult();
    }

    /// <summary>Re-enables ticked items that WinDoctor disabled earlier.</summary>
    public async Task ReenableSelectedAsync()
    {
        if (IsBusy || _kind != ReviewKind.Audit) return;
        IsBusy = true; HasResult = false;
        try { await ChangeAuditAsync(Rows.Where(r => r.IsSelected).ToList(), disable: false); }
        catch (Exception ex) { ResultMessage = Strings.F("S_e2ace6b4d0", "Could not finish: {0}", ex.Message); ResultSeverity = InfoBarSeverity.Error; HasResult = true; IsBusy = false; }
    }

    private async Task ChangeAuditAsync(List<ReviewRow> chosen, bool disable)
    {
        var undo = UndoLog.Load();
        var entries = chosen.Select(r => ((AuditFinding)r.Payload!).Entry).ToList();
        var scripts = new List<string>();
        var targets = new List<AuditEntry>();
        foreach (var e in entries)
        {
            if (disable)
            {
                if (!e.IsEnabled) continue;
                if (AuditActions.DisableScript(e) is not { } s) continue;
                // Remember the original state before touching anything.
                UndoLog.Add(new UndoRecord(e.Kind, e.Id, e.Path, e.DisplayName, e.PreviousStart, DateTime.UtcNow));
                scripts.Add(s); targets.Add(e);
            }
            else
            {
                var u = undo.FirstOrDefault(x => Same(e, x));
                if (u == null || AuditActions.EnableScript(u) is not { } s) continue;
                scripts.Add(s); targets.Add(e);
            }
        }
        if (targets.Count == 0)
        {
            ResultMessage = disable ? Strings.Get("S_b819dadc2e", "Nothing to disable: the ticked items are already disabled.") : Strings.Get("S_f5bcaca92f", "Nothing to re-enable: only items WinDoctor disabled can be undone here.");
            ResultSeverity = InfoBarSeverity.Informational; HasResult = true; IsBusy = false;
            return;
        }

        Status = Strings.Get("S_8bf526df26", "Waiting for administrator approval…");
        var result = await Elevation.RunPowerShellAsync(string.Join("; ", scripts.Select(s => Strings.F("S_a5997f5549", "try {{ {0} }} catch {{ }}", s))));

        // Verify what Windows really did, then keep undo records only for items that are really disabled.
        Status = Strings.Get("S_52326b87ca", "Checking the result…");
        var after = await SystemAuditReader.ReadAsync();
        int done = 0;
        foreach (var t in targets)
        {
            var now = after.FirstOrDefault(a => a.Kind == t.Kind && a.Id.Equals(t.Id, StringComparison.OrdinalIgnoreCase) && a.Path.Equals(t.Path, StringComparison.OrdinalIgnoreCase));
            bool changed = disable ? now is { IsEnabled: false } : now is { IsEnabled: true };
            if (changed) done++;
            var rec = UndoLog.Load().FirstOrDefault(x => Same(t, x));
            if (rec != null && ((disable && !changed) || (!disable && changed))) UndoLog.Remove(rec);
        }
        ResultMessage = result == Elevation.Result.Declined
            ? Strings.Get("S_042851aa1e", "Administrator approval was declined, so nothing was changed.")
            : Strings.F("S_a8c61ea91b", "{0} {1} of {2} item(s).", (disable ? Strings.Get("Audit_disabledVerb", "Disabled") : Strings.Get("Audit_reenabledVerb", "Re-enabled")), done, targets.Count) + (done < targets.Count ? Strings.Get("Audit_refused", " Windows refused the rest.") : "");
        ResultSeverity = done == targets.Count ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        HasResult = true;
        IsBusy = false;
        await ScanAsync_KeepResult();
    }

    private async Task UpdateSelectedAsync(List<ReviewRow> chosen)
    {
        int ok = 0, failed = 0, n = 0;
        var failedNames = new List<string>();
        foreach (var row in chosen)
        {
            var pkg = (WingetPackage)row.Payload!;
            Status = Strings.F("S_2a66d65d1c", "Updating {0} ({1} of {2})…", pkg.Name, ++n, chosen.Count);
            int code = await WingetUpgrades.UpgradeAsync(pkg.Id);
            if (code == 0) ok++; else { failed++; failedNames.Add(pkg.Name); }
        }
        ResultMessage = failed == 0
            ? Strings.F("S_6ecdb6c822", "Updated {0} app(s).", ok)
            : Strings.F("S_d5a931b663", "Updated {0} app(s). {1} did not finish ({2}). They may be open, or need administrator approval; try again after closing them.", ok, failed, string.Join(", ", failedNames.Take(3)));
        ResultSeverity = failed == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        HasResult = true;
        IsBusy = false;
        await ScanAsync_KeepResult();
    }

    private async Task ScanAsync_KeepResult()
    {
        var msg = ResultMessage; var sev = ResultSeverity;
        await ScanAsync();
        ResultMessage = msg; ResultSeverity = sev; HasResult = true;
    }
}
