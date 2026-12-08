using Microsoft.Windows.ApplicationModel.Resources;

namespace WinDoctor.Services;

/// <summary>
/// String lookup for text built in code. XAML uses x:Uid; both read Strings\en-US\Resources.resw. Falls back to the English text if a resource is missing.
/// </summary>
public static class Strings
{
    private static readonly Lazy<ResourceLoader?> Loader = new(() =>
    {
        try
        {
            return new ResourceLoader();
        }
        catch
        {
            return null;
        }
    });

    /// <summary>
    /// Formats a localized string that has {0}-style placeholders. The English format is the fallback.
    /// </summary>
    public static string F(string name, string fallbackFormat, params object?[] args)
    {
        try
        {
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, Get(name, fallbackFormat), args);
        }
        catch (FormatException)
        {
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, fallbackFormat, args);
        }
    }

    /// <summary>
    /// Key uses the resw form "Name/Property", for example "Page_crashes/Text".
    /// </summary>
    public static string Get(string name, string fallback)
    {
        try
        {
            var v = Loader.Value?.GetString(name + "/Text") ?? "";

            return v.Length > 0 ? v : fallback;
        }
        catch
        {
            return fallback;
        }
    }
}
