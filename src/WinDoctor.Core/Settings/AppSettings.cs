using System.Text.Json;

namespace WinDoctor.Core.Settings;

/// <summary>
/// User preferences, stored as JSON in %LocalAppData%\WinDoctor. Unpackaged apps cannot use ApplicationData.
/// </summary>
public sealed record AppSettings
{
    public bool ShowInTray { get; init; } = true;
    /// <summary>
    /// Off by default: notifications are opt-in.
    /// </summary>
    public bool Nudges { get; init; }
    public bool CheckForUpdates { get; init; } = true;
    public DateTime? LastUpdateCheckUtc { get; init; }
    public string? DismissedUpdate { get; init; }
    public bool FirstRunShown { get; init; }
    /// <summary>
    /// "System", "Light" or "Dark".
    /// </summary>
    public string Theme { get; init; } = "System";
    /// <summary>
    /// "Off", "Daily" or "Weekly". Scans run only while WinDoctor is running (window or tray).
    /// </summary>
    public string ScheduledScan { get; init; } = "Off";
    public DateTime? LastScheduledScanUtc { get; init; }
    public DateTime? LastScanUtc { get; init; }
    public WindowBounds? Window { get; init; }
    /// <summary>
    /// Start with Windows, hidden in the notification area.
    /// </summary>
    public bool LaunchAtSignIn { get; init; }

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
