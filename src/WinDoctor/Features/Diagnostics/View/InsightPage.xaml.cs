using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Diagnostics;

/// <summary>
/// Shared page for the read-only insight views: Crashes, Disk and battery, Boot time, Network and Restore points.
/// </summary>
public sealed partial class InsightPage : Page
{
    /// <summary>
    /// The model behind the page.
    /// </summary>
    public InsightModel Model { get; private set; } = null!;

    /// <summary>
    /// Loads the insight when the page is opened.
    /// </summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        Model = App.GetService<InsightModelFactory>().Create(e.Parameter is InsightKind k ? k : InsightKind.Crashes);
        InitializeComponent();
        await UiGuard.RunAsync(Model.RefreshAsync, "Insight refresh");
    }

    /// <summary>
    /// Cancels loading when the page is left.
    /// </summary>
    protected override void OnNavigatedFrom(NavigationEventArgs e) => Model.Cancel();

    private void EmptyRefresh_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => Model.RefreshCommand.Execute(null);
}
