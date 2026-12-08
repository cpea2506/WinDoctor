using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Reports;

namespace WinDoctor.App.Views;

public sealed partial class ChecksPage : Page
{
    private string? _lastExport;

    public SystemModel Model => SystemModel.Instance;

    public ChecksPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        if (Model.Checks.Count == 0) await Model.RunChecksAsync();
    }

    public bool Pending(bool running) => !running;
    public bool HasResults(string _) => Model.LastResults.Count > 0;
    public Visibility ShowEmpty(string _, bool running) => Model.LastResults.Count == 0 && !running ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ShowBusy(bool running) => running ? Visibility.Visible : Visibility.Collapsed;

    private async void RunChecks_Click(object sender, RoutedEventArgs e) => await Model.RunChecksAsync();

    private void ExportHtml_Click(object sender, RoutedEventArgs e) => Export("html", ReportWriter.ToHtml);
    private void ExportJson_Click(object sender, RoutedEventArgs e) => Export("json", ReportWriter.ToJson);

    private void Export(string ext, Func<IReadOnlyList<WinDoctor.Core.Models.CheckResult>, DateTime, string, string, string> render)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WinDoctor Reports");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"WinDoctor-{DateTime.Now:yyyyMMdd-HHmmss}.{ext}");
            File.WriteAllText(path, render(Model.LastResults, DateTime.Now, Environment.MachineName,
                System.Runtime.InteropServices.RuntimeInformation.OSDescription));
            _lastExport = path;
            ExportBar.Severity = InfoBarSeverity.Success;
            ExportBar.Title = Strings.Get("S_f9cd699011", "Report saved");
            ExportBar.Message = Strings.F("S_b633545a48", "{0}\nIt includes this PC's name. Remove it before sharing if you prefer.", path);
        }
        catch (Exception ex)
        {
            _lastExport = null;
            ExportBar.Severity = InfoBarSeverity.Error;
            ExportBar.Title = Strings.Get("S_2d9e5c6fae", "Could not save the report");
            ExportBar.Message = ex.Message;
        }
        ExportBar.IsOpen = true;
    }

    private void ShowExport_Click(object sender, RoutedEventArgs e)
    {
        if (_lastExport != null && File.Exists(_lastExport))
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastExport}\"") { UseShellExecute = true });
    }
}
