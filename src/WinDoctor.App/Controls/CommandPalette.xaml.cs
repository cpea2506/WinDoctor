using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using WinDoctor.Core.Search;
using Windows.System;

namespace WinDoctor.App.Controls;

/// <summary>One entry in the palette: a page to open or an action to run.</summary>
public sealed record PaletteCommand(string Title, string Glyph, string Hint, string Keywords, Action Run);

/// <summary>Ctrl+K overlay: type to filter, arrows to move, Enter to run, Esc to close.</summary>
public sealed partial class CommandPalette : UserControl
{
    private IReadOnlyList<PaletteCommand> _all = [];

    public CommandPalette() => InitializeComponent();

    public bool IsOpen => Visibility == Visibility.Visible;

    public void Open(IReadOnlyList<PaletteCommand> commands)
    {
        _all = commands;
        QueryBox.Text = "";
        Refresh();
        Visibility = Visibility.Visible;
        QueryBox.Focus(FocusState.Programmatic);
    }

    public void Close() => Visibility = Visibility.Collapsed;

    private void Refresh()
    {
        var ranked = CommandSearch.Rank(_all, QueryBox.Text, c => c.Title, c => c.Keywords);
        ResultList.ItemsSource = ranked;
        if (ranked.Count > 0) ResultList.SelectedIndex = 0;
    }

    private void QueryBox_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void QueryBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        int count = ResultList.Items.Count;
        switch (e.Key)
        {
            case VirtualKey.Down when count > 0:
                ResultList.SelectedIndex = Math.Min(count - 1, ResultList.SelectedIndex + 1);
                ResultList.ScrollIntoView(ResultList.SelectedItem);
                e.Handled = true;
                break;
            case VirtualKey.Up when count > 0:
                ResultList.SelectedIndex = Math.Max(0, ResultList.SelectedIndex - 1);
                ResultList.ScrollIntoView(ResultList.SelectedItem);
                e.Handled = true;
                break;
            case VirtualKey.Enter:
                if (ResultList.SelectedItem is PaletteCommand c) Invoke(c);
                e.Handled = true;
                break;
            case VirtualKey.Escape:
                Close();
                e.Handled = true;
                break;
        }
    }

    private void ResultList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PaletteCommand c) Invoke(c);
    }

    private void Invoke(PaletteCommand c)
    {
        Close();
        c.Run();
    }

    private void Scrim_Tapped(object sender, TappedRoutedEventArgs e) => Close();
    private void Card_Tapped(object sender, TappedRoutedEventArgs e) => e.Handled = true; // keep clicks inside the card
}
