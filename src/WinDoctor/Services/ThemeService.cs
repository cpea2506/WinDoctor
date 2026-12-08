using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace WinDoctor.Services;

/// <summary>
/// Reads and changes the app theme.
/// </summary>
public interface IThemeService
{
    /// <summary>
    /// "System", "Light" or "Dark".
    /// </summary>
    string Current { get; }

    /// <summary>
    /// Saves and applies the theme: "System", "Light" or "Dark".
    /// </summary>
    void Set(string theme);

    /// <summary>
    /// Applies the saved theme to a window's content. Called once the window exists.
    /// </summary>
    void Apply(FrameworkElement root);
}

/// <summary>
/// Applies the saved theme to the app window.
/// </summary>
public sealed class ThemeService(ISettingsService settings) : IThemeService
{
    private FrameworkElement? _root;

    /// <inheritdoc/>
    public string Current => settings.Current.Theme;

    /// <inheritdoc/>
    public void Apply(FrameworkElement root)
    {
        _root = root;
        Update();
    }

    /// <inheritdoc/>
    public void Set(string theme)
    {
        settings.Update(s => s with { Theme = theme });
        Update();
    }

    private void Update()
    {
        if (_root is null)
        {
            return;
        }

        _root.RequestedTheme = Current switch { "Light" => ElementTheme.Light, "Dark" => ElementTheme.Dark, _ => ElementTheme.Default };
    }
}
