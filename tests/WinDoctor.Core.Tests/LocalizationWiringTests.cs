using System.Text.RegularExpressions;
using Xunit;

namespace WinDoctor.Core.Tests;

/// <summary>
/// Guards the localization wiring: a reused x:Uid or a stray resource property crashes the app when the page loads.
/// </summary>
public class LocalizationWiringTests
{
    private static string? AppFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "WinDoctor")))
        {
            dir = dir.Parent;
        }

        return dir is null ? null : Path.Combine(dir.FullName, "src", "WinDoctor");
    }

    [Fact]
    public void No_uid_is_used_twice_on_one_page_unless_it_is_a_shared_name()
    {
        var app = AppFolder();
        if (app is null)
        {
            return; // sources not next to the tests
        }

        var shared = new Regex("^(Btn_|Nav_|NavHeader_|Card_|Title_)");
        foreach (var file in Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories).Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\")))
        {
            var dups = Regex.Matches(File.ReadAllText(file), "x:Uid=\"([^\"]+)\"").Select(m => m.Groups[1].Value)
                .Where(u => !shared.IsMatch(u)).GroupBy(u => u).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(dups.Count == 0, $"{Path.GetFileName(file)} reuses x:Uid {string.Join(", ", dups)}");
        }
    }

    [Fact]
    public void Resource_file_has_no_duplicate_names_and_every_xaml_uid_has_an_entry()
    {
        var app = AppFolder();
        if (app is null)
        {
            return;
        }

        var resw = File.ReadAllText(Path.Combine(app, "Resources", "en-US", "Resources.resw"));
        var names = Regex.Matches(resw, "<data name=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Empty(names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key));
        var uids = names.Select(n => n.Split('.')[0]).ToHashSet();
        foreach (var file in Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories).Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\")))
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "x:Uid=\"([^\"]+)\""))
            {
                Assert.True(uids.Contains(m.Groups[1].Value), $"{Path.GetFileName(file)}: x:Uid '{m.Groups[1].Value}' has no entry in Resources.resw");
            }
        }
    }
}
