using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Boot;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Crashes;
using WinDoctor.Core.Hardware;
using WinDoctor.Core.Models;
using WinDoctor.Core.Network;
using WinDoctor.Core.Restore;
using WinDoctor.Core.Startup;

namespace WinDoctor.Features.Diagnostics;

/// <summary>
/// Which read-only insight page a model loads.
/// </summary>
public enum InsightKind
{
    /// <summary>
    /// Blue screens, unexpected shutdowns and app crashes.
    /// </summary>
    Crashes,

    /// <summary>
    /// Disk health and battery wear.
    /// </summary>
    Hardware,

    /// <summary>
    /// Boot time and slow startup apps.
    /// </summary>
    Boot,

    /// <summary>
    /// DNS servers, Wi-Fi link and latency.
    /// </summary>
    Network,

    /// <summary>
    /// System Restore points.
    /// </summary>
    Restore,
}

/// <summary>
/// One read-only row: a status icon, a title, an explanation and a value on the right.
/// </summary>
public sealed class InsightRow(Severity level, string title, string detail, string value = "")
{
    /// <summary>
    /// The row's headline.
    /// </summary>
    public string Title { get; } = title;

    /// <summary>
    /// The explanation shown under the title.
    /// </summary>
    public string Detail { get; } = detail;

    /// <summary>
    /// The short value shown on the right.
    /// </summary>
    public string Value { get; } = value;

    /// <summary>
    /// How serious the row is.
    /// </summary>
    public Severity Level { get; } = level;

    /// <summary>
    /// Whether the row is healthy.
    /// </summary>
    public bool IsOk => Level == Severity.Ok;

    /// <summary>
    /// Whether the row is a warning.
    /// </summary>
    public bool IsWarn => Level == Severity.Warn;

    /// <summary>
    /// Whether the row is critical.
    /// </summary>
    public bool IsCritical => Level == Severity.Critical;

    /// <summary>
    /// Whether the row is informational only.
    /// </summary>
    public bool IsInfo => Level == Severity.Skipped;
}

/// <summary>
/// Loads one of the read-only insight pages (crashes, disk and battery, boot time, network). Never invents data: what cannot be read becomes a notice.
/// </summary>
public sealed partial class InsightModel : ObservableObject
{
    private readonly InsightKind _kind;
    private readonly IDialogService _dialogs;
    private CancellationTokenSource? _cts;

