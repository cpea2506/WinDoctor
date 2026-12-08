namespace WinDoctor.Core.Audit;

/// <summary>
/// Why a scheduled task or service may, or may not, be removed.
/// </summary>
public enum RemovalVerdict
{
    /// <summary>
    /// Allowed: the program it runs no longer exists.
    /// </summary>
    ProgramMissing,

    /// <summary>
    /// Allowed: the entry is already disabled and is not Microsoft's.
    /// </summary>
    AlreadyDisabled,

    /// <summary>
    /// Refused: the name or task folder is not safe to place in a script.
    /// </summary>
    UnsafeName,

    /// <summary>
    /// Refused: the publisher or the entry's location says it belongs to Microsoft or Windows.
    /// </summary>
    MicrosoftOrWindows,

    /// <summary>
    /// Refused: the service is on the list of services Windows or common drivers depend on.
    /// </summary>
    SystemCritical,

    /// <summary>
    /// Refused: the entry is running, or its run state could not be read.
    /// </summary>
    RunningOrUnknown,

    /// <summary>
    /// Refused: the program path could not be verified (not a plain path, access error, removable or network drive).
    /// </summary>
    Unverifiable,

    /// <summary>
    /// Refused: the program exists and the entry is enabled, so it is in use. Disable is the safe choice.
    /// </summary>
    InUse,
}

/// <summary>
/// The answer of <see cref="RemovalGuard"/> for one entry.
/// </summary>
/// <param name="Verdict">Why the entry may or may not be removed.</param>
/// <param name="Reason">A plain-language sentence for the list row or the result message.</param>
public sealed record RemovalDecision(RemovalVerdict Verdict, string Reason)
{
    /// <summary>
    /// Whether the entry may be offered for removal.
    /// </summary>
    public bool IsAllowed => Verdict is RemovalVerdict.ProgramMissing or RemovalVerdict.AlreadyDisabled;
}

/// <summary>
/// Last line of defence for removing scheduled tasks and services, in the spirit of the file guard: removal is offered only for entries
/// that are not Microsoft or Windows and are clearly unused (the program is gone, or the entry is already disabled). Fails closed: anything
/// that cannot be verified is refused. Disable stays available for everything else.
/// </summary>
public static class RemovalGuard
{
    private static readonly string[] WindowsSegments = ["windows", "microsoft", "windowsapps", "system32", "syswow64", "winsxs"];

    private static readonly HashSet<string> CriticalServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "BFE", "BITS", "BrokerInfrastructure", "CryptSvc", "DcomLaunch", "Dhcp", "Dnscache", "EventLog", "EventSystem", "LanmanServer",
        "LanmanWorkstation", "LSM", "mpssvc", "MpsSvc", "nsi", "PlugPlay", "Power", "ProfSvc", "RpcEptMapper", "RpcSs", "SamSs", "Schedule",
        "SENS", "ShellHWDetection", "Spooler", "StateRepository", "SystemEventsBroker", "TrustedInstaller", "UserManager", "VaultSvc",
        "Wcmsvc", "WinDefend", "Winmgmt", "WlanSvc", "wuauserv", "Audiosrv", "AudioEndpointBuilder", "Themes", "TermService", "WdiServiceHost",
        "WSearch", "gpsvc", "NlaSvc", "netprofm", "Netman", "iphlpsvc", "KeyIso", "lmhosts", "SecurityHealthService", "wscsvc", "Sense",
    };

    /// <summary>
    /// Decides whether the entry may be removed, checking its program with the real file system.
    /// </summary>
    public static RemovalDecision Check(AuditEntry entry) => Check(entry, PathProbe.Check);

    /// <summary>
    /// Decides whether the entry may be removed, checking its program with the given probe (tests pass a fake).
    /// </summary>
    public static RemovalDecision Check(AuditEntry entry, Func<string, PathState> probe)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(probe);

        if (!HasSafeNames(entry))
        {
            return Refuse(RemovalVerdict.UnsafeName, "Its name contains characters that cannot be handled safely.");
        }

        if (entry.Kind == AuditKind.Task && IsWindowsTaskFolder(entry.Path))
        {
            return Refuse(RemovalVerdict.MicrosoftOrWindows, "It is part of Windows.");
        }

        if (entry.Kind == AuditKind.Service && CriticalServices.Contains(entry.Id))
        {
            return Refuse(RemovalVerdict.SystemCritical, "Windows depends on this service.");
        }

        if (AuditRules.IsMicrosoft(entry.Company, AuditRules.ExtractProgram(entry.Command) ?? "") || IsWindowsPublisher(entry.Company))
        {
            return Refuse(RemovalVerdict.MicrosoftOrWindows, "It is published by Microsoft or Windows.");
        }

        var program = AuditRules.ExtractProgram(entry.Command);

        if (program is null || !Path.IsPathRooted(program))
        {
            return Refuse(RemovalVerdict.Unverifiable, "Its program is not a plain file path, so it cannot be checked.");
        }

        if (IsInWindowsLocation(program))
        {
            return Refuse(RemovalVerdict.MicrosoftOrWindows, "Its program is in a Windows or Microsoft folder.");
        }

        if (entry.IsRunning != false)
        {
            return Refuse(RemovalVerdict.RunningOrUnknown, "It is running now, or its state could not be read.");
        }

        var state = probe(program);

        return state switch
        {
            PathState.Missing when entry.BinaryMissing => new RemovalDecision(RemovalVerdict.ProgramMissing, "Program no longer exists"),
            PathState.Present when !entry.BinaryMissing && !entry.IsEnabled => new RemovalDecision(RemovalVerdict.AlreadyDisabled, "Disabled"),
            PathState.Present when !entry.BinaryMissing => Refuse(RemovalVerdict.InUse, "It is enabled and its program exists. Disable it instead."),
            _ => Refuse(RemovalVerdict.Unverifiable, "Its program could not be verified."),
        };
    }

    private static RemovalDecision Refuse(RemovalVerdict verdict, string reason) => new(verdict, reason);

    private static bool HasSafeNames(AuditEntry e)
    {
        if (!AuditActions.IsSafeName(e.Id))
        {
            return false;
        }

        return e.Kind == AuditKind.Task
            ? AuditActions.IsSafeName(e.Path) && e.Path.StartsWith('\\') && e.Path.EndsWith('\\')
            : e.Id.IndexOfAny(['\\', '/']) < 0;
    }

    private static bool IsWindowsTaskFolder(string taskPath) =>
        taskPath.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase)
        || taskPath.StartsWith(@"\Windows\", StringComparison.OrdinalIgnoreCase);

    private static bool IsWindowsPublisher(string company) =>
        company.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) || company.Contains("Windows", StringComparison.OrdinalIgnoreCase);

    private static bool IsInWindowsLocation(string program)
    {
        var expanded = Environment.ExpandEnvironmentVariables(program).Replace('/', '\\');
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        if (windowsDir.Length > 0 && expanded.StartsWith(windowsDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var segments = expanded.Split('\\', StringSplitOptions.RemoveEmptyEntries);

        return segments.Any(s => WindowsSegments.Contains(s, StringComparer.OrdinalIgnoreCase));
    }
}
