using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Apps;

/// <summary>
/// The page listing installed apps.
/// </summary>
public sealed partial class AppsPage : Page
{
    /// <summary>
    /// The view model behind the page.
    /// </summary>
    public AppsViewModel Vm { get; } = App.GetService<AppsViewModel>();

    /// <summary>
    /// Creates the page.
    /// </summary>
    public AppsPage() => InitializeComponent();

    /// <summary>
    /// Refreshes the app list each time the page is shown.
    /// </summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e) => await UiGuard.RunAsync(Vm.RefreshAsync, "Apps refresh");

    private void ClearSearch_Click(object sender, RoutedEventArgs e) => Vm.ClearSearchCommand.Execute(null);

    // The Uninstall button sits inside the item template, so it hands its row to the command.
    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is AppRow row)
        {
            Vm.UninstallCommand.Execute(row);
        }
    }
}
