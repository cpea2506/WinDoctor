using WinDoctor.Core.Settings;

namespace WinDoctor.Services;

/// <summary>
/// The user's saved preferences. <see cref="Current"/> is an immutable snapshot; change it with <see cref="Update"/>, which saves.
/// </summary>
public interface ISettingsService
{
    /// <summary>
    /// The current settings snapshot.
    /// </summary>
    AppSettings Current { get; }

    /// <summary>
    /// Replaces the snapshot with the result of <paramref name="change"/> and saves it.
    /// </summary>
    void Update(Func<AppSettings, AppSettings> change);
}

/// <summary>
/// Keeps the user's preferences in memory and saves them on every change.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    private readonly object _gate = new();

    /// <summary>
    /// Loads the saved settings.
    /// </summary>
    public SettingsService() => Current = AppSettings.Load();

    /// <inheritdoc/>
    public AppSettings Current { get; private set; }

    /// <inheritdoc/>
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
