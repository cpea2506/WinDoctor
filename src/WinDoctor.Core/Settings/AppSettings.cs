using System.Text.Json;

namespace WinDoctor.Core.Settings;

/// <summary>
/// User preferences, stored as JSON in %LocalAppData%\WinDoctor. Unpackaged apps cannot use ApplicationData.
/// </summary>
public sealed class AppSettings
{
    public bool ShowInTray { get; set; } = true;
    /// <summary>
    /// Off by default: notifications are opt-in.
    /// </summary>
    public bool Nudges { get; set; }
    public bool CheckForUpdates { get; set; } = true;
    public DateTime? LastUpdateCheckUtc { get; set; }
    public string? DismissedUpdate { get; set; }
    public bool FirstRunShown { get; set; }
    /// <summary>
    /// "System", "Light" or "Dark".
    /// </summary>
    public string Theme { get; set; } = "System";
    /// <summary>
    /// "Off", "Daily" or "Weekly". Scans run only while WinDoctor is running (window or tray).
    /// </summary>
    public string ScheduledScan { get; set; } = "Off";
    public DateTime? LastScheduledScanUtc { get; set; }
    public DateTime? LastScanUtc { get; set; }
    public WindowBounds? Window { get; set; }
    /// <summary>
    /// Start with Windows, hidden in the notification area.
    /// </summary>
    public bool LaunchAtSignIn { get; set; }

    /// <summary>
    /// True when a scheduled scan should run now. Never true when the schedule is Off.
    /// </summary>
    public bool ScheduledScanDue(DateTime nowUtc)
    {
        TimeSpan? every = ScheduledScan switch
        {
            "Daily" => TimeSpan.FromHours(24),
            "Weekly" => TimeSpan.FromDays(7),
            _ => null,
        };

        if (every is not { } span)
        {
            return false;
        }

        return LastScheduledScanUtc is not { } last || nowUtc - last >= span;
    }

    public static string DefaultPath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinDoctor", "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>
    /// A missing or corrupt file gives defaults; settings must never stop the app from starting.
    /// </summary>
    public static AppSettings Load(string? path = null)
    {
        try
        {
            var p = path ?? DefaultPath;

            if (File.Exists(p))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(p)) ?? new AppSettings();
            }
        }
        catch
        {
        }

        return new AppSettings();
    }

    public bool Save(string? path = null)
    {
        try
        {
            var p = path ?? DefaultPath;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
            var tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
            File.Move(tmp, p, overwrite: true);

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// At most one automatic update check per day.
    /// </summary>
    public bool UpdateCheckDue(DateTime nowUtc) =>
        CheckForUpdates && (LastUpdateCheckUtc is not { } t || (nowUtc - t).TotalHours >= 24);
}
