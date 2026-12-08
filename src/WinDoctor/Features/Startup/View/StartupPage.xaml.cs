using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Startup;

/// <summary>
/// Lists the programs that start with Windows.
/// </summary>
public sealed partial class StartupPage : Page
{
    private readonly IShellActions _shell = App.GetService<IShellActions>();

    /// <summary>
    /// The view model behind the page.
    /// </summary>
    public StartupViewModel Vm { get; } = App.GetService<StartupViewModel>();

    /// <summary>
    /// Creates the page.
    /// </summary>
    public StartupPage() => InitializeComponent();

    /// <summary>
    /// Reloads the startup list when the page is opened.
    /// </summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e) => await UiGuard.RunAsync(Vm.RefreshAsync, "Startup refresh");

    private void Refresh_Click(object sender, RoutedEventArgs e) => Vm.RefreshCommand.Execute(null);

    // Shell menu on rows (the program's path travels in the item's Tag).
    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            _shell.OpenLocation(path);
        }
    }
    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string text })
        {
            _shell.Copy(text);
        }
    }
    private void Properties_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            _shell.ShowProperties(path);
        }
    }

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
