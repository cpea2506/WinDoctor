using WinDoctor.Core.Apps;
using WinDoctor.Core.Reports;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ReportStoreTests
{
    [Fact]
    public void File_names_are_timestamped_with_the_extension() =>
        Assert.Equal("WinDoctor-20261208-093005.html", ReportStore.FileNameFor(new DateTime(2026, 12, 8, 9, 30, 5), ".html"));

    [Fact]
    public void Save_creates_the_folder_and_writes_the_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "windoctor-rep-" + Guid.NewGuid().ToString("N"));

        try
        {
            var path = ReportStore.Save("<p>hi</p>", "html", new DateTime(2026, 1, 2, 3, 4, 5), dir);
            Assert.Equal("<p>hi</p>", File.ReadAllText(path));
            Assert.StartsWith(dir, path);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
            }
        }
    }
}
