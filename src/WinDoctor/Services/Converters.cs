using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Models;

namespace WinDoctor.Services;

/// <summary>
/// Small pure functions for x:Bind, so view models expose data and XAML decides how to show it.
/// </summary>
public static class Converters
{
    public static Visibility Visible(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility Hidden(bool on) => on ? Visibility.Collapsed : Visibility.Visible;
    public static bool Not(bool value) => !value;
    public static string Percent(double v) => $"{v:0}%";

    public static InfoBarSeverity ToSeverity(NoticeLevel level) => level switch
    {
        NoticeLevel.Success => InfoBarSeverity.Success,
        NoticeLevel.Warning => InfoBarSeverity.Warning,
        NoticeLevel.Error => InfoBarSeverity.Error,
        _ => InfoBarSeverity.Informational,
    };

    /// <summary>
    /// Visible when a check severity equals the given level (0 ok, 1 warn, 2 critical), used to pick the matching score ring.
    /// </summary>
    public static Visibility IsLevel(Severity s, int level) => (int)s == level ? Visibility.Visible : Visibility.Collapsed;

    public static string ScoreLabel(string score, string title) =>
        Strings.F("S_6458e5dd17", "Health score {0} out of 100. {1}.", score, title);
}
