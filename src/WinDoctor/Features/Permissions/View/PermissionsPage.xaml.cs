using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Permissions;

/// <summary>
/// The page listing which apps use privacy-sensitive capabilities.
/// </summary>
public sealed partial class PermissionsPage : Page
{
    /// <summary>
    /// The view model behind the page.
    /// </summary>
    public PermissionsViewModel Vm { get; } = App.GetService<PermissionsViewModel>();

    /// <summary>
    /// Creates the page.
    /// </summary>
    public PermissionsPage() => InitializeComponent();

    /// <summary>
    /// Loads the permissions each time the page is shown.
    /// </summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e) => await UiGuard.RunAsync(Vm.LoadAsync, "Permissions load");

    private void OpenPrivacy_Click(object sender, RoutedEventArgs e) => Vm.OpenPrivacyCommand.Execute(null);
}
