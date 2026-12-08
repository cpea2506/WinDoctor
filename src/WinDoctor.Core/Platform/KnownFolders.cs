using System.Runtime.InteropServices;

namespace WinDoctor.Core.Platform;

public static class KnownFolders
{
    private static readonly Guid DownloadsId = new("374DE290-123F-4565-9164-39C4925E467B");

    public static string UserProfile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>
    /// The real Downloads folder (it can be relocated, so it is not simply Profile\Downloads).
    /// </summary>
    public static string Downloads
    {
        get
        {
            try
            {
                if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out var p) == 0)
                {
                    try
                    {
                        return Marshal.PtrToStringUni(p)!;
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(p);
                    }
                }
            }
            catch
            {
            }

            return Path.Combine(UserProfile, "Downloads");
        }
    }

    public static IReadOnlyList<string> PersonalFolders() =>
    [
        Downloads,
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
    ];

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);
}
