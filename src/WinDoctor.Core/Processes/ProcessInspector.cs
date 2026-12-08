using System.Diagnostics;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;

namespace WinDoctor.Core.Processes;

/// <summary>
/// Describes a file loaded by a process.
/// </summary>
/// <param name="Name">The file name.</param>
/// <param name="Path">The full path.</param>
/// <param name="SizeBytes">The size in bytes.</param>
public sealed record LoadedFile(string Name, string Path, long SizeBytes);

/// <summary>
/// Describes a TCP connection owned by a process.
/// </summary>
/// <param name="LocalAddress">The local IP address.</param>
/// <param name="LocalPort">The local port.</param>
/// <param name="RemoteAddress">The remote IP address.</param>
/// <param name="RemotePort">The remote port.</param>
/// <param name="State">The connection state.</param>
public sealed record TcpConnection(string LocalAddress, int LocalPort, string RemoteAddress, int RemotePort, string State)
{
    /// <summary>
    /// Gets whether the connection is listening for incoming connections.
    /// </summary>
    public bool IsListening => State == "Listening";
}

/// <summary>
/// Everything WinDoctor can read about one process without elevation. Read-only.
/// </summary>
public sealed record ProcessDetail(
    int Id, string Name, string? Path, string? CommandLine, int? ParentId, string? ParentName,
    DateTime? StartTimeUtc, int Threads, int Handles, long WorkingSetBytes, long PrivateBytes,
    IReadOnlyList<LoadedFile> Files, string? FilesError, IReadOnlyList<TcpConnection> Connections);

/// <summary>
/// Inspects the files and network connections of running processes.
/// </summary>
public static class ProcessInspector
{
    /// <summary>
    /// Reads one process. Returns null if it no longer exists.
    /// </summary>
    public static ProcessDetail? Describe(int pid)
    {
        Process p;

        try
        {
            p = Process.GetProcessById(pid);
        }
        catch
        {
            return null;
        }

        using (p)
        {
            try
            {
                var name = p.ProcessName;
                string? path = null; DateTime? start = null;

                try
                {
                    path = p.MainModule?.FileName;
                }
                catch
                {
                }

                try
                {
                    start = p.StartTime.ToUniversalTime();
                }
                catch
                {
                }

                var (cmd, parentId) = ReadWmi(pid);
                string? parentName = null;

                if (parentId is int pp && pp != pid)
                {
                    try
                    {
                        using var parent = Process.GetProcessById(pp);
                        parentName = parent.ProcessName;
                    }
                    catch
                    {
                    }
                }

                var (files, filesError) = ReadModules(p);
                var conns = ReadTcp().Where(c => c.Pid == pid).Select(c => c.Connection)
                    .OrderByDescending(c => c.IsListening).ThenBy(c => c.LocalPort).ToList();

                return new ProcessDetail(pid, name, path, cmd, parentId, parentName, start, p.Threads.Count, p.HandleCount,
                    p.WorkingSet64, p.PrivateMemorySize64, files, filesError, conns);
            }
            catch
            {
                return null;
            }
            // exited mid-read
        }
    }

    /// <summary>
    /// The EXE and DLL files this process has loaded. Windows refuses the read for protected processes.
    /// </summary>
    private static (IReadOnlyList<LoadedFile> Files, string? Error) ReadModules(Process p)
    {
        try
        {
            var list = new List<LoadedFile>();

            foreach (ProcessModule m in p.Modules)
            {
                long size = 0;

                try
                {
                    size = m.ModuleMemorySize;
                }
                catch
                {
                }

                list.Add(new LoadedFile(m.ModuleName, m.FileName, size));
            }

            return (list.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList(), null);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            // System and protected processes refuse the read; a 32-bit helper can't read a 64-bit process.
            return ([], "Windows does not allow reading this process without administrator rights.");
        }
    }

    private static (string? CommandLine, int? ParentId) ReadWmi(int pid)
    {
        try
        {
            using var s = new ManagementObjectSearcher($"SELECT CommandLine, ParentProcessId FROM Win32_Process WHERE ProcessId = {pid}");

            foreach (ManagementObject o in s.Get())
            {
                using (o)
                {
                    return (o["CommandLine"] as string, o["ParentProcessId"] is uint pp ? (int)pp : null);
                }
            }
        }
        catch
        {
        }

        return (null, null);
    }

    // ---- TCP connections (IPv4 + IPv6) with their owning process ----

    private static readonly string[] States =
        ["", "Closed", "Listening", "SYN sent", "SYN received", "Established", "FIN wait 1", "FIN wait 2",
         "Close wait", "Closing", "Last ACK", "Time wait", "Deleting"];

    private static string StateName(uint s) => s < States.Length ? States[s] : $"State {s}";
    private static int Port(uint raw) => (int)(((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF)); // network byte order

    /// <summary>
    /// Every TCP connection on the machine with the process that owns it.
    /// </summary>
    public static IReadOnlyList<(int Pid, TcpConnection Connection)> ReadTcp()
    {
        var all = new List<(int, TcpConnection)>();
        ReadTable(AfInet, 24, (b, o) =>
        {
            var state = (uint)Marshal.ReadInt32(b, o);
            var local = new IPAddress((uint)Marshal.ReadInt32(b, o + 4)).ToString();
            var lport = Port((uint)Marshal.ReadInt32(b, o + 8));
            var remote = new IPAddress((uint)Marshal.ReadInt32(b, o + 12)).ToString();
            var rport = Port((uint)Marshal.ReadInt32(b, o + 16));
            all.Add((Marshal.ReadInt32(b, o + 20), new TcpConnection(local, lport, remote, rport, StateName(state))));
        });
        ReadTable(AfInet6, 56, (b, o) =>
        {
            var local = ReadV6(b, o, Marshal.ReadInt32(b, o + 16));
            var lport = Port((uint)Marshal.ReadInt32(b, o + 20));
            var remote = ReadV6(b, o + 24, Marshal.ReadInt32(b, o + 40));
            var rport = Port((uint)Marshal.ReadInt32(b, o + 44));
            var state = (uint)Marshal.ReadInt32(b, o + 48);
            all.Add((Marshal.ReadInt32(b, o + 52), new TcpConnection(local, lport, remote, rport, StateName(state))));
        });

        return all;
    }

    private static string ReadV6(IntPtr buf, int offset, int scope)
    {
        var bytes = new byte[16];
        Marshal.Copy(buf + offset, bytes, 0, 16);

        return new IPAddress(bytes, scope).ToString();
    }

    private static void ReadTable(int family, int rowSize, Action<IntPtr, int> readRow)
    {
        var size = 0;
        const int InsufficientBuffer = 122;

        for (var attempt = 0; attempt < 4; attempt++) // the table can grow between the size query and the read
        {
            var buf = size == 0 ? IntPtr.Zero : Marshal.AllocHGlobal(size);

            try
            {
                var rc = GetExtendedTcpTable(buf, ref size, false, family, TcpTableOwnerPidAll, 0);

                if (rc == InsufficientBuffer)
                {
                    continue;
                }

                if (rc != 0 || buf == IntPtr.Zero)
                {
                    return;
                }

                var count = Marshal.ReadInt32(buf);

                for (var i = 0; i < count; i++)
                {
                    readRow(buf, 4 + i * rowSize);
                }

                return;
            }
            finally
            {
                if (buf != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
        }
    }

    private const int AfInet = 2, AfInet6 = 23, TcpTableOwnerPidAll = 5;

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern int GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int family, int tableClass, uint reserved);
}
