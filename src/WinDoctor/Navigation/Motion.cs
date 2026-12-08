using Microsoft.UI.Xaml.Media.Animation;

namespace WinDoctor.Navigation;

/// <summary>
/// Page transitions that respect the Windows "Show animations" setting.
/// </summary>
public static class Motion
{
    private static readonly Windows.UI.ViewManagement.UISettings Settings = new();

    /// <summary>
    /// Returns the transition used when navigating between pages.
    /// </summary>
    public static NavigationTransitionInfo Transition()
    {
        bool animate;

        try
        {
            animate = Settings.AnimationsEnabled;
        }
        catch
        {
            animate = true;
        }

        return animate ? new EntranceNavigationTransitionInfo() : new SuppressNavigationTransitionInfo();
    }
}
