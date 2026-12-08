using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;

namespace WinDoctor.App.Views;

public sealed partial class ProcessesPage : Page, IShowHide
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

    private bool _running;

    // No sampling while the section is hidden; the host calls these.
    public async void OnShown()
    {
        if (_running) return;
        _running = true;
        await Model.StartAsync();
    }

    public void OnHidden()
    {
        _running = false;
        Model.Stop();
    }

    private void Reveal_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.OpenLocation(((FrameworkElement)sender).Tag as string);
    private void CopyPath_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.Copy(((FrameworkElement)sender).Tag as string);
    private void Properties_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.ShowProperties(((FrameworkElement)sender).Tag as string);
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await Model.RefreshAsync();
}
