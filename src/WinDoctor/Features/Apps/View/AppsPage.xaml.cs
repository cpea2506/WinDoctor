using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Apps;

public sealed partial class AppsPage : Page
{
    public AppsViewModel Vm { get; } = App.GetService<AppsViewModel>();

    public AppsPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await Vm.RefreshAsync();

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
