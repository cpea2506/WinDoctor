using WinDoctor.Core.Audit;
using Xunit;

namespace WinDoctor.Core.Tests;

public class RemovalScriptTests
{
    private const string Folder = @"C:\Users\me\AppData\Local\WinDoctor\removed-entries\20261209-013852";

    private static AuditEntry Task(string id, string path = @"\Acme\") =>
        new(AuditKind.Task, id, path, id, @"C:\a\a.exe", "me", false, "", null, true, null, "Acme", false);

    private static AuditEntry Service(string id) =>
        new(AuditKind.Service, id, "", id, @"C:\a\a.exe", "LocalSystem", false, "Auto", null, true, null, "Acme", false);

    [Fact]
    public void A_task_is_backed_up_as_xml_and_only_then_unregistered()
    {
        var script = RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Task("Acme Update")]))!;

        Assert.Contains("schtasks.exe /query /tn '\\Acme\\Acme Update' /xml", script);
        Assert.Contains($"'{Folder}\\task-001.xml'", script);
        Assert.Contains("Unregister-ScheduledTask -TaskPath '\\Acme\\' -TaskName 'Acme Update' -Confirm:$false", script);
        Assert.True(script.IndexOf("Set-Content", StringComparison.Ordinal) < script.IndexOf("Unregister-ScheduledTask", StringComparison.Ordinal));
        Assert.Contains("Length -gt 0", script);
    }

    [Fact]
    public void A_service_is_backed_up_twice_and_only_then_deleted()
    {
        var script = RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Service("AcmeSvc")]))!;

        Assert.Contains("sc.exe qc 'AcmeSvc'", script);
        Assert.Contains(@"reg.exe export 'HKLM\SYSTEM\CurrentControlSet\Services\AcmeSvc'", script);
        Assert.Contains("sc.exe delete 'AcmeSvc'", script);
        Assert.True(script.IndexOf("reg.exe export", StringComparison.Ordinal) < script.IndexOf("sc.exe delete", StringComparison.Ordinal));
        Assert.Contains("$LASTEXITCODE -eq 0", script);
    }

    [Fact]
    public void Quotes_in_names_stay_inside_their_literal()
    {
        var script = RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Task("a'; Remove-Item C:\\ -Recurse; '")]))!;

        Assert.Contains("''; Remove-Item", script);
        Assert.DoesNotContain("-TaskName 'a'; Remove", script);
    }

    [Fact]
    public void Unsafe_names_produce_no_script()
    {
        Assert.Null(RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Task("bad\nname")])));
        Assert.Null(RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Task("ok", path: "no-slashes")])));
        Assert.Null(RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Service(@"a\b")])));
        Assert.Null(RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan([Service("a*b")])));
    }

    [Fact]
    public void An_empty_or_oversized_batch_produces_no_script()
    {
        Assert.Null(RemovalScripts.BuildRemove(Folder, []));

        var many = Enumerable.Range(0, RemovalScripts.MaxEntries + 1).Select(i => Task("T" + i)).ToList();

        Assert.Null(RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan(many)));
        Assert.NotNull(RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan(many.Take(RemovalScripts.MaxEntries).ToList())));
    }

    [Fact]
    public void A_whole_batch_stays_far_below_the_command_line_limit()
    {
        var entries = Enumerable.Range(0, RemovalScripts.MaxEntries).Select(i => i % 2 == 0 ? Service("Service" + i) : Task("Task" + i)).ToList();
        var script = RemovalScripts.BuildRemove(Folder, RemovalBackup.Plan(entries))!;
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));

        Assert.True(encoded.Length < 20000);
    }

    [Fact]
    public void Restore_recreates_a_task_from_its_xml_and_a_service_from_its_reg_file()
    {
        var plan = RemovalBackup.Plan([Task("Acme Update"), Service("AcmeSvc")]);
        var manifest = RemovalBackup.ToManifest(DateTime.UtcNow, plan);

        var task = RemovalScripts.BuildRestore(Folder, manifest.Items[0])!;
        var service = RemovalScripts.BuildRestore(Folder, manifest.Items[1])!;

        Assert.Equal($"schtasks.exe /create /tn '\\Acme\\Acme Update' /xml '{Folder}\\task-001.xml' /f | Out-Null", task);
        Assert.Equal($"reg.exe import '{Folder}\\service-002.reg' | Out-Null", service);
    }

    [Fact]
    public void Restore_refuses_a_manifest_that_names_a_path_instead_of_a_file()
    {
        var item = new RemovalManifestItem(AuditKind.Task, "A", @"\Acme\", "A", "", @"..\..\evil.xml", null);

        Assert.Null(RemovalScripts.BuildRestore(Folder, item));
        Assert.Null(RemovalScripts.BuildRestore(Folder, item with { Kind = AuditKind.Service, BackupFile = "service-001.txt", RegFile = @"..\x.reg" }));
    }
}
