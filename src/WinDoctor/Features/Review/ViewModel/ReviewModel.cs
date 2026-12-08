using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Models;

namespace WinDoctor.Features.Review;

/// <summary>
/// The shared "scan, tick, confirm, remove" list used by Clean, Files, App updates and Tasks and services.
/// This class owns selection, busy state, confirmation and results; the <see cref="IReviewSource"/> owns what is specific to the data.
/// </summary>
public sealed partial class ReviewModel : ObservableObject
{
    private readonly IReviewSource _source;
    private readonly IDialogService _dialogs;
    private readonly ITaskbarService _taskbar;
    private CancellationTokenSource? _cts;

    /// <summary>
    /// Creates the model for a review source.
    /// </summary>
    public ReviewModel(IReviewSource source, IDialogService dialogs, ITaskbarService taskbar)
    {
        _source = source;
        _dialogs = dialogs;
        _taskbar = taskbar;
        Status = Strings.Get("S_c7009ae7dd", "Press Scan to look.");
        ResultMessage = "";
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsScanning))
            {
                _taskbar.SetBusy(IsScanning);
            }

            if (e.PropertyName is nameof(IsBusy) or nameof(HasSelection))
            {
                NotifyCommands();
            }
        };
        Rows.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
            {
                foreach (ReviewRow r in e.NewItems)
                {
                    r.PropertyChanged += OnRowChanged;
                }
            }
        };
    }

    /// <summary>
    /// The page title.
    /// </summary>
    public string Title => _source.Title;

    /// <summary>
    /// The page description.
    /// </summary>
    public string Description => _source.Description;

    /// <summary>
    /// The text of the main action button.
    /// </summary>
    public string ActionText => _source.ActionText;

    /// <summary>
    /// The text of the secondary action button, or empty when there is none.
    /// </summary>
    public string SecondaryText => _source is ISecondaryActionSource secondary ? secondary.SecondaryText : "";

    /// <summary>
    /// Whether a secondary action is offered.
    /// </summary>
    public bool HasSecondary => SecondaryText.Length > 0;

    /// <summary>
    /// The title shown when nothing was found.
    /// </summary>
    public string EmptyTitle => _source.EmptyTitle;

    /// <summary>
    /// The message shown when nothing was found.
    /// </summary>
    public string EmptyMessage => _source.EmptyMessage;

    /// <summary>
    /// Whether any secondary action (restore, re-enable, delete) is offered, which decides whether the "More actions" menu shows.
    /// </summary>
    public bool HasMoreActions => HasRestore || HasSecondary || HasDelete;

    /// <summary>
    /// Whether the list offers a delete action (removing entries for good, after a backup).
    /// </summary>
    public bool HasDelete => _source is IDeleteActionSource;

    /// <summary>
    /// The text of the delete button, or empty when there is none.
    /// </summary>
    public string DeleteText => _source is IDeleteActionSource d ? d.DeleteText : "";

    /// <summary>
    /// Whether the list offers to restore what was deleted.
    /// </summary>
    public bool HasRestore => _source is IRestoreActionSource;

    /// <summary>
    /// The text of the restore button, or empty when there is none.
    /// </summary>
    public string RestoreText => _source is IRestoreActionSource r ? r.RestoreText : "";

    /// <summary>
    /// Whether folders can be dropped onto the page.
    /// </summary>
    public bool AcceptsDrops => _source is IDropTargetSource;

    /// <summary>
    /// A hint about dropping folders, or empty when drops are not accepted.
    /// </summary>
    public string DropHint => AcceptsDrops ? Strings.Get("Drop_hint", "Tip: drag a folder onto this page to include it in the scan.") : "";

    /// <summary>
    /// The rows found by the last scan.
    /// </summary>
    public BulkCollection<ReviewRow> Rows { get; } = [];

    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool HasScanned { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool ShowLoading { get; set; }
    [ObservableProperty] public partial bool IsScanning { get; set; }
    [ObservableProperty] public partial string Status { get; set; }
    [ObservableProperty] public partial string SelectionText { get; set; } = "";
    [ObservableProperty] public partial bool HasSelection { get; set; }
    [ObservableProperty] public partial string ResultMessage { get; set; }
    [ObservableProperty] public partial NoticeLevel ResultSeverity { get; set; } = NoticeLevel.Success;
    [ObservableProperty] public partial bool HasResult { get; set; }

    /// <summary>
    /// The total size of the selected rows.
    /// </summary>
    public long SelectedBytes => Rows.Where(r => r.IsSelected).Sum(r => r.Bytes);

    /// <summary>
    /// The number of selected rows.
    /// </summary>
    public int SelectedCount => Rows.Count(r => r.IsSelected);

    private void OnRowChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReviewRow.IsSelected))
        {
            UpdateSelection();
        }
    }

    private void UpdateSelection()
    {
        HasSelection = SelectedCount > 0;
        SelectionText = !HasSelection ? Strings.Get("S_3d95f46c04", "Nothing selected")
            : !_source.ShowsSize ? Strings.F("S_e5084bffcc", "{0} selected", SelectedCount)
            : Strings.F("S_d153226c18", "{0} selected · {1}", SelectedCount, FileSize.Format(SelectedBytes));
    }

    private void NotifyCommands()
    {
        ScanCommand.NotifyCanExecuteChanged();
        RemoveCommand.NotifyCanExecuteChanged();
        SecondaryCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
    }

    // ---- scanning ----

    /// <summary>
    /// Scans for items to review.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanScan))]
    public async Task ScanAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true; HasResult = false; Status = Strings.Get("S_36c4a06fc2", "Scanning…");
        ShowLoading = Rows.Count == 0; IsEmpty = false; IsScanning = true;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            var progress = new Progress<string>(s => { if (IsBusy) { Status = s; } });
            var scan = await _source.ScanAsync(progress, ct);
            for (var i = 0; i < scan.Rows.Count; i++)
            {
                scan.Rows[i].AutomationId = "ReviewRow_" + (i + 1);
            }

            Rows.ReplaceAll(scan.Rows);

            foreach (var r in scan.Rows)
            {
                r.PropertyChanged += OnRowChanged; // a Reset carries no NewItems, so subscribe here
            }

            HasScanned = true;
            IsEmpty = scan.Rows.Count == 0 && scan.Problem is null;
            Status = scan.Problem ?? _source.Summarize(scan);
            UpdateSelection();
        }
        catch (OperationCanceledException)
        {
            Status = Strings.Get("S_0e33a6eb0e", "Scan cancelled.");
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_d55f05f713", "Scan failed: {0}", ex.Message);
        }
        finally
        {
            IsBusy = false;
            ShowLoading = false;
            IsScanning = false;
        }
    }

    private bool CanScan() => !IsBusy;

    /// <summary>
    /// Cancels a scan in progress.
    /// </summary>
    [RelayCommand]
    public void StopScan() => _cts?.Cancel();

    /// <summary>
    /// Cancels a scan in progress.
    /// </summary>
    public void CancelScan() => _cts?.Cancel();

    /// <summary>
    /// Adds a dropped folder (reading only) and scans again. Removal still goes through the same guards.
    /// </summary>
    public async Task AddRootAsync(string folder)
    {
        if (IsBusy || _source is not IDropTargetSource drop || !drop.AddRoot(folder))
        {
            return;
        }

        await ScanAsync();
    }

    // ---- acting on the ticked rows ----

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task RemoveAsync()
    {
        var title = Strings.F("Dialog_question", "{0}?", ActionText);

        if (!await _dialogs.ConfirmAsync(title, _source.ConfirmBody(SelectedCount, SelectedBytes), ActionText))
        {
            return;
        }

        await RunAsync((rows, progress, ct) => _source.RemoveAsync(rows, progress, ct));
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task SecondaryAsync()
    {
        var title = Strings.F("Dialog_question", "{0}?", SecondaryText);
        var body = Strings.F("S_bd04d9b96f", "{0} item(s) that WinDoctor disabled will be set back to how they were. Windows asks for administrator approval.", SelectedCount);

        if (!await _dialogs.ConfirmAsync(title, body, SecondaryText))
        {
            return;
        }

        if (_source is ISecondaryActionSource secondary)
        {
            await RunAsync((rows, progress, ct) => secondary.SecondaryAsync(rows, progress, ct));
        }
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task DeleteAsync()
    {
        if (_source is not IDeleteActionSource source)
        {
            return;
        }

        var plan = source.PrepareDelete(Rows.Where(r => r.IsSelected).ToList());

        if (plan.Refusal is not null)
        {
            ShowResult(new ReviewResult(plan.Refusal, NoticeLevel.Info, Rescan: false));

            return;
        }

        var title = Strings.F("Dialog_question", "{0}?", source.DeleteText);

        if (!await _dialogs.ConfirmAsync(title, plan.ConfirmBody, source.DeleteText))
        {
            return;
        }

        await RunWithRowsAsync(plan.Rows, source.DeleteAsync);
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task RestoreAsync()
    {
        if (_source is not IRestoreActionSource source)
        {
            return;
        }

        var title = Strings.F("Dialog_question", "{0}?", source.RestoreText);

        if (!await _dialogs.ConfirmAsync(title, source.RestoreConfirmBody(SelectedCount), source.RestoreText))
        {
            return;
        }

        await RunAsync(source.RestoreAsync);
    }

    private bool CanAct() => HasSelection && !IsBusy;

    /// <summary>
    /// Selects or clears every row.
    /// </summary>
    public void SelectAll(bool on)
    {
        foreach (var r in Rows.Where(r => r.IsEnabled))
        {
            r.IsSelected = on;
        }
    }

    private Task RunAsync(Func<IReadOnlyList<ReviewRow>, IProgress<string>, CancellationToken, Task<ReviewResult>> action) =>
        RunWithRowsAsync(Rows.Where(r => r.IsSelected).ToList(), action);

    private async Task RunWithRowsAsync(IReadOnlyList<ReviewRow> chosen, Func<IReadOnlyList<ReviewRow>, IProgress<string>, CancellationToken, Task<ReviewResult>> action)
    {
        if (IsBusy || !HasSelection)
        {
            return;
        }

        IsBusy = true; HasResult = false;
        ReviewResult result;

        try
        {
            var progress = new Progress<string>(s => Status = s);
            // An action is not tied to page navigation: deleting must not stop half way because the user looked elsewhere.
            result = await action(chosen, progress, CancellationToken.None);
        }
        catch (Exception ex)
        {
            result = new ReviewResult(Strings.F("S_e2ace6b4d0", "Could not finish: {0}", ex.Message), NoticeLevel.Error);
        }
        finally
        {
            IsBusy = false;
        }

        ShowResult(result);

        if (result.Rescan)
        {
            // Look again so the list reflects what changed, but keep the message the user is reading.
            var msg = ResultMessage; var sev = ResultSeverity;
            await ScanAsync();
            ResultMessage = msg; ResultSeverity = sev; HasResult = true;
        }
    }

    private void ShowResult(ReviewResult r)
    {
        ResultMessage = r.Message;
        ResultSeverity = r.Level;
        HasResult = true;
    }
}
