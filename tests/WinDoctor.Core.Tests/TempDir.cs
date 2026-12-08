using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using Xunit;

namespace WinDoctor.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wd-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string File(string rel, int bytes = 10, DateTime? when = null)
    {
        var p = System.IO.Path.Combine(Path, rel);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
        System.IO.File.WriteAllBytes(p, new byte[bytes]);

        if (when is { } w)
        {
            System.IO.File.SetLastWriteTimeUtc(p, w);
            System.IO.File.SetLastAccessTimeUtc(p, w);
            System.IO.File.SetCreationTimeUtc(p, w);
        }

        return p;
    }

    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}
