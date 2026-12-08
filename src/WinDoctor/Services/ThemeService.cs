using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace WinDoctor.Services;

public interface IThemeService
{
    /// <summary>
    /// "System", "Light" or "Dark".
    /// </summary>
    string Current { get; }

    void Set(string theme);

    /// <summary>
    /// Applies the saved theme to a window's content. Called once the window exists.
    /// </summary>
    void Apply(FrameworkElement root);
}

public sealed class ThemeService(ISettingsService settings) : IThemeService
{
    private FrameworkElement? _root;

    public string Current => settings.Current.Theme;

    public void Apply(FrameworkElement root)
    {
        _root = root;
        Update();
    }

    public void Set(string theme)
    {
        settings.Current.Theme = theme;
        settings.Save();
        Update();
    }

    private void Update()
    {
        if (_root == null)
        {
            return;
        }

        _root.RequestedTheme = Current switch { "Light" => ElementTheme.Light, "Dark" => ElementTheme.Dark, _ => ElementTheme.Default };
    }
}
