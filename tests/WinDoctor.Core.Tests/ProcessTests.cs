using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using WinDoctor.Core.Processes;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ProcessTests
{
    [Fact]
    public void Sampler_lists_this_process_and_reports_cpu_after_second_sample()
    {
        var sampler = new ProcessSampler();
        var first = sampler.Sample();
        Assert.Contains(first, p => p.Id == Environment.ProcessId);
        Assert.All(first, p => Assert.Equal(0, p.CpuPercent)); // no baseline yet

        var end = DateTime.UtcNow.AddMilliseconds(300);

        while (DateTime.UtcNow < end)
        {
        }
        // burn a little CPU so the delta is measurable
        var second = sampler.Sample();
        var me = second.Single(p => p.Id == Environment.ProcessId);
        Assert.InRange(me.CpuPercent, 0, 100);
        Assert.True(me.WorkingSetBytes > 0);
        Assert.True(me.Threads > 0);
    }

    [Fact]
    public void Describe_returns_modules_command_line_and_parent_for_this_process()
    {
        var d = ProcessInspector.Describe(Environment.ProcessId);
        Assert.NotNull(d);
        Assert.Equal(Environment.ProcessId, d!.Id);
        Assert.NotEmpty(d.Files);
        Assert.Contains(d.Files, f => f.Name.Equals("WinDoctor.Core.dll", StringComparison.OrdinalIgnoreCase));
        Assert.False(string.IsNullOrEmpty(d.CommandLine));
        Assert.NotNull(d.ParentId);
        Assert.True(d.PrivateBytes > 0);
    }

    [Fact]
    public void Describe_returns_null_for_a_process_that_does_not_exist()
    {
        Assert.Null(ProcessInspector.Describe(int.MaxValue));
    }

    [Fact]
    public void Tcp_listener_in_this_process_shows_up_with_its_port()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var d = ProcessInspector.Describe(Environment.ProcessId)!;
            Assert.Contains(d.Connections, c => c.LocalPort == port && c.IsListening && c.LocalAddress == "127.0.0.1");
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public void Tcp_connection_reports_remote_end_and_state()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using var client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            using var server = listener.AcceptTcpClient();
            var d = ProcessInspector.Describe(Environment.ProcessId)!;
            Assert.Contains(d.Connections, c => c.RemotePort == port && c.State == "Established");
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public void Protected_process_gives_a_reason_instead_of_throwing()
    {
        // PID 4 is "System"; its modules cannot be read, but Describe must still answer.
        var d = ProcessInspector.Describe(4);

        if (d is null)
        {
            return; // not present on this machine
        }

        Assert.Equal(4, d.Id);
        Assert.True(d.Files.Count > 0 || d.FilesError is not null); // either readable, or it says why not
    }
}
