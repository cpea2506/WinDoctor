using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Maintenance;

namespace WinDoctor.Features.Maintenance;

/// <summary>
/// The page for maintenance tasks.
/// </summary>
public sealed partial class MaintenancePage : Page
{
    /// <summary>
    /// Gets the view model for this page.
    /// </summary>
    public MaintenanceViewModel Vm { get; } = App.GetService<MaintenanceViewModel>();

    /// <summary>
    /// Creates the page.
    /// </summary>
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
