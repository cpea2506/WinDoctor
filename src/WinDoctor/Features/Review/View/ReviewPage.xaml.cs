using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;

namespace WinDoctor.Features.Review;

/// <summary>
/// The shared review list. This file only wires UI events: row selection, drag and drop, and the shell menu on rows.
/// </summary>
public sealed partial class ReviewPage : Page
{
    private readonly IShellActions _shell = App.GetService<IShellActions>();
    private bool _scanned;
    private bool _syncing;

    /// <summary>
    /// The model for the list being shown.
    /// </summary>
    public ReviewModel Model { get; private set; } = null!;

    /// <summary>
    /// Creates the model for the requested list and starts the first scan.
    /// </summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        Model = App.GetService<ReviewModelFactory>().Create(e.Parameter is ReviewKind k ? k : ReviewKind.Clean);
        InitializeComponent();

        if (!_scanned)
        {
            _scanned = true;
            await UiGuard.RunAsync(Model.ScanAsync, "Review scan");
        }
    }

    /// <summary>
    /// Cancels a scan that is still running.
    /// </summary>
    protected override void OnNavigatedFrom(NavigationEventArgs e) => Model.CancelScan();

    // Shell menu on rows (the row's path or details travel in the item's Tag).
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

    private void EmptyScan_Click(object sender, RoutedEventArgs e) => Model.ScanCommand.Execute(null);
    private void SelectAll_Click(object sender, RoutedEventArgs e) => RowList.SelectAll();
    private void SelectNone_Click(object sender, RoutedEventArgs e) => RowList.SelectedItems.Clear();

    // Each row container gets its row's id so screen readers and UI tests can find and tick it.
    private void RowList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is ReviewRow row)
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(args.ItemContainer, row.AutomationId);
        }
    }

    // Multiple selection (a checkbox per row, Ctrl+A, Space) drives the rows' IsSelected, which the view model totals.
    private void RowList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing)
        {
            return;
        }

        foreach (ReviewRow r in e.RemovedItems)
        {
            r.IsSelected = false;
        }

        foreach (ReviewRow r in e.AddedItems)
        {
            if (r.IsEnabled)
            {
                r.IsSelected = true;
                continue;
            }
            // A row that cannot be acted on (for example a cleanup that needs the browser closed) cannot be selected.
            _syncing = true; RowList.SelectedItems.Remove(r); _syncing = false;
        }
    }

    private void Page_DragOver(object sender, DragEventArgs e)
    {
        var ok = Model.AcceptsDrops && !Model.IsBusy && e.DataView.Contains(StandardDataFormats.StorageItems);
        e.AcceptedOperation = ok ? DataPackageOperation.Link : DataPackageOperation.None;

        if (ok)
        {
            e.DragUIOverride.Caption = Strings.Get("Drop_caption", "Scan this folder too");
        }
    }

    private async void Page_Drop(object sender, DragEventArgs e)
    {
        if (!Model.AcceptsDrops || !e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        foreach (var item in await e.DataView.GetStorageItemsAsync())
        {
            if (item is Windows.Storage.StorageFolder f)
            {
                await Model.AddRootAsync(f.Path);
            }
        }
    }
}
