using WinDoctor.Core.Privacy;

namespace WinDoctor.Features.Permissions;

/// <summary>
/// One app's use of a privacy-sensitive capability, shaped for display.
/// </summary>
public sealed class PermissionRow(AppPermission p)
{
    /// <summary>
    /// The capability, such as camera or microphone.
    /// </summary>
    public string Capability { get; } = p.Capability;

    /// <summary>
    /// The app that uses it.
    /// </summary>
    public string App { get; } = p.App;

    /// <summary>
    /// When the app last used it, as display text.
    /// </summary>
    public string LastUsed { get; } = p.InUseNow ? Strings.Get("S_04cd5a1244", "In use now")
        : p.LastUsedUtc is { } t ? Strings.F("S_379ef76e51", "Last used {0:d MMM yyyy}", t.ToLocalTime()) : Strings.Get("S_984ec5eefa", "Never used");
}
