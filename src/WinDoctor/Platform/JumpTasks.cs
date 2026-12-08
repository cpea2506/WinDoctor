using System.Runtime.InteropServices;
using WinDoctor.Core.Activation;

namespace WinDoctor.Platform;

/// <summary>
/// Jump list tasks (Scan now, Clean). Unpackaged apps use the shell COM list; packaged apps use the WinRT JumpList.
/// </summary>
public static class JumpTasks
{
    /// <summary>
    /// The app user model id.
    /// </summary>
    public const string AppId = "WinDoctor";

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    /// <summary>
    /// Must run before any window is created so the taskbar groups the app under one id.
    /// </summary>
    public static void SetProcessId()
    {
        try
        {
            SetCurrentProcessExplicitAppUserModelID(AppId);
        }
        catch
        {
        }
    }

    /// <summary>
    /// Registers the jump list tasks.
    /// </summary>
    public static async Task RegisterAsync()
    {
        try
        {
            if (AppIdentity.IsPackaged)
            {
                await RegisterPackagedAsync();
            }
            else
            {
                await Task.Run(RegisterUnpackaged);
            }
        }
        catch (Exception ex)
        {
            NativeLog.Write("jump list failed", ex);
            /* a missing jump list is cosmetic */
        }
    }

    private static async Task RegisterPackagedAsync()
    {
        var list = await Windows.UI.StartScreen.JumpList.LoadCurrentAsync();
        list.Items.Clear();

        foreach (var (title, args, glyph) in Tasks())
        {
            var item = Windows.UI.StartScreen.JumpListItem.CreateWithArguments(args, title);
            item.GroupName = "";
            list.Items.Add(item);
        }

        await list.SaveAsync();
    }

    private static IEnumerable<(string Title, string Args, string Glyph)> Tasks() =>
    [
        (Strings.Get("Jump_scan", "Scan now"), LaunchArguments.Scan, ""),
        (Strings.Get("Jump_clean", "Clean up"), LaunchArguments.Clean, ""),
    ];

    // ---- shell COM (unpackaged) ----

    [ComImport, Guid("77F10CF0-3DB5-4966-B520-B7C54FD35ED6"), ClassInterface(ClassInterfaceType.None)] private class DestinationListClass { }
    [ComImport, Guid("2D3468C1-36A7-43B6-AC24-D3F02FD9607A"), ClassInterface(ClassInterfaceType.None)] private class ObjectCollectionClass { }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046"), ClassInterface(ClassInterfaceType.None)] private class ShellLinkClass { }

    [ComImport, Guid("6332DEBF-87B5-4670-90C0-5E57B408A49E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICustomDestinationList
    {
        [PreserveSig] int SetAppID([MarshalAs(UnmanagedType.LPWStr)] string appId);
        [PreserveSig] int BeginList(out uint minSlots, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object removed);
        [PreserveSig] int AppendCategory([MarshalAs(UnmanagedType.LPWStr)] string category, [MarshalAs(UnmanagedType.IUnknown)] object items);
        [PreserveSig] int AppendKnownCategory(int category);
        [PreserveSig] int AddUserTasks([MarshalAs(UnmanagedType.IUnknown)] object tasks);
        [PreserveSig] int CommitList();
        [PreserveSig] int GetRemovedDestinations(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object removed);
        [PreserveSig] int DeleteList([MarshalAs(UnmanagedType.LPWStr)] string appId);
        [PreserveSig] int AbortList();
    }

    [ComImport, Guid("5632B1A4-E38A-400A-928A-D4CD63230295"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IObjectCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        [PreserveSig] int AddObject([MarshalAs(UnmanagedType.IUnknown)] object obj);
        [PreserveSig] int AddFromArray([MarshalAs(UnmanagedType.IUnknown)] object source);
        [PreserveSig] int RemoveObjectAt(uint index);
        [PreserveSig] int Clear();
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        [PreserveSig] int GetPath(nint file, int max, nint fd, uint flags);
        [PreserveSig] int GetIDList(out nint pidl);
        [PreserveSig] int SetIDList(nint pidl);
        [PreserveSig] int GetDescription(nint name, int max);
        [PreserveSig] int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        [PreserveSig] int GetWorkingDirectory(nint dir, int max);
        [PreserveSig] int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        [PreserveSig] int GetArguments(nint args, int max);
        [PreserveSig] int SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        [PreserveSig] int GetHotkey(out ushort hotkey);
        [PreserveSig] int SetHotkey(ushort hotkey);
        [PreserveSig] int GetShowCmd(out int cmd);
        [PreserveSig] int SetShowCmd(int cmd);
        [PreserveSig] int GetIconLocation(nint path, int max, out int index);
        [PreserveSig] int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        [PreserveSig] int SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        [PreserveSig] int Resolve(nint hwnd, uint flags);
        [PreserveSig] int SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PropertyKey { public Guid FormatId; public uint PropertyId; }

    [StructLayout(LayoutKind.Explicit)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Pointer;
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant pv);

    private static readonly Guid IidObjectArray = new("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9");

    private static void RegisterUnpackaged()
    {
        var exe = Environment.ProcessPath ?? "";

        if (exe.Length == 0)
        {
            return;
        }

        var list = (ICustomDestinationList)new DestinationListClass();
        list.SetAppID(AppId);
        var iid = IidObjectArray;
        var hr = list.BeginList(out _, ref iid, out _);

        if (hr != 0)
        {
            NativeLog.Write($"jump list BeginList hr=0x{hr:X8}");

            return;
        }

        var tasks = (IObjectCollection)new ObjectCollectionClass();

        foreach (var (title, args, _) in Tasks())
        {
            var link = (IShellLinkW)new ShellLinkClass();
            link.SetPath(exe);
            link.SetArguments(args);
            link.SetIconLocation(exe, 0);
            link.SetDescription(title);
            var store = (IPropertyStore)link;
            var key = new PropertyKey { FormatId = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), PropertyId = 2 }; // PKEY_Title
            // PROPVARIANT of type VT_LPWSTR (31) holding the title; PropVariantClear frees the string.
            var pv = new PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(title) };
            store.SetValue(ref key, ref pv);
            store.Commit();
            PropVariantClear(ref pv);
            tasks.AddObject(link);
        }

        var add = list.AddUserTasks(tasks);
        var commit = list.CommitList();

        if (add != 0 || commit != 0)
        {
            NativeLog.Write($"jump list AddUserTasks hr=0x{add:X8} CommitList hr=0x{commit:X8}");
        }
    }
}
