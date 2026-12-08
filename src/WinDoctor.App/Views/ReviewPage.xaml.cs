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
    private void Page_DragOver(object sender, DragEventArgs e)
    {
        bool ok = Model.AcceptsDrops && !Model.IsBusy && e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems);
        e.AcceptedOperation = ok ? Windows.ApplicationModel.DataTransfer.DataPackageOperation.Link : Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
        if (ok) e.DragUIOverride.Caption = Strings.Get("Drop_caption", "Scan this folder too");
    }

    private async void Page_Drop(object sender, DragEventArgs e)
    {
        if (!Model.AcceptsDrops || !e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) return;
        foreach (var item in await e.DataView.GetStorageItemsAsync())
            if (item is Windows.Storage.StorageFolder f) await Model.AddRootAsync(f.Path);
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => Model.CancelScan();
    private void SelectAll_Click(object sender, RoutedEventArgs e) => RowList.SelectAll();
    private void SelectNone_Click(object sender, RoutedEventArgs e) => RowList.SelectedItems.Clear();

    private void Reveal_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.OpenLocation(((FrameworkElement)sender).Tag as string);
    private void CopyPath_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.Copy(((FrameworkElement)sender).Tag as string);
    private void Properties_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.ShowProperties(((FrameworkElement)sender).Tag as string);

    // Extended selection (Ctrl and Shift, Ctrl+A) drives the rows' IsSelected, which the view model totals.
    private bool _syncing;

    private void RowList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        foreach (ReviewRow r in e.RemovedItems) r.IsSelected = false;
        foreach (ReviewRow r in e.AddedItems)
        {
            if (r.IsEnabled) { r.IsSelected = true; continue; }
            // A row that cannot be acted on (for example a cleanup that needs the browser closed) cannot be selected.
            _syncing = true; RowList.SelectedItems.Remove(r); _syncing = false;
        }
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
