using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.App.Features.Permissions;

public sealed partial class PermissionsPage : Page
{
    public PermissionsViewModel Vm { get; } = App.GetService<PermissionsViewModel>();

    public PermissionsPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await Vm.LoadAsync();

    private void OpenPrivacy_Click(object sender, RoutedEventArgs e) => Vm.OpenPrivacyCommand.Execute(null);
}
