using WinDoctor.Core.Audit;
using Xunit;

namespace WinDoctor.Core.Tests;

public class RemovalGuardTests
{
    private const string Program = @"C:\Program Files\Acme\acme.exe";

    private static AuditEntry Task(
        string id = "AcmeUpdate", string path = @"\Acme\", string command = Program, bool enabled = true,
        bool missing = false, string company = "Acme Inc", bool? running = false) =>
        new(AuditKind.Task, id, path, id, command, "me", enabled, "", null, missing, true, company, running);

    private static AuditEntry Service(
        string id = "AcmeSvc", string command = "\"" + Program + "\"", bool enabled = true,
        bool missing = false, string company = "Acme Inc", bool? running = false) =>
        new(AuditKind.Service, id, "", id, command, "LocalSystem", enabled, "Auto", null, missing, true, company, running);

    private static Func<string, PathState> Probe(PathState state) => _ => state;

    [Fact]
    public void A_task_whose_program_is_gone_may_be_removed()
    {
        var d = RemovalGuard.Check(Task(missing: true), Probe(PathState.Missing));

        Assert.True(d.IsAllowed);
        Assert.Equal(RemovalVerdict.ProgramMissing, d.Verdict);
        Assert.Equal("Program no longer exists", d.Reason);
    }

    [Fact]
    public void A_disabled_service_with_an_existing_program_may_be_removed()
    {
        var d = RemovalGuard.Check(Service(enabled: false), Probe(PathState.Present));

        Assert.True(d.IsAllowed);
        Assert.Equal(RemovalVerdict.AlreadyDisabled, d.Verdict);
        Assert.Equal("Disabled", d.Reason);
    }

    [Theory]
    [InlineData(@"\Microsoft\Windows\Defrag\")]
    [InlineData(@"\microsoft\office\")]
    [InlineData(@"\Windows\Something\")]
    public void Tasks_in_microsoft_or_windows_folders_are_refused(string folder)
    {
        var d = RemovalGuard.Check(Task(path: folder, missing: true), Probe(PathState.Missing));

        Assert.False(d.IsAllowed);
        Assert.Equal(RemovalVerdict.MicrosoftOrWindows, d.Verdict);
    }

    [Theory]
    [InlineData("Microsoft Corporation")]
    [InlineData("Windows Defender Team")]
    public void Microsoft_and_windows_publishers_are_refused(string company)
    {
        var d = RemovalGuard.Check(Service(company: company, enabled: false), Probe(PathState.Present));

        Assert.Equal(RemovalVerdict.MicrosoftOrWindows, d.Verdict);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe -k netsvcs")]
    [InlineData(@"C:\Windows\Acme\acme.exe")]
    [InlineData(@"C:\Program Files\WindowsApps\Acme\acme.exe")]
    [InlineData(@"C:\Program Files\Microsoft\Acme\acme.exe")]
    [InlineData(@"D:\Stuff\system32\acme.exe")]
    public void Programs_in_windows_or_microsoft_locations_are_refused(string command)
    {
        var d = RemovalGuard.Check(Service(command: command, enabled: false), Probe(PathState.Present));

        Assert.Equal(RemovalVerdict.MicrosoftOrWindows, d.Verdict);
    }

    [Fact]
    public void A_running_service_with_an_existing_program_is_refused()
    {
        var d = RemovalGuard.Check(Service(running: true, enabled: false), Probe(PathState.Present));

        Assert.False(d.IsAllowed);
        Assert.Equal(RemovalVerdict.RunningOrUnknown, d.Verdict);
    }

    [Fact]
    public void An_unknown_run_state_is_refused()
    {
        var d = RemovalGuard.Check(Service(running: null, enabled: false), Probe(PathState.Present));

        Assert.Equal(RemovalVerdict.RunningOrUnknown, d.Verdict);
    }

    [Theory]
    [InlineData("WinDefend")]
    [InlineData("wuauserv")]
    [InlineData("RpcSs")]
    [InlineData("EventLog")]
    [InlineData("Dnscache")]
    public void System_critical_services_are_refused_even_when_disabled_and_missing(string name)
    {
        var d = RemovalGuard.Check(Service(id: name, enabled: false, missing: true), Probe(PathState.Missing));

        Assert.False(d.IsAllowed);
        Assert.Equal(RemovalVerdict.SystemCritical, d.Verdict);
    }

    [Theory]
    [InlineData(PathState.Unknown)]
    public void A_program_that_cannot_be_verified_is_refused(PathState state)
    {
        var d = RemovalGuard.Check(Task(missing: true), Probe(state));

        Assert.False(d.IsAllowed);
        Assert.Equal(RemovalVerdict.Unverifiable, d.Verdict);
    }

    [Fact]
    public void A_program_that_is_not_a_plain_path_is_refused()
    {
        var d = RemovalGuard.Check(Task(command: "powershell.exe -File x.ps1", enabled: false), Probe(PathState.Present));

        Assert.Equal(RemovalVerdict.Unverifiable, d.Verdict);
    }

    [Fact]
    public void An_enabled_entry_with_an_existing_program_is_in_use()
    {
        var d = RemovalGuard.Check(Task(), Probe(PathState.Present));

        Assert.False(d.IsAllowed);
        Assert.Equal(RemovalVerdict.InUse, d.Verdict);
    }

    [Fact]
    public void A_reader_that_says_missing_while_the_probe_says_present_is_refused()
    {
        var d = RemovalGuard.Check(Task(missing: true), Probe(PathState.Present));

        Assert.False(d.IsAllowed);
    }

    [Fact]
    public void A_reader_that_says_present_while_the_probe_says_missing_is_refused()
    {
        var d = RemovalGuard.Check(Task(missing: false), Probe(PathState.Missing));

        Assert.False(d.IsAllowed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad\nname")]
    [InlineData("a|b")]
    public void Unsafe_names_are_refused(string id)
    {
        var d = RemovalGuard.Check(Task(id: id, missing: true), Probe(PathState.Missing));

        Assert.Equal(RemovalVerdict.UnsafeName, d.Verdict);
    }

    [Fact]
    public void A_task_folder_must_be_a_rooted_task_path()
    {
        Assert.Equal(RemovalVerdict.UnsafeName, RemovalGuard.Check(Task(path: "Acme", missing: true), Probe(PathState.Missing)).Verdict);
    }

    [Fact]
    public void A_service_name_with_a_path_separator_is_refused()
    {
        var d = RemovalGuard.Check(Service(id: @"Acme\Svc", missing: true), Probe(PathState.Missing));

        Assert.Equal(RemovalVerdict.UnsafeName, d.Verdict);
    }

    [Fact]
    public void The_real_probe_calls_a_missing_file_missing_and_an_unusual_path_unknown()
    {
        var gone = Path.Combine(Path.GetTempPath(), "windoctor-" + Guid.NewGuid().ToString("N"), "nothing.exe");

        Assert.Equal(PathState.Missing, PathProbe.Check(gone));
        Assert.Equal(PathState.Present, PathProbe.Check(Environment.ProcessPath!));
        Assert.Equal(PathState.Unknown, PathProbe.Check(@"\\server\share\x.exe"));
        Assert.Equal(PathState.Unknown, PathProbe.Check("relative\\x.exe"));
        Assert.Equal(PathState.Unknown, PathProbe.Check(@"C:\a*b.exe"));
    }
}
