using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace WinDoctor.Features.Overview;

/// <summary>
/// Draws the two sparklines (the only part that needs the controls) and starts and stops live sampling with the section's visibility.
/// </summary>
public sealed partial class OverviewPage : Page, IShowHide
{
    /// <summary>
    /// The view model behind the page.
    /// </summary>
    public OverviewViewModel Vm { get; } = App.GetService<OverviewViewModel>();

    /// <summary>
    /// The live health numbers, exposed directly so XAML paths stay one level deep.
    /// </summary>
    public SystemModel Health => Vm.System;

    /// <summary>
    /// Creates the page.
    /// </summary>
    public OverviewPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => DrawSparklines();
        Loaded += (_, _) => { if (Vm.ShowFirstRunTip) { FirstRunTip.IsOpen = true; } };
    }

    // Live data only while this section is visible. Sections stay alive when hidden, so the host calls these.

    /// <summary>
    /// Starts live sampling and draws the sparklines when the section becomes visible.
    /// </summary>
    public void OnShown()
    {
        Vm.System.HistoryChanged -= DrawSparklines; // idempotent
        Vm.System.HistoryChanged += DrawSparklines;
        Vm.System.StartSampling();
        DrawSparklines();
        _ = Vm.LoadFreedAsync();
    }

    /// <summary>
    /// Stops live sampling when the section is hidden.
    /// </summary>
    public void OnHidden()
    {
        Vm.System.HistoryChanged -= DrawSparklines;
        Vm.System.StopSampling();
    }

    private void FirstRunTip_Action(TeachingTip sender, object args) => sender.IsOpen = false;

    private void FirstRunTip_Closed(TeachingTip sender, TeachingTipClosedEventArgs args) => Vm.MarkFirstRunShown();

    private void DrawSparklines()
    {
        CpuLine.Points = ToPoints(Vm.System.CpuHistory);
        MemLine.Points = ToPoints(Vm.System.MemoryHistory);
    }

    private static PointCollection ToPoints(IReadOnlyList<double> history)
    {
        var points = new PointCollection();

        for (var i = 0; i < history.Count; i++)
        {
            points.Add(new Point(i, 100 - history[i]));
        }

        if (points.Count == 1)
        {
            points.Add(new Point(1, points[0].Y));
        }

        return points;
    }
}
