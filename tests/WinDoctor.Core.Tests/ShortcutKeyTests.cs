using WinDoctor.Core.Platform;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ShortcutKeyTests
{
    [Theory]
    [InlineData(0x4B, true)]   // K
    [InlineData(0x31, true)]   // 1
    [InlineData(0x74, true)]   // F5
    [InlineData(0x2E, true)]   // Delete
    [InlineData(0x25, true)]   // Left
    [InlineData(188, false)]   // comma: the key that crashed WinUI at launch
    [InlineData(190, false)]   // period
    [InlineData(219, false)]   // [
    public void Only_enum_backed_keys_may_be_accelerators(int vk, bool safe) => Assert.Equal(safe, ShortcutKeys.IsAcceleratorSafe(vk));
}

