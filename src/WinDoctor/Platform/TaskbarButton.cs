using System.Runtime.InteropServices;

namespace WinDoctor.Platform;

/// <summary>
/// Taskbar button progress and badge (ITaskbarList3). Works with or without package identity.
/// </summary>
public static class TaskbarButton
{
    private static ITaskbarList3? _list;
    private static nint _hwnd;
    private static int _busy;

    private const int TbpfNoProgress = 0, TbpfIndeterminate = 1;
    private const uint ImageIcon = 1, LrLoadFromFile = 0x10;

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    private class TaskbarListClass { }

    [ComImport, Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        // ITaskbarList
        [PreserveSig] int HrInit();
        [PreserveSig] int AddTab(nint hwnd);
        [PreserveSig] int DeleteTab(nint hwnd);
        [PreserveSig] int ActivateTab(nint hwnd);
        [PreserveSig] int SetActiveAlt(nint hwnd);
        // ITaskbarList2
        [PreserveSig] int MarkFullscreenWindow(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        // ITaskbarList3
        [PreserveSig] int SetProgressValue(nint hwnd, ulong completed, ulong total);
        [PreserveSig] int SetProgressState(nint hwnd, int flags);
        [PreserveSig] int RegisterTab(nint hwndTab, nint hwndMdi);
        [PreserveSig] int UnregisterTab(nint hwndTab);
        [PreserveSig] int SetTabOrder(nint hwndTab, nint hwndInsertBefore);
        [PreserveSig] int SetTabActive(nint hwndTab, nint hwndMdi, uint reserved);
        [PreserveSig] int ThumbBarAddButtons(nint hwnd, uint count, nint buttons);
        [PreserveSig] int ThumbBarUpdateButtons(nint hwnd, uint count, nint buttons);
        [PreserveSig] int ThumbBarSetImageList(nint hwnd, nint imageList);
        [PreserveSig] int SetOverlayIcon(nint hwnd, nint icon, [MarshalAs(UnmanagedType.LPWStr)] string? description);
        [PreserveSig] int SetThumbnailTooltip(nint hwnd, [MarshalAs(UnmanagedType.LPWStr)] string tip);
        [PreserveSig] int SetThumbnailClip(nint hwnd, nint clip);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadImage(nint inst, string name, uint type, int cx, int cy, uint load);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);

    /// <summary>
    /// Attaches the taskbar button to the window with the given handle.
    /// </summary>
    public static void Initialize(nint hwnd)
    {
        _hwnd = hwnd;

        try
        {
            _list = (ITaskbarList3)new TaskbarListClass();
            _list.HrInit();
        }
        catch (Exception ex)
        {
            _list = null;
            NativeLog.Write("taskbar init failed", ex);
        }
        // no taskbar integration is better than no app
    }

    /// <summary>
    /// Marks the taskbar button busy while any scan runs. Calls are counted so overlapping scans do not clear each other.
    /// </summary>
    public static void SetBusy(bool busy)
    {
        _busy = Math.Max(0, _busy + (busy ? 1 : -1));

        try
        {
            _list?.SetProgressState(_hwnd, _busy > 0 ? TbpfIndeterminate : TbpfNoProgress);
        }
        catch
        {
        }
    }

    /// <summary>
    /// Shows a small badge on the taskbar button: a warning or critical icon, or none.
    /// </summary>
    public static void SetBadge(string? iconFileName, string description)
    {
        if (_list is null)
        {
            return;
        }

        nint icon = 0;

        try
        {
            if (iconFileName is not null)
            {
                icon = LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", iconFileName), ImageIcon, 16, 16, LrLoadFromFile);
            }

            _list.SetOverlayIcon(_hwnd, icon, iconFileName is null ? null : description);
        }
        catch
        {
        }
        finally
        {
            if (icon != 0)
            {
                DestroyIcon(icon);
            }
        }
    }
}
