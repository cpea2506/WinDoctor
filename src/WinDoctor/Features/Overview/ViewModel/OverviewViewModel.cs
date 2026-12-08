using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Models;

namespace WinDoctor.Features.Overview;

/// <summary>
/// The Overview page: the live health numbers (<see cref="System"/>), the space-freed chart, and the report export.
/// </summary>
public sealed partial class OverviewViewModel : ObservableObject
{
    private const int FreedDays = 14;
    private const double BarMaxHeight = 64;

    private readonly INavigationService _nav;
    private readonly ISettingsService _settings;
    private string? _lastExport;

    /// <summary>
    /// Creates the view model.
    /// </summary>
    public OverviewViewModel(SystemModel system, INavigationService nav, ISettingsService settings)
    {
        System = system;
        _nav = nav;
        _settings = settings;
        // The Scan now button is disabled while checks run.
        system.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemModel.IsRunningChecks))
            {
                ScanNowCommand.NotifyCanExecuteChanged();
            }
        };
    }

    /// <summary>
    /// The system status shown on the page.
    /// </summary>
    public SystemModel System { get; }

    /// <summary>
    /// The bars showing space freed over time.
    /// </summary>
    public BulkCollection<FreedBar> FreedBars { get; } = [];

    /// <summary>
    /// Whether the first-run tip should be shown.
    /// </summary>
    public bool ShowFirstRunTip => !_settings.Current.FirstRunShown;

    [ObservableProperty] public partial string FreedTotalText { get; set; } = "";
    [ObservableProperty] public partial bool HasFreed { get; set; }
    [ObservableProperty] public partial bool HasExport { get; set; }
    [ObservableProperty] public partial string ExportTitle { get; set; } = "";
    [ObservableProperty] public partial string ExportMessage { get; set; } = "";
    [ObservableProperty] public partial NoticeLevel ExportLevel { get; set; } = NoticeLevel.Success;

    /// <summary>
    /// Records that the first-run tip was shown.
    /// </summary>
    public void MarkFirstRunShown()
    {
        _settings.Update(s => s with { FirstRunShown = true });
    }

    /// <summary>
    /// Loads the space-freed history.
    /// </summary>
    public async Task LoadFreedAsync()
    {
        var entries = await Task.Run(() => CleanHistory.Load());
        var days = CleanHistory.PerDay(entries, DateTime.Now, FreedDays);
        var max = Math.Max(1, days.Max(d => d.Bytes));
        FreedBars.ReplaceAll(days.Select(d => new FreedBar(
            d.Bytes == 0 ? 2 : Math.Max(6, BarMaxHeight * d.Bytes / max),
            $"{d.Day:ddd d MMM}: {(d.Bytes == 0 ? Strings.Get("Freed_none", "nothing freed") : FileSize.Format(d.Bytes))}")));
        var total = CleanHistory.Total(entries);
        HasFreed = total > 0;
        FreedTotalText = total > 0 ? Strings.F("S_66003323fd", "{0} freed in total", FileSize.Format(total)) : "";
    }

    [RelayCommand(CanExecute = nameof(CanScan))]
    private Task ScanNowAsync() => System.RunChecksAsync();

    private bool CanScan() => !System.IsRunningChecks;

    [RelayCommand]
    private void GoClean() => _nav.Go("clean");

    [RelayCommand]
    private async Task ExportAsync()
    {
        try
        {
            _lastExport = await System.ExportHtmlAsync();
            ExportLevel = NoticeLevel.Success;
            ExportTitle = Strings.Get("S_f9cd699011", "Report saved");
            ExportMessage = Strings.F("S_b633545a48", "{0}\nIt includes this PC's name. Remove it before sharing if you prefer.", _lastExport);
        }
        catch (Exception ex)
        {
            _lastExport = null;
            ExportLevel = NoticeLevel.Error;
            ExportTitle = Strings.Get("S_2d9e5c6fae", "Could not save the report");
            ExportMessage = ex.Message;
        }

        HasExport = true;
    }

    [RelayCommand]
    private void ShowExport() => ShellActions.OpenLocation(_lastExport);
}
