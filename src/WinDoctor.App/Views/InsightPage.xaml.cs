using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;

namespace WinDoctor.App.Views;

/// <summary>Shared page for the read-only insight views: Crashes, Disk and battery, Boot time and Network.</summary>
public sealed partial class InsightPage : Page
{
    public InsightModel Model { get; private set; } = new(InsightKind.Crashes);

    public InsightPage() { }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        Model = new InsightModel(e.Parameter is InsightKind k ? k : InsightKind.Crashes);
        InitializeComponent();
        await Model.RefreshAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => Model.Cancel();

    public static Visibility Vis(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    public Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    public bool Not(bool v) => !v;

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await Model.RefreshAsync();
    public Visibility SecondaryVisible() => Model.Kind == InsightKind.Restore ? Visibility.Visible : Visibility.Collapsed;

    private async void Secondary_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("S_3580deaa28", "Create a restore point?"),
            Content = Strings.Get("S_19e15c7009", "Windows asks for administrator approval, then saves a snapshot of system files and settings. It can take a minute. Windows normally allows one new point every 24 hours."),
            PrimaryButtonText = Strings.Get("S_747f10a12a", "Create restore point"),
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await Model.RunSecondaryAsync();
    }

    private async void Action_Click(object sender, RoutedEventArgs e) => await Model.RunActionAsync();
}
