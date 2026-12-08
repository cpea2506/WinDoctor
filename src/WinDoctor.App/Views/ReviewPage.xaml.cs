using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.App.Views;

public sealed partial class ReviewPage : Page
{
    public ReviewModel Model { get; private set; } = new(ReviewKind.Clean);
    private bool _scanned;

    public ReviewPage() { }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        Model = new ReviewModel(e.Parameter is ReviewKind k ? k : ReviewKind.Clean);
        InitializeComponent();
        if (!_scanned) { _scanned = true; await Model.ScanAsync(); }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => Model.CancelScan();

    public bool NotBusy(bool busy) => !busy;
    public Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    public bool CanRemove(bool hasSelection, bool busy) => hasSelection && !busy;

    private async void Scan_Click(object sender, RoutedEventArgs e) => await Model.ScanAsync();
    private void Stop_Click(object sender, RoutedEventArgs e) => Model.CancelScan();
    private void SelectAll_Click(object sender, RoutedEventArgs e) => Model.SelectAll(true);
    private void SelectNone_Click(object sender, RoutedEventArgs e) => Model.SelectAll(false);

    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is string path && (File.Exists(path) || Directory.Exists(path)))
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
    }

    private async void Secondary_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.F("Dialog_question", "{0}?", Model.SecondaryText),
            Content = Strings.F("S_bd04d9b96f", "{0} item(s) that WinDoctor disabled will be set back to how they were. Windows asks for administrator approval.", Model.SelectedCount),
            PrimaryButtonText = Model.SecondaryText,
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await Model.ReenableSelectedAsync();
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.F("Dialog_question", "{0}?", Model.ActionText),
            Content = Model.ConfirmBody(),
            PrimaryButtonText = Model.ActionText,
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close, // safe choice is the default
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await Model.RemoveSelectedAsync();
    }
}
