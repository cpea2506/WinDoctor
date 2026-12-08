using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Services;

/// <summary>
/// Asks the user to confirm something. Pages and view models use this instead of building dialogs themselves.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Shows a confirmation. The safe choice (close) is the default button. Returns true when the user chose the primary action.
    /// </summary>
    Task<bool> ConfirmAsync(string title, string content, string primaryText, CancellationToken ct = default);
}

/// <summary>
/// Shows confirmation dialogs on the main window.
/// </summary>
public sealed class DialogService : IDialogService
{
    private Func<XamlRoot?>? _root;

    /// <summary>
    /// Set by the main window once it exists, so dialogs open on top of it.
    /// </summary>
    public void Attach(Func<XamlRoot?> root) => _root = root;

    /// <inheritdoc/>
    public async Task<bool> ConfirmAsync(string title, string content, string primaryText, CancellationToken ct = default)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = _root?.Invoke(),
            Title = title,
            Content = content,
            PrimaryButtonText = primaryText,
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };

        // Cancelling closes the dialog, which counts as the safe choice.
        using var registration = ct.Register(dialog.Hide);

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
