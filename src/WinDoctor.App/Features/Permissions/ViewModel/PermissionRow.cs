using WinDoctor.Core.Privacy;

namespace WinDoctor.App.Features.Permissions;

public sealed class PermissionRow(AppPermission p)
{
    public string Capability { get; } = p.Capability;
    public string App { get; } = p.App;
    public string LastUsed { get; } = p.InUseNow ? Strings.Get("S_04cd5a1244", "In use now")
        : p.LastUsedUtc is { } t ? Strings.F("S_379ef76e51", "Last used {0:d MMM yyyy}", t.ToLocalTime()) : Strings.Get("S_984ec5eefa", "Never used");
}
