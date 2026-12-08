using System.Runtime.InteropServices;

namespace WinDoctor.Platform;

/// <summary>
/// Small Win32 helpers the WinUI Window class does not expose.
/// </summary>
internal static class NativeWindow
{
    private const uint WM_GETMINMAXINFO = 0x0024;
    private delegate nint SubclassProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint data);
    private static SubclassProc? _proc; // kept alive for the life of the process

    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO { public POINT Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }

    /// <summary>
    /// Stops the window being resized below the given size (in DIPs); the limit follows the monitor's DPI.
    /// </summary>
    public static void SetMinSize(nint hwnd, int minWidthDip, int minHeightDip)
    {
        _proc = (h, msg, wParam, lParam, id, data) =>
        {
            if (msg == WM_GETMINMAXINFO)
            {
                var scale = GetDpiForWindow(h) / 96.0;
                var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                info.MinTrackSize = new POINT { X = (int)(minWidthDip * scale), Y = (int)(minHeightDip * scale) };
                Marshal.StructureToPtr(info, lParam, false);

                return 0;
            }

            return DefSubclassProc(h, msg, wParam, lParam);
        };
        SetWindowSubclass(hwnd, _proc, 1, 0);
    }
}
