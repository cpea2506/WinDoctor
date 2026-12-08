using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace WinDoctor.Services;

/// <summary>
/// ObservableCollection that can swap its whole content with one change notification, so a list of thousands of rows lays out once.
/// </summary>
public sealed class BulkCollection<T> : ObservableCollection<T>
{
    /// <summary>
    /// Replaces the whole content with the given items and raises a single change notification.
    /// </summary>
    public void ReplaceAll(IEnumerable<T> items)
    {
        Items.Clear();

        foreach (var i in items)
        {
            Items.Add(i);
        }

        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
