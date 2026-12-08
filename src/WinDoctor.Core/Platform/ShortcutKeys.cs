namespace WinDoctor.Core.Platform;

/// <summary>
/// Which virtual-key codes may be used in a XAML KeyboardAccelerator. OEM punctuation keys (VK 186-192, 219-222, such as comma)
/// are not members of the VirtualKey enum, and registering one crashes WinUI at launch with a stowed exception
/// (c000027b, Microsoft.UI.Xaml.dll). Those shortcuts must be handled on key-down instead.
/// </summary>
public static class ShortcutKeys
{
    /// <summary>
    /// Returns whether the virtual key can be used in a keyboard accelerator.
    /// </summary>
    public static bool IsAcceleratorSafe(int virtualKey) =>
        virtualKey is >= 0x30 and <= 0x39      // 0-9
            or >= 0x41 and <= 0x5A             // A-Z
            or >= 0x70 and <= 0x87             // F1-F24
            or >= 0x25 and <= 0x28     // arrow keys
            or 0x08 or 0x09 or 0x0D or 0x1B or 0x20 or 0x2E; // Back, Tab, Enter, Esc, Space, Delete
}