    /// <summary>
    /// Creates the model for one kind of insight page.
    /// </summary>
    public InsightModel(InsightKind kind, IDialogService dialogs)
    {
        _dialogs = dialogs;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsBusy))
            {
                RefreshCommand.NotifyCanExecuteChanged();
                RunActionCommand.NotifyCanExecuteChanged();
                CreateRestorePointCommand.NotifyCanExecuteChanged();
            }
        };
        _kind = kind;
        (Title, Description, SecondaryText, EmptyGlyph, EmptyTitle, EmptyMessage) = kind switch
        {
            InsightKind.Crashes => (Strings.Get("S_e94f808d7c", "Crashes"), Strings.Get("S_f6f2d83619", "Blue screens, unexpected shutdowns and app crashes from the last 30 days, grouped by cause and explained. This page only reads the Windows event log."),
                "", "", Strings.Get("S_672454902a", "No crashes in the last 30 days"), Strings.Get("S_f239ed04a3", "Windows did not record any blue screens, unexpected shutdowns or app crashes. That is a good sign.")),
            InsightKind.Hardware => (Strings.Get("S_80b8914df8", "Disk and battery"), Strings.Get("S_d7855af0fc", "Drive health as Windows reports it, and how much charge your battery still holds compared with when it was new."),
                "", "", Strings.Get("S_de8ba52c73", "Nothing to report"), Strings.Get("S_744cfc129d", "Windows did not report any drives or a battery.")),
            InsightKind.Boot => (Strings.Get("S_b721c3cc1d", "Boot time"), Strings.Get("S_48d003afb7", "How long Windows took to start, and which startup apps Windows measured as slowing it. Turn those off in Startup to save time."),
                "", "", Strings.Get("S_a59a16f634", "No boot timings yet"), Strings.Get("S_e08d77be58", "Windows has not recorded a boot measurement yet. Restart the PC and check again.")),
            InsightKind.Restore => (Strings.Get("S_c350e99f09", "Restore points"), Strings.Get("S_040e96a98b", "System Restore snapshots you can roll Windows back to. Windows only lets administrators list or create them, so each action asks for approval first."),
                Strings.Get("S_747f10a12a", "Create restore point"), "\uE777", Strings.Get("S_111da53128", "No restore points found"), Strings.Get("S_c2ed8c182f", "Windows did not list any restore points. System Protection may be off for your system drive.")),
            _ => (Strings.Get("S_53ebc572b4", "Network"), Strings.Get("S_f2691109da", "DNS servers, Wi-Fi signal and link speed, and a simple latency test. The test pings your router and Cloudflare's public DNS (1.1.1.1) four times each, only when you press it."),
                Strings.Get("S_a2b1e58a1b", "Test latency"), "", Strings.Get("S_6f1b4461d9", "No active network"), Strings.Get("S_eace1713a8", "No connected network adapter was found.")),
        };
        Status = Strings.Get("S_11852e432f", "Press Refresh to read.");
    }

    /// <summary>
    /// The page title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// The text under the page title.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// The label of the secondary button, or empty when there is none.
    /// </summary>
    public string SecondaryText { get; }

    /// <summary>
    /// The icon glyph of the secondary button.
    /// </summary>
    public string EmptyGlyph { get; }

    /// <summary>
    /// The headline shown when there is nothing to list.
    /// </summary>
    public string EmptyTitle { get; }

    /// <summary>
    /// The explanation shown when there is nothing to list.
    /// </summary>
    public string EmptyMessage { get; }

    /// <summary>
    /// Which insight page this model loads.
    /// </summary>
    public InsightKind Kind => _kind;

    /// <summary>
    /// The rows currently shown.
    /// </summary>
    public ObservableCollection<InsightRow> Rows { get; } = [];

    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool ShowLoading { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool HasNotice { get; set; }
    [ObservableProperty] public partial string NoticeText { get; set; } = "";
    [ObservableProperty] public partial NoticeLevel NoticeSeverity { get; set; } = NoticeLevel.Info;
    [ObservableProperty] public partial bool HasAction { get; set; }
    [ObservableProperty] public partial string ActionText { get; set; } = "";

    /// <summary>
    /// Whether the page has a secondary button.
    /// </summary>
    public bool HasSecondary => SecondaryText.Length > 0;

    /// <summary>
    /// Only the restore-points page has a second button (create).
    /// </summary>
    public bool ShowsSecondary => _kind == InsightKind.Restore;

    /// <summary>
    /// Cancels a read that is still running.
    /// </summary>
    public void Cancel() => _cts?.Cancel();

    /// <summary>
    /// Reads the page's data again and replaces the rows.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true; ShowLoading = Rows.Count == 0; IsEmpty = false; HasNotice = false; HasAction = false;
        Status = Strings.Get("S_ae18b70a52", "Reading…");
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            var (rows, notes, action) = await Task.Run(() => LoadAsync(ct), ct);
            SetRows(rows);
            HasNotice = notes.Count > 0;
            NoticeText = string.Join(" ", notes);
            NoticeSeverity = NoticeLevel.Info;
            HasAction = action is not null;
            ActionText = action ?? "";
            IsEmpty = rows.Count == 0;
            Status = rows.Count == 0 ? Strings.Get("S_ef7ddcd452", "Nothing to show.") : Strings.F("S_b2dc10d0c7", "{0} item(s).", rows.Count);
        }
        catch (OperationCanceledException)
        {
            Status = Strings.Get("S_d3e4142ff7", "Cancelled.");
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_acc7fa7f16", "Could not read: {0}", ex.Message);
        }
        finally
        {
            IsBusy = false;
            ShowLoading = false;
        }
    }

    /// <summary>
    /// Boot only: one UAC prompt to read the locked log, then show the result.
    /// </summary>
    private bool CanRun() => !IsBusy;

    /// <summary>
    /// Boot and Restore: one UAC prompt to read a locked source. Network: the latency test.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    public async Task RunActionAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (_kind == InsightKind.Network)
        {
            await RunLatencyAsync();

            return;
        }

        if (_kind == InsightKind.Restore)
        {
            await ReadRestorePointsAsync();

            return;
        }

        if (_kind != InsightKind.Boot)
        {
            return;
        }

        IsBusy = true; Status = Strings.Get("S_8bf526df26", "Waiting for administrator approval…");

        try
        {
            var r = await BootReader.ReadElevatedAsync();

            if (r.Status == BootReadStatus.Ok)
            {
                SetRows(BootRows(r.Report, []));
                HasNotice = false; HasAction = false; IsEmpty = false;
                Status = Strings.F("S_f76bc0a4ec", "{0} item(s), read with administrator approval.", Rows.Count);
            }
            else
            {
                HasNotice = true; NoticeText = r.Message;
                Status = r.Message;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static List<InsightRow> GuidanceRows() =>
    [
        new(Severity.Skipped, Strings.Get("S_508d43d8d9", "Turn System Protection on"), Strings.Get("Restore_S_508d43d8d9", "Search Start for \"Create a restore point\", pick your system drive, choose Configure, and turn protection on. Without it Windows cannot make restore points.")),
        new(Severity.Skipped, Strings.Get("S_f16c5d14fe", "Go back to a restore point"), Strings.Get("S_43bdcda5bb", "Press Win+R, type rstrui and press Enter, then choose a point. Windows restarts; documents are kept, but apps and drivers installed after that point are removed.")),
        new(Severity.Skipped, Strings.Get("S_236c41d9e3", "When to make one"), Strings.Get("S_a40bbf8c60", "Before installing a driver, running a Maintenance repair, or changing system settings. Windows normally allows one new point every 24 hours.")),
    ];

    private async Task ReadRestorePointsAsync()
    {
        IsBusy = true; Status = Strings.Get("S_8bf526df26", "Waiting for administrator approval…");

        try
        {
            var r = await RestorePoints.ReadAsync();

            if (r.Status != RestoreStatus.Ok)
            {
                HasNotice = true;
                NoticeText = r.Message;
                Status = r.Message;

                return;
            }

            var rows = r.Points.Select(p => new InsightRow(Severity.Ok, p.Description.Length > 0 ? p.Description : Strings.Get("S_63dc3fda1a", "Restore point"),
                Strings.F("S_98120626ab", "{0} · created {1:d MMM yyyy HH:mm}", p.Type, p.CreatedLocal), p.CreatedLocal.ToString("d MMM"))).ToList();
            HasNotice = rows.Count == 0;
            NoticeText = rows.Count == 0 ? Strings.Get("S_d8519a2279", "No restore points exist. System Protection may be off for your system drive; the first guidance row explains how to turn it on.") : "";
            SetRows(rows.Concat(GuidanceRows()).ToList());
            HasAction = false; IsEmpty = false;
            Status = Strings.F("S_c492ea7e17", "{0} restore point(s), read with administrator approval.", rows.Count);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Creates a restore point (one UAC prompt). The page confirms with the user before calling this.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task CreateRestorePointAsync()
    {
        if (!await _dialogs.ConfirmAsync(Strings.Get("S_3580deaa28", "Create a restore point?"),
                Strings.Get("S_19e15c7009", "Windows asks for administrator approval, then saves a snapshot of system files and settings. It can take a minute. Windows normally allows one new point every 24 hours."),
                Strings.Get("S_747f10a12a", "Create restore point")))
        {
            return;
        }

        await RunSecondaryAsync();
    }

    private async Task RunSecondaryAsync()
    {
        if (IsBusy || _kind != InsightKind.Restore)
        {
            return;
        }

        IsBusy = true; Status = Strings.Get("S_8bf526df26", "Waiting for administrator approval…");

        try
        {
            var text = Strings.F("S_c75cfb1304", "WinDoctor {0:yyyy-MM-dd HH:mm}", DateTime.Now);
            var r = RestorePointDescription.TryCreate(text, out var description)
                ? await RestorePoints.CreateAsync(description)
                : RestoreCreateResult.Failed("That description is not allowed.");
            HasNotice = true;
            NoticeSeverity = r.Status == RestoreStatus.Ok ? NoticeLevel.Success : NoticeLevel.Warning;
            NoticeText = r.Status == RestoreStatus.Ok ? Strings.Get("S_4051b27c86", "Restore point created. Press Read with administrator approval to see it in the list.") : r.Message;
            Status = r.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunLatencyAsync()
    {
        IsBusy = true; Status = Strings.Get("S_c79f4ea7e6", "Testing latency…");

        try
        {
            var results = new List<LatencyResult>();

            if (await Task.Run(NetworkInfo.DefaultGateway) is { } gw)
            {
                results.Add(await NetworkInfo.PingAsync(gw, Strings.Get("S_4950c92df6", "Your router")));
            }

            results.Add(await NetworkInfo.PingAsync("1.1.1.1", Strings.Get("S_8aed63655c", "Internet (Cloudflare DNS)")));

            foreach (var old in Rows.Where(r => r.Title.StartsWith("Latency", StringComparison.Ordinal)).ToList())
            {
                Rows.Remove(old);
            }

            foreach (var r in results)
            {
                var (level, text) = NetworkInfo.RateLatency(r);
                Rows.Add(new InsightRow(level, Strings.F("S_def3413a57", "Latency to {0}", r.Label), Strings.F("S_bd43f6ef10", "{0} · {1} of {2} replies · {3}", r.Target, r.Received, r.Sent, text),
                    r.Received == 0 ? Strings.Get("S_d12bee0760", "No reply") : $"{r.AverageMs:0} ms"));
            }

            IsEmpty = false;
            Status = Strings.Get("S_348a069c1d", "Latency test finished.");
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_84117b6fe9", "Latency test failed: {0}", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetRows(List<InsightRow> rows)
    {
        Rows.Clear();

        foreach (var r in rows)
        {
            Rows.Add(r);
        }
    }

    private async Task<(List<InsightRow> Rows, List<string> Notes, string? Action)> LoadAsync(CancellationToken ct)
    {
        switch (_kind)
        {
            case InsightKind.Crashes:
                {
                    var report = CrashReader.Read(30, ct);
                    var rows = CrashAnalyzer.Group(report.Events, DateTime.UtcNow).Select(g => new InsightRow(
                        g.Severity, g.Title,
                        Strings.F("S_7ada64e0d1", "{0} Last seen {1:d MMM yyyy HH:mm}", g.Explanation, g.LastUtc.ToLocalTime()) + (g.Count > 1 ? Strings.F("S_a5aee48f12", ", first {0:d MMM}.", g.FirstUtc.ToLocalTime()) : "."),
                        g.Count == 1 ? Strings.Get("Crash_oneTime", "1 time") : Strings.F("S_72f0ed16b6", "{0} times", g.Count))).ToList();

                    if (report.Minidumps.Count > 0)
                    {
                        rows.Add(new InsightRow(Severity.Skipped, Strings.Get("S_ad22fcbb44", "Crash dump files"),
                            Strings.F("S_68433f8053", "{0} dump(s) in {1}, newest {2:d MMM yyyy}. WinDoctor lists them but does not open or delete them.", report.Minidumps.Count, CrashReader.MinidumpFolder, report.Minidumps[0].ModifiedUtc.ToLocalTime()),
                            FileSize.Format(report.Minidumps.Sum(m => m.Bytes))));
                    }

                    return (rows, report.Notes.ToList(), null);
                }

            case InsightKind.Hardware:
                {
                    var hw = HardwareHealth.Read();
                    var rows = new List<InsightRow>();

                    foreach (var d in hw.Disks)
                    {
                        var (level, text) = HardwareHealth.RateDisk(d);
                        var bits = new List<string> { string.Join(" · ", new[] { d.MediaType, d.BusType, FileSize.Format(d.SizeBytes) }.Where(s => s.Length > 0)), text };

                        if (d.WearPercent is { } w)
                        {
                            bits.Add(Strings.F("S_2b70fa476e", "Write life used: {0}%.", w));
                        }

                        if (d.TemperatureC is { } t)
                        {
                            bits.Add(Strings.F("S_328a3f37a1", "Temperature: {0} C.", t));
                        }

                        if (d.PowerOnHours is { } h)
                        {
                            bits.Add(HardwareHealth.FormatHours(h) + ".");
                        }

                        rows.Add(new InsightRow(level, d.Name, string.Join(" ", bits),
                            d.HealthStatus switch { 0 => Strings.Get("S_80ea156e1b", "Healthy"), 1 => Strings.Get("S_e9c4556335", "Warning"), 2 => Strings.Get("S_718edf7593", "Unhealthy"), _ => Strings.Get("S_bc7819b34f", "Unknown") }));
                    }

                    if (hw.Battery is { } b)
                    {
                        var (level, text) = HardwareHealth.RateBattery(b.HealthPercent);
                        rows.Add(new InsightRow(level, Strings.Get("S_4a9be042af", "Battery"),
                            Strings.F("S_7d35644d85", "Holds {0:N0} mWh when full, against {1:N0} mWh when new. {2}", b.FullChargeMilliwattHours, b.DesignMilliwattHours, text), $"{b.HealthPercent}%"));
                    }
                    else if (!hw.HasBattery)
                    {
                        rows.Add(new InsightRow(Severity.Skipped, Strings.Get("S_4a9be042af", "Battery"), Strings.Get("S_28e4223733", "This PC has no battery, so there is nothing to measure.")));
                    }

                    return (rows, hw.Notes.ToList(), null);
                }

            case InsightKind.Boot:
                {
                    // Always-available facts first; the log-based timings follow when Windows allows reading them.
                    var rows = new List<InsightRow>();
                    var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
                    rows.Add(new InsightRow(Severity.Skipped, Strings.Get("S_d2dda45372", "Last restart"), Strings.F("S_56ae3ca807", "This PC has been running since {0:d MMM HH:mm}.", DateTime.Now - up), UptimeShort(up)));
                    var startup = StartupScanner.Scan();
                    var on = startup.Count(s => s.Enabled);
                    rows.Add(new InsightRow(on > 12 ? Severity.Warn : Severity.Ok, Strings.Get("S_4e6348cec4", "Startup programs"),
                        Strings.F("S_9ef82db2fc", "{0} of {1} startup items are turned on. More of them means a slower sign-in. Manage them in Startup.", on, startup.Count), $"{on} on"));

                    var read = BootReader.ReadDirect();
                    var notes = new List<string>();
                    string? action = null;

                    if (read.Status == BootReadStatus.Ok)
                    {
                        rows.AddRange(BootRows(read.Report, startup));
                    }
                    else
                    {
                        notes.Add(read.Message);

                        if (read.Status == BootReadStatus.NeedsAdministrator)
                        {
                            notes.Add(Strings.Get("S_430b3d4e98", "Boot times and per-app impact are not shown until you allow a one-time read."));
                            action = Strings.Get("S_18bc9c2e40", "Read with administrator approval");
                        }
                    }

                    return (rows, notes, action);
                }

            case InsightKind.Restore:
                return (GuidanceRows(),
                    [Strings.Get("S_b518bfabc0", "Restore points are only visible to administrators. Press the button to read them once with administrator approval.")],
                    Strings.Get("S_18bc9c2e40", "Read with administrator approval"));

            default:
                {
                    var rows = new List<InsightRow>();
                    var wifi = await NetworkInfo.ReadWifiAsync(ct);

                    if (wifi is not null)
                    {
                        var (level, text) = NetworkInfo.RateSignal(wifi.SignalPercent);
                        var link = string.Join(" · ", new[]
                        {
                        wifi.RadioType, wifi.Channel is not null ? Strings.F("S_b58282bfab", "channel {0}", wifi.Channel) : null,
                        wifi.ReceiveMbps is not null ? Strings.F("S_ec5cb01678", "down {0} Mbps", wifi.ReceiveMbps) : null,
                        wifi.TransmitMbps is not null ? Strings.F("S_1efd4361f6", "up {0} Mbps", wifi.TransmitMbps) : null,
                    }.Where(s => !string.IsNullOrEmpty(s)));
                        rows.Add(new InsightRow(level, $"Wi-Fi: {wifi.Ssid}", $"{text} {link}".Trim(), $"{wifi.SignalPercent}%"));
                    }

                    foreach (var d in NetworkInfo.ReadDns())
                    {
                        rows.Add(new InsightRow(Severity.Skipped, Strings.F("S_6eacfddc54", "DNS: {0}", d.Adapter), string.Join(", ", d.Servers), Strings.F("S_649df36bc2", "{0} server(s)", d.Servers.Count)));
                    }

                    return (rows, wifi is null ? [Strings.Get("S_6e4683ab86", "No Wi-Fi connection was found (or Windows is not set to English, which the Wi-Fi reader needs). Wired and DNS details are shown when available.")] : [], Strings.Get("S_a2b1e58a1b", "Test latency"));
                }
        }
    }

    private static List<InsightRow> BootRows(BootReport report, IReadOnlyList<StartupItem> startup)
    {
        var rows = new List<InsightRow>();

        foreach (var b in report.Boots.Take(5))
        {
            rows.Add(new InsightRow(b.IsDegradation ? Severity.Warn : Severity.Ok,
                Strings.F("S_e2ae35054a", "Boot on {0:d MMM yyyy HH:mm}", b.TimeUtc.ToLocalTime()),
                Strings.F("S_fc46688dab", "Windows reached the desktop in {0}, then spent {1} finishing background startup.", BootAnalyzer.Seconds(b.MainPathMs), BootAnalyzer.Seconds(b.PostBootMs)) + (b.IsDegradation ? Strings.Get("Boot_flagged", " Windows flagged this boot as slower than usual.") : ""),
                BootAnalyzer.Seconds(b.BootMs)));
        }

        foreach (var a in BootAnalyzer.TopApps(report))
        {
            var toggle = BootAnalyzer.IsSwitchableInStartup(a, startup);
            rows.Add(new InsightRow(a.DegradationMs >= 5000 ? Severity.Warn : Severity.Skipped, a.Name,
                Strings.F("S_b47d907255", "Windows measured this app as adding about {0} to a boot. ", BootAnalyzer.Seconds(a.DegradationMs)) +
                (toggle ? Strings.Get("S_edb1353510", "You can turn it off in Startup to save about that much. It is Windows' own measurement, so the real saving may differ.") : Strings.Get("S_43b6acbd24", "It is not a startup item you can switch off here.")),
                $"+{BootAnalyzer.Seconds(a.DegradationMs)}"));
        }

        return rows;
    }

    private static string UptimeShort(TimeSpan t)
    {
        var (days, hours, minutes) = WinDoctor.Core.Formatting.RelativeTime.Uptime(t);

        return days > 0 ? $"{days} d {hours} h" : Strings.F("S_21a0c7a3a8", "{0} h {1} min", hours, minutes);
    }
}
