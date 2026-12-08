using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;

namespace WinDoctor.Platform;

/// <summary>
/// The standard shell actions on a file or folder: open its location, copy its path, show its Properties.
/// </summary>
public static class ShellActions
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellExecuteInfo
    {
        public int cbSize; public uint fMask; public nint hwnd;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpVerb;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpParameters;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpDirectory;
        public int nShow; public nint hInstApp; public nint lpIDList;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpClass;
        public nint hkeyClass; public uint dwHotKey; public nint hIcon; public nint hProcess;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);

    /// <summary>
    /// Whether the path points to an existing file or folder.
    /// </summary>
    public static bool Exists(string? path) => !string.IsNullOrEmpty(path) && (File.Exists(path) || Directory.Exists(path));

    /// <summary>
    /// Opens File Explorer with the item selected; does nothing when it does not exist.
    /// </summary>
    public static void OpenLocation(string? path)
    {
        if (!Exists(path))
        {
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { "/select," + path }, UseShellExecute = false });
    }

    /// <summary>
    /// Copies the text to the clipboard.
    /// </summary>
    public static void Copy(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
    }

    /// <summary>
    /// The same Properties window Explorer shows.
    /// </summary>
    public static void ShowProperties(string? path)
    {
        if (!Exists(path))
        {
            return;
        }

        var info = new ShellExecuteInfo
        {
            cbSize = Marshal.SizeOf<ShellExecuteInfo>(),
            fMask = 0x0000000C, // SEE_MASK_INVOKEIDLIST
            lpVerb = "properties",
            lpFile = path!,
            nShow = 5,
        };
        ShellExecuteEx(ref info);
    }
}
