using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace WinDoctor.Features.Checks;

/// <summary>
/// The page that lists system check results.
/// </summary>
public sealed partial class ChecksPage : Page
{
    /// <summary>
    /// Gets the view model for this page.
    /// </summary>
    public ChecksViewModel Vm { get; } = App.GetService<ChecksViewModel>();

    /// <summary>
    /// The check results, exposed directly so XAML paths stay one level deep.
    /// </summary>
    public SystemModel Health => Vm.System;

    /// <summary>
    /// Creates the page.
    /// </summary>
    public ChecksPage() => InitializeComponent();

    /// <summary>
    /// Runs the checks if they have not run yet.
    /// </summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e) => await UiGuard.RunAsync(Vm.EnsureCheckedAsync, "Checks");

    private void EmptyRun_Click(object sender, RoutedEventArgs e) => Vm.RunChecksCommand.Execute(null);
}
