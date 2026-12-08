using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Checks;

public sealed partial class ChecksPage : Page
{
    public ChecksViewModel Vm { get; } = App.GetService<ChecksViewModel>();

    /// <summary>
    /// The check results, exposed directly so XAML paths stay one level deep.
    /// </summary>
    public SystemModel Health => Vm.System;

    public ChecksPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await Vm.EnsureCheckedAsync();

    private void EmptyRun_Click(object sender, RoutedEventArgs e) => Vm.RunChecksCommand.Execute(null);
}
