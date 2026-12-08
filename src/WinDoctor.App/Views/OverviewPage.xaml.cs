using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Models;
using Windows.Foundation;

namespace WinDoctor.App.Views;

public sealed partial class OverviewPage : Page, IShowHide
{
    private const int FreedDays = 14;
    private const double BarMaxHeight = 64;

    public SystemModel Model => SystemModel.Instance;

    public OverviewPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => DrawSparklines();
        Loaded += (_, _) => { if (!App.Settings.FirstRunShown) FirstRunTip.IsOpen = true; };
    }

    // Live data only while this section is visible. Sections stay alive when hidden, so the host calls these.
    public void OnShown()
    {
        Model.HistoryChanged -= DrawSparklines; // idempotent
        Model.HistoryChanged += DrawSparklines;
        Model.StartSampling();
        DrawSparklines();
        _ = LoadFreedAsync();
    }

    public void OnHidden()
    {
        Model.HistoryChanged -= DrawSparklines;
        Model.StopSampling();
    }

    private void FirstRunTip_Action(TeachingTip sender, object args) => sender.IsOpen = false;

    private void FirstRunTip_Closed(TeachingTip sender, TeachingTipClosedEventArgs args)
    {
        App.Settings.FirstRunShown = true;
        App.Settings.Save();
    }

    private async void ScanNow_Click(object sender, RoutedEventArgs e) => await Model.RunChecksAsync();
    private void Clean_Click(object sender, RoutedEventArgs e) => App.MainWindow?.ShowAndActivate(Strings.Get("S_6a1cec45ea", "clean"));

    private string? _lastExport;

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _lastExport = await Model.ExportHtmlAsync();
            ExportBar.Severity = InfoBarSeverity.Success;
            ExportBar.Title = Strings.Get("S_f9cd699011", "Report saved");
            ExportBar.Message = Strings.F("S_b633545a48", "{0}\nIt includes this PC's name. Remove it before sharing if you prefer.", _lastExport);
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
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{_lastExport}\"") { UseShellExecute = true });
    }

    public string Pct(double v) => $"{v:0}%";
    public bool Not(bool v) => !v;
    public Visibility NotVisible(bool v) => v ? Visibility.Collapsed : Visibility.Visible;
    public Visibility IsLevel(Severity s, int level) => (int)s == level ? Visibility.Visible : Visibility.Collapsed;
    public string ScoreLabel(string score, string title) => Strings.F("S_6458e5dd17", "Health score {0} out of 100. {1}.", score, title);

    private void DrawSparklines()
    {
        CpuLine.Points = ToPoints(Model.CpuHistory);
        MemLine.Points = ToPoints(Model.MemoryHistory);
    }

    private static PointCollection ToPoints(IReadOnlyList<double> history)
    {
        var points = new PointCollection();
        for (int i = 0; i < history.Count; i++) points.Add(new Point(i, 100 - history[i]));
        if (points.Count == 1) points.Add(new Point(1, points[0].Y));
        return points;
    }

    private async Task LoadFreedAsync()
    {
        var entries = await Task.Run(() => CleanHistory.Load());
        var days = CleanHistory.PerDay(entries, DateTime.Now, FreedDays);
        long max = Math.Max(1, days.Max(d => d.Bytes));
        FreedBars.ItemsSource = days.Select(d => new FreedBar(
            d.Bytes == 0 ? 2 : Math.Max(6, BarMaxHeight * d.Bytes / max),
            $"{d.Day:ddd d MMM}: {(d.Bytes == 0 ? Strings.Get("Freed_none", "nothing freed") : FileSize.Format(d.Bytes))}")).ToList();
        long total = CleanHistory.Total(entries);
        FreedTotalText.Text = total > 0 ? Strings.F("S_66003323fd", "{0} freed in total", FileSize.Format(total)) : "";
        FreedEmptyText.Visibility = total > 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
