using System.Text.RegularExpressions;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Crashes;

/// <summary>
/// The kinds of crash WinDoctor reads from the event log.
/// </summary>
public enum CrashKind
{
    /// <summary>
    /// A stop error (blue screen).
    /// </summary>
    BlueScreen,

    /// <summary>
    /// The PC shut down without warning.
    /// </summary>
    UnexpectedShutdown,

    /// <summary>
    /// An app crashed.
    /// </summary>
    AppCrash,

    /// <summary>
    /// An app stopped responding.
    /// </summary>
    AppHang,
}

/// <summary>
/// One crash-related event read from the Windows event log.
/// </summary>
public sealed record CrashEvent(DateTime TimeUtc, CrashKind Kind, string Name, string Detail = "", string? Code = null);

/// <summary>
/// Several events that point at the same cause, with a plain-language explanation.
/// </summary>
public sealed record CrashGroup(
    CrashKind Kind, string Key, string Title, string Explanation, int Count, DateTime FirstUtc, DateTime LastUtc, Severity Severity);

/// <summary>
/// Turns raw crash events into a short list a person can act on. Pure, so it is unit tested.
/// </summary>
public static partial class CrashAnalyzer
{
    private static readonly Dictionary<string, (string Name, string Meaning)> BugChecks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["0x0000000A"] = ("IRQL_NOT_LESS_OR_EQUAL", "A driver touched memory it should not have. Usually a faulty or outdated driver."),
        ["0x0000001A"] = ("MEMORY_MANAGEMENT", "Windows found a memory problem. Can be bad RAM or a driver; run the Windows Memory Diagnostic."),
        ["0x0000001E"] = ("KMODE_EXCEPTION_NOT_HANDLED", "A kernel-mode program hit an error it could not handle. Often a driver."),
        ["0x00000019"] = ("BAD_POOL_HEADER", "Windows memory bookkeeping was corrupted, usually by a driver."),
        ["0x0000003B"] = ("SYSTEM_SERVICE_EXCEPTION", "A system service failed while running driver code. Update graphics and chipset drivers."),
        ["0x00000050"] = ("PAGE_FAULT_IN_NONPAGED_AREA", "Windows looked for memory that was not there. Bad RAM, a driver or disk errors can cause it."),
        ["0x0000007E"] = ("SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", "A system thread crashed. Often a driver named in the crash dump."),
        ["0x0000009C"] = ("MACHINE_CHECK_EXCEPTION", "The processor reported a hardware error. Check temperatures, overclocking and power."),
        ["0x0000009F"] = ("DRIVER_POWER_STATE_FAILURE", "A driver did not handle sleep or wake properly. Update drivers or turn off Fast Startup."),
        ["0x000000C2"] = ("BAD_POOL_CALLER", "A driver asked Windows for memory in a way it should not. Update recent drivers."),
        ["0x000000D1"] = ("DRIVER_IRQL_NOT_LESS_OR_EQUAL", "A driver used memory at the wrong time. Often a network or graphics driver."),
        ["0x000000EF"] = ("CRITICAL_PROCESS_DIED", "A process Windows depends on stopped. Can follow disk errors or a bad update."),
        ["0x000000F4"] = ("CRITICAL_OBJECT_TERMINATION", "A critical system process ended. Check the drive health and run a system file check."),
        ["0x00000101"] = ("CLOCK_WATCHDOG_TIMEOUT", "A processor core stopped responding. Check overclocking, BIOS updates and temperatures."),
        ["0x00000124"] = ("WHEA_UNCORRECTABLE_ERROR", "The hardware reported an error it could not fix. Check processor, RAM and power."),
        ["0x00000133"] = ("DPC_WATCHDOG_VIOLATION", "A driver took too long to respond. Update storage and chipset drivers and the SSD firmware."),
        ["0x00000139"] = ("KERNEL_SECURITY_CHECK_FAILURE", "Windows detected corrupted data. Often a driver, sometimes failing memory."),
    };

    private static readonly Dictionary<string, string> ModuleHints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ntdll.dll"] = "The crash was inside a core Windows library, which usually means a bug in the app itself.",
        ["kernelbase.dll"] = "The crash was inside a core Windows library, which usually means a bug in the app itself.",
        ["ucrtbase.dll"] = "The C runtime reported a fatal error. Reinstalling the app or the Visual C++ runtime can help.",
        ["vcruntime140.dll"] = "The Visual C++ runtime reported a fatal error. Reinstalling the Visual C++ runtime can help.",
        ["msvcp140.dll"] = "The Visual C++ runtime reported a fatal error. Reinstalling the Visual C++ runtime can help.",
        ["clr.dll"] = "The .NET runtime reported a fatal error in the app.",
        ["coreclr.dll"] = "The .NET runtime reported a fatal error in the app.",
        ["unknown"] = "Windows could not name the faulty module.",
    };

    [GeneratedRegex(@"0x[0-9a-fA-F]{1,8}")]
    private static partial Regex HexRegex();

    /// <summary>
    /// Pulls the bugcheck code out of event text such as "The bugcheck was: 0x00000133 (0x0, ...)" and pads it to 8 digits.
    /// </summary>
    public static string? ParseBugCheckCode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var m = HexRegex().Match(text);
        if (!m.Success)
        {
            return null;
        }

        var digits = m.Value[2..].ToUpperInvariant().PadLeft(8, '0');
        return digits == "00000000" ? null : "0x" + digits;
    }

    /// <summary>
    /// Explains a bugcheck code in plain language.
    /// </summary>
    public static string DescribeBugCheck(string code) =>
        BugChecks.TryGetValue(code, out var b) ? $"{b.Name}. {b.Meaning}" : "Windows gave this stop code but WinDoctor has no plain-language note for it. Search the code on Microsoft's site.";

    /// <summary>
    /// Groups events that share a cause and ranks the groups.
    /// </summary>
    public static IReadOnlyList<CrashGroup> Group(IEnumerable<CrashEvent> events, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(events);

        var groups = new List<CrashGroup>();
        foreach (var g in events.GroupBy(e => (e.Kind, Key: e.Kind switch
        {
            CrashKind.BlueScreen => e.Code ?? "unknown",
            CrashKind.UnexpectedShutdown => "power",
            _ => e.Name.ToLowerInvariant(),
        })))
        {
            var list = g.OrderBy(e => e.TimeUtc).ToList();
            var last = list[^1];
            var count = list.Count;
            var recent = (nowUtc - last.TimeUtc).TotalDays <= 7;

            switch (g.Key.Kind)
            {
                case CrashKind.BlueScreen:
                    {
                        var code = g.Key.Key;
                        var title = BugChecks.TryGetValue(code, out var b) ? $"Blue screen: {b.Name}" : $"Blue screen {code}";
                        groups.Add(new CrashGroup(CrashKind.BlueScreen, code, title,
                            code == "unknown" ? "Windows restarted after a stop error but did not record the code." : DescribeBugCheck(code),
                            count, list[0].TimeUtc, last.TimeUtc, recent || count >= 3 ? Severity.Critical : Severity.Warn));
                        break;
                    }
                case CrashKind.UnexpectedShutdown:
                    groups.Add(new CrashGroup(CrashKind.UnexpectedShutdown, "power", "Unexpected shutdowns",
                        "Windows was not shut down cleanly: a power cut, a held power button, or a freeze. If it repeats, check the power supply, temperatures and drivers.",
                        count, list[0].TimeUtc, last.TimeUtc, count >= 3 ? Severity.Critical : Severity.Warn));
                    break;
                case CrashKind.AppCrash:
                    {
                        var module = list.GroupBy(e => e.Detail).OrderByDescending(x => x.Count()).First().Key;
                        var hint = ModuleHints.GetValueOrDefault(module,
                            module.Length > 0 ? $"It failed inside {module}. If this repeats, update or reinstall the app." : "If this repeats, update or reinstall the app.");
                        groups.Add(new CrashGroup(CrashKind.AppCrash, g.Key.Key, $"{last.Name} keeps closing unexpectedly",
                            hint, count, list[0].TimeUtc, last.TimeUtc, count >= 5 && recent ? Severity.Warn : Severity.Ok));
                        break;
                    }
                default:
                    groups.Add(new CrashGroup(CrashKind.AppHang, g.Key.Key, $"{last.Name} stopped responding",
                        "The app froze long enough for Windows to flag it. Close extra apps, update it, or check whether it is waiting on a slow disk or network.",
                        count, list[0].TimeUtc, last.TimeUtc, count >= 5 && recent ? Severity.Warn : Severity.Ok));
                    break;
            }
        }
        return groups
            .OrderByDescending(g => g.Severity == Severity.Critical ? 3 : g.Severity == Severity.Warn ? 2 : 1)
            .ThenByDescending(g => g.LastUtc)
            .ToList();
    }
}
