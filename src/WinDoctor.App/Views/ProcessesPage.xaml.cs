using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;

namespace WinDoctor.App.Views;

public sealed partial class ProcessesPage : Page
{
    public ProcessesModel Model { get; } = new(DispatcherQueue.GetForCurrentThread());

    public ProcessesPage()
    {
        InitializeComponent();
        // Empty state only when a search hides every row (not while the first read is still running).
        Model.Rows.CollectionChanged += (_, _) =>
            EmptyView.Visibility = Model.Rows.Count == 0 && Model.Filter.Trim().Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e) => Model.Filter = "";

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await Model.StartAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => Model.Stop(); // no sampling while the page is not visible

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await Model.RefreshAsync();
}
