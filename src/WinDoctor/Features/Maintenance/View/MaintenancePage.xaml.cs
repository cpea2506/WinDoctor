using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Maintenance;

namespace WinDoctor.Features.Maintenance;

public sealed partial class MaintenancePage : Page
{
    public MaintenanceViewModel Vm { get; } = App.GetService<MaintenanceViewModel>();

    public MaintenancePage() => InitializeComponent();

    // The Run button sits inside the item template, so it hands its action (the row's data) to the command.
    private void Run_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is MaintenanceAction action)
        {
            Vm.RunCommand.Execute(action);
        }
    }
}
