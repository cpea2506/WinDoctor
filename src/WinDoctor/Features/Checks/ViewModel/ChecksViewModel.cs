using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;

namespace WinDoctor.Features.Checks;

/// <summary>
/// The Checks page: run the health checks and save the result as a web page or data file.
/// </summary>
public sealed partial class ChecksViewModel : ObservableObject
{
    private readonly IShellActions _shell;
    private string? _lastExport;

    /// <summary>
    /// Creates the view model for the checks page.
    /// </summary>
    public ChecksViewModel(SystemModel system, IShellActions shell)
    {
        System = system;
        _shell = shell;
        system.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SystemModel.IsRunningChecks) or nameof(SystemModel.ChecksSummary))
            {
                RunChecksCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(HasResults));
                OnPropertyChanged(nameof(ShowEmpty));
            }
        };
    }

    /// <summary>
    /// Gets the shared system model.
    /// </summary>
    public SystemModel System { get; }

    /// <summary>
    /// Gets whether any check results are available.
    /// </summary>
    public bool HasResults => System.LastResults.Count > 0;

    /// <summary>
    /// The empty state shows before the first run, never while checks are running.
    /// </summary>
    public bool ShowEmpty => !HasResults && !System.IsRunningChecks;

    [ObservableProperty] public partial bool HasExport { get; set; }
    [ObservableProperty] public partial string ExportTitle { get; set; } = "";
    [ObservableProperty] public partial string ExportMessage { get; set; } = "";
    [ObservableProperty] public partial NoticeLevel ExportLevel { get; set; } = NoticeLevel.Success;

    /// <summary>
    /// Runs the checks the first time the page opens.
    /// </summary>
    public async Task EnsureCheckedAsync()
    {
        if (System.Checks.Count == 0)
        {
            await System.RunChecksAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RunChecksAsync() => System.RunChecksAsync();

    private bool CanRun() => !System.IsRunningChecks;

    [RelayCommand]
    private void ExportHtml() => Export("html", ReportWriter.ToHtml);

    [RelayCommand]
    private void ExportJson() => Export("json", ReportWriter.ToJson);

    private void Export(string ext, Func<IReadOnlyList<CheckResult>, DateTime, string, string, string> render)
    {
        try
        {
            var content = render(System.LastResults, DateTime.Now, Environment.MachineName,
                global::System.Runtime.InteropServices.RuntimeInformation.OSDescription);
            _lastExport = ReportStore.Save(content, ext, DateTime.Now);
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
    private void ShowExport() => _shell.OpenLocation(_lastExport);
}
