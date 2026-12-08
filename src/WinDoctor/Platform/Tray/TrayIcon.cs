using System.Runtime.InteropServices;

namespace WinDoctor.Platform.Tray;

/// <summary>
/// The overall state shown by the tray icon.
/// </summary>
public enum TrayState
{
    /// <summary>
    /// Everything is fine.
    /// </summary>
    Ok,

    /// <summary>
    /// Something needs attention.
    /// </summary>
    Warn,

    /// <summary>
    /// Something needs urgent attention.
    /// </summary>
    Critical,
}

/// <summary>
/// Notification-area icon with a right-click menu and balloon notifications, on plain Win32.
/// Must be created and disposed on the UI thread, which pumps its messages.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    /// <summary>
    /// Raised when the user asks to open the window.
    /// </summary>
    public event Action? OpenRequested;

    /// <summary>
    /// Raised when the user asks to run the checks.
    /// </summary>
    public event Action? RunChecksRequested;

    /// <summary>
    /// Raised when the user asks to quit.
    /// </summary>
    public event Action? QuitRequested;

    private const uint WmApp = 0x8000, WmTray = WmApp + 1;
    private const int WmLButtonUp = 0x0202, WmRButtonUp = 0x0205, WmContextMenu = 0x007B, WmNull = 0;
    private const uint NimAdd = 0, NimModify = 1, NimDelete = 2, NimSetVersion = 4;
    private const uint NifMessage = 1, NifIcon = 2, NifTip = 4, NifInfo = 0x10;
    private const uint NiifWarning = 2, NiifInfo = 1;
    private const uint MfString = 0, MfGrayed = 1, MfSeparator = 0x800;
    private const uint TpmReturnCmd = 0x100, TpmRightButton = 2;
    private const int IdOpen = 1, IdChecks = 2, IdQuit = 3;

    private readonly IntPtr _hwnd;
    private readonly WndProc _proc; // kept alive for the lifetime of the window
    private readonly uint _taskbarCreated;
    private readonly Dictionary<TrayState, IntPtr> _icons = new();
    private TrayState _state = TrayState.Ok;
    private string _tip = "WinDoctor";
    private string _statusLine = Strings.Get("S_820d6004b0", "Checking…");
    private bool _added, _disposed;

    /// <summary>
    /// Creates the tray icon using the icons in the assets folder.
    /// </summary>
    public TrayIcon(string assetsDir)
    {
        foreach (var (state, file) in new[] { (TrayState.Ok, "tray-ok.ico"), (TrayState.Warn, "tray-warn.ico"), (TrayState.Critical, "tray-critical.ico") })
        {
            _icons[state] = LoadImage(IntPtr.Zero, Path.Combine(assetsDir, file), 1 /*IMAGE_ICON*/, 0, 0, 0x10 | 0x40 /*LOADFROMFILE|DEFAULTSIZE*/);
        }

        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        _proc = HandleMessage;
        var cls = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
            hInstance = GetModuleHandle(null),
            lpszClassName = "WinDoctorTrayWindow",
        };
        RegisterClassEx(ref cls);
        // Hidden top-level window (not message-only) so it receives the TaskbarCreated broadcast after an Explorer restart.
        _hwnd = CreateWindowEx(0, cls.lpszClassName, "WinDoctor tray", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, cls.hInstance, IntPtr.Zero);
        Add();
    }

    /// <summary>
    /// Shows the state and status line.
    /// </summary>
    public void Update(TrayState state, string statusLine)
    {
        _state = state;
        _statusLine = statusLine;
        _tip = Truncate(Strings.F("S_120862fad6", "WinDoctor: {0}", statusLine), 127);

        if (_added)
        {
            Notify(NimModify, NifIcon | NifTip);
        }
    }

    /// <summary>
    /// Shows a Windows balloon/toast notification from the tray icon.
    /// </summary>
    public void Balloon(string title, string message, bool warning = true)
    {
        if (!_added)
        {
            return;
        }

        var d = Data(NifInfo);
        d.szInfoTitle = Truncate(title, 63);
        d.szInfo = Truncate(message, 255);
        d.dwInfoFlags = warning ? NiifWarning : NiifInfo;
        Shell_NotifyIcon(NimModify, ref d);
    }

    /// <summary>
    /// Removes the tray icon.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_added)
        {
            var d = Data(0);
            Shell_NotifyIcon(NimDelete, ref d);
            _added = false;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
        }

        foreach (var h in _icons.Values)
        {
            if (h != IntPtr.Zero)
            {
                DestroyIcon(h);
            }
        }
    }

    private void Add()
    {
        _added = Notify(NimAdd, NifMessage | NifIcon | NifTip);

        if (_added)
        {
            var d = Data(0); d.uVersion = 4; // NOTIFYICON_VERSION_4
            Shell_NotifyIcon(NimSetVersion, ref d);
        }
    }

    private bool Notify(uint message, uint flags)
    {
        var d = Data(flags);

        return Shell_NotifyIcon(message, ref d);
    }

    private NOTIFYICONDATA Data(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = flags,
        uCallbackMessage = WmTray,
        hIcon = _icons.GetValueOrDefault(_state),
        szTip = _tip,
        szInfo = "",
        szInfoTitle = "",
    };

    private IntPtr HandleMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == _taskbarCreated)
        {
            _added = false;
            Add();

            return IntPtr.Zero;
        }

        if (msg == WmTray)
        {
            // With NOTIFYICON_VERSION_4 the event is in the low word of lParam.
            var ev = (int)((long)lParam & 0xFFFF);

            if (ev == WmLButtonUp)
            {
                OpenRequested?.Invoke();
            }
            else if (ev == WmRButtonUp || ev == WmContextMenu)
            {
                ShowMenu();
            }

            return IntPtr.Zero;
        }

        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, MfString, IdOpen, Strings.Get("S_7a5ee068a3", "Open WinDoctor"));
        AppendMenu(menu, MfString | MfGrayed, 0, _statusLine);
        AppendMenu(menu, MfString, IdChecks, Strings.Get("S_c038217972", "Run checks"));
        AppendMenu(menu, MfSeparator, 0, null);
        AppendMenu(menu, MfString, IdQuit, Strings.Get("S_0c20a29861", "Quit WinDoctor"));

        GetCursorPos(out var pt);
        SetForegroundWindow(_hwnd); // required so the menu closes when you click elsewhere
        var cmd = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
        PostMessage(_hwnd, WmNull, IntPtr.Zero, IntPtr.Zero);
        DestroyMenu(menu);

        switch (cmd)
        {
            case IdOpen: OpenRequested?.Invoke(); break;
            case IdChecks: RunChecksRequested?.Invoke(); break;
            case IdQuit: QuitRequested?.Invoke(); break;
        }
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    // ---- Win32 ----
    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize, style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID, uFlags, uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassEx(ref WNDCLASSEX cls);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowEx(uint exStyle, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadImage(IntPtr inst, string name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")] private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rect);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT pt);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}
