using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Startup;

public sealed partial class StartupPage : Page
{
    private readonly IShellActions _shell = App.GetService<IShellActions>();

    public StartupViewModel Vm { get; } = App.GetService<StartupViewModel>();

    public StartupPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await Vm.RefreshAsync();

    private void Refresh_Click(object sender, RoutedEventArgs e) => Vm.RefreshCommand.Execute(null);

    // Shell menu on rows (the program's path travels in the item's Tag).
    private void Reveal_Click(object sender, RoutedEventArgs e) => _shell.OpenLocation(((FrameworkElement)sender).Tag as string);
    private void CopyPath_Click(object sender, RoutedEventArgs e) => _shell.Copy(((FrameworkElement)sender).Tag as string);
    private void Properties_Click(object sender, RoutedEventArgs e) => _shell.ShowProperties(((FrameworkElement)sender).Tag as string);

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is StartupRow row)
        {
            Vm.RemoveCommand.Execute(row);
        }
    }

    private void Toggle_Toggled(object sender, RoutedEventArgs e)
    {
        var sw = (ToggleSwitch)sender;

        if (sw.DataContext is not StartupRow row || sw.IsOn == row.Enabled)
        {
            return;
        }

        if (!Vm.SetEnabled(row, sw.IsOn))
        {
            sw.IsOn = row.Enabled; // revert; Toggled fires again but now matches
        }
    }
}
