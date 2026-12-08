using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinDoctor.Core.Diagnostics;

/// <summary>
/// Reads CPU, memory, disk, power and the busiest processes. Keep one instance: CPU % is a delta between calls.
/// </summary>
public sealed class HealthSampler
{
    private ulong _idle, _kernel, _user;
    private bool _haveCpuBaseline;
    private DateTime _lastProcTime = DateTime.MinValue;
    private readonly Dictionary<int, TimeSpan> _lastProcCpu = new();

    /// <summary>
    /// Takes a reading of CPU, memory, disk, power and the busiest processes.
    /// </summary>
    public HealthSnapshot Sample()
    {
        var cpu = ReadCpu();
        var (usedPct, usedBytes, totalBytes) = ReadMemory();

        return new HealthSnapshot(
            cpu, usedPct, usedBytes, totalBytes,
            ReadSystemDriveFreePercent(),
            ReadBatterySaver(),
            TimeSpan.FromMilliseconds(Environment.TickCount64),
            ReadTopProcesses(8));
    }

    private double ReadCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return 0;
        }

        ulong i = idle.ToUlong(), k = kernel.ToUlong(), u = user.ToUlong();
        double result = 0;

        if (_haveCpuBaseline)
        {
            ulong di = i - _idle, dk = k - _kernel, du = u - _user;
            var total = dk + du; // kernel time already includes idle
            if (total > 0)
            {
                result = Math.Clamp(100.0 * (total - di) / total, 0, 100);
            }
        }

        (_idle, _kernel, _user, _haveCpuBaseline) = (i, k, u, true);

        return result;
    }

    private static (double Pct, long Used, long Total) ReadMemory()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };

        if (!GlobalMemoryStatusEx(ref m))
        {
            return (0, 0, 0);
        }

        var total = (long)m.ullTotalPhys;
        var used = total - (long)m.ullAvailPhys;

        return (m.dwMemoryLoad, used, total);
    }

    private static double ReadSystemDriveFreePercent()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";
            var d = new DriveInfo(root);

            return d.TotalSize == 0 ? 100 : 100.0 * d.AvailableFreeSpace / d.TotalSize;
        }
        catch
        {
            return 100;
        }
    }

    private static bool ReadBatterySaver() =>
        GetSystemPowerStatus(out var p) && (p.SystemStatusFlag & 1) != 0;

    private IReadOnlyList<ProcessSample> ReadTopProcesses(int count)
    {
        var now = DateTime.UtcNow;
        var elapsed = _lastProcTime == DateTime.MinValue ? 0 : (now - _lastProcTime).TotalSeconds;
        var current = new Dictionary<int, TimeSpan>();
        var list = new List<ProcessSample>();

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                TimeSpan cpu = p.TotalProcessorTime;
                current[p.Id] = cpu;
                double pct = 0;

                if (elapsed > 0 && _lastProcCpu.TryGetValue(p.Id, out var prev))
                {
                    pct = Math.Clamp(100.0 * (cpu - prev).TotalSeconds / (elapsed * Environment.ProcessorCount), 0, 100);
                }

                list.Add(new ProcessSample(p.ProcessName, p.Id, pct, p.WorkingSet64));
            }
            catch
            {
                /* access denied or exited */
            }
            finally
            {
                p.Dispose();
            }
        }

        _lastProcCpu.Clear();

        foreach (var kv in current)
        {
            _lastProcCpu[kv.Key] = kv.Value;
        }

        _lastProcTime = now;

        return list.OrderByDescending(x => x.CpuPercent).ThenByDescending(x => x.WorkingSetBytes).Take(count).ToList();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint Low, High;
        public readonly ulong ToUlong() => ((ulong)High << 32) | Low;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
}
