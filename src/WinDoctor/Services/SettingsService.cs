using WinDoctor.Core.Settings;

namespace WinDoctor.Services;

/// <summary>
/// The user's saved preferences. <see cref="Current"/> is an immutable snapshot; change it with <see cref="Update"/>, which saves.
/// </summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    /// <summary>
    /// Replaces the snapshot with the result of <paramref name="change"/> and saves it.
    /// </summary>
    void Update(Func<AppSettings, AppSettings> change);
}

public sealed class SettingsService : ISettingsService
{
    private readonly object _gate = new();

    public SettingsService() => Current = AppSettings.Load();

    public AppSettings Current { get; private set; }

    public void Update(Func<AppSettings, AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        lock (_gate)
        {
            Current = change(Current);
            Current.Save();
        }
    }
}
