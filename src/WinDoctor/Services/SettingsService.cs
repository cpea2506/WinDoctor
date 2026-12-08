using WinDoctor.Core.Settings;

namespace WinDoctor.Services;

/// <summary>
/// The user's saved preferences. One instance for the app; call <see cref="Save"/> after changing <see cref="Current"/>.
/// </summary>
public interface ISettingsService
{
    AppSettings Current { get; }
    void Save();
}

public sealed class SettingsService : ISettingsService
{
    public SettingsService() => Current = AppSettings.Load();

    public AppSettings Current { get; }

    public void Save() => Current.Save();
}
