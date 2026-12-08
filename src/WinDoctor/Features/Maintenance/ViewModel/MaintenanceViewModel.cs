using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Maintenance;
using WinDoctor.Core.Models;

namespace WinDoctor.Features.Maintenance;

/// <summary>
/// Repair tasks (SFC, DISM, resets). Each one asks for confirmation, then for administrator approval, and only then runs.
/// </summary>
public sealed partial class MaintenanceViewModel(IDialogService dialogs) : ObservableObject
{
    /// <summary>
    /// The maintenance actions that can be run.
    /// </summary>
    public IReadOnlyList<MaintenanceAction> Actions => MaintenanceActions.All;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    public partial bool IsRunning { get; set; }

    [ObservableProperty] public partial string BusyText { get; set; } = "";
    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial string ResultTitle { get; set; } = "";
    [ObservableProperty] public partial string ResultMessage { get; set; } = "";
    [ObservableProperty] public partial NoticeLevel ResultLevel { get; set; } = NoticeLevel.Info;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync(MaintenanceAction? action)
    {
        if (action is null)
        {
            return;
        }

        var go = await dialogs.ConfirmAsync(
            Strings.F("Dialog_question", "{0}?", action.Title),
            Strings.F("S_7eb9ffd917", "{0}\n\nTakes about: {1}.\nWindows will ask for administrator approval.", action.Description, action.Duration),
            Strings.Get("Common_run", "Run"));

        if (!go)
        {
            return;
        }

        IsRunning = true;
        HasResult = false;
        BusyText = Strings.F("S_045a97e2ca", "Running: {0}…", action.Title);

        try
        {
            var outcome = await MaintenanceActions.RunAsync(action);
            ResultLevel = outcome.IsSuccess ? NoticeLevel.Success : NoticeLevel.Warning;
            ResultTitle = action.Title;
            ResultMessage = outcome.Message;
            HasResult = true;
        }
        finally
        {
            IsRunning = false;
        }
    }

    private bool CanRun(MaintenanceAction? action) => !IsRunning;
}
