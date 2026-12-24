using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Windows_10_MenuBar.Interop;

public static class AppBarInterop
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uCallbackMessage;
        public int uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    private const int ABM_NEW      = 0x00000000;
    private const int ABM_REMOVE   = 0x00000001;
    private const int ABM_QUERYPOS = 0x00000002;
    private const int ABM_SETPOS   = 0x00000003;
    private const int ABE_TOP      = 1;

    [DllImport("shell32.dll")]
    private static extern uint SHAppBarMessage(int dwMessage, ref APPBARDATA pData);

    // Track registered HWNDs to prevent duplicate ABM_NEW
    private static readonly System.Collections.Generic.HashSet<IntPtr> _registered = new();

    public static void RegisterBar(MainWindow window, double height)
    {
        // Gizli bir pencere ekranda yer ayırmasın
        if (!window.IsVisible) return;
        // Otomatik gizlemede yer ayrılmaz; yoksa bar gizliyken üstte boş şerit kalır
        if (window._viewModel.Settings.AutoHide)
        {
            if (_registered.Contains(new WindowInteropHelper(window).Handle)) UnregisterBar(window);
            MoveToTop(window, height);
            return;
        }
        var area = window.ScreenArea;

        var helper = new WindowInteropHelper(window);
        IntPtr hwnd = helper.Handle;
        if (hwnd == IntPtr.Zero) return;

        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(abd);
        abd.hWnd = hwnd;

        // Only send ABM_NEW if not already registered
        if (!_registered.Contains(hwnd))
        {
            if (SHAppBarMessage(ABM_NEW, ref abd) != 0) _registered.Add(hwnd);
        }

        // Get DPI Scaling
        double dpiX = 1.0;
        double dpiY = 1.0;
        var source = PresentationSource.FromVisual(window);
        if (source?.CompositionTarget != null)
        {
            dpiX = source.CompositionTarget.TransformToDevice.M11;
            dpiY = source.CompositionTarget.TransformToDevice.M22;
        }

        int barHeightPx    = (int)(height * dpiY);

        // Set position at top using physical pixels
        abd.uEdge    = ABE_TOP;
        abd.rc.left   = (int)Math.Round(area.Left  * dpiX);
        abd.rc.right  = (int)Math.Round(area.Right * dpiX);
        abd.rc.top    = (int)Math.Round(area.Top   * dpiY);
        abd.rc.bottom = abd.rc.top + barHeightPx;

        SHAppBarMessage(ABM_QUERYPOS, ref abd);
        SHAppBarMessage(ABM_SETPOS,   ref abd);

        MoveToTop(window, height);
    }

    // Force window to correct position and size in WPF DIPs
    private static void MoveToTop(MainWindow window, double height)
    {
        window.Dispatcher.BeginInvoke(() =>
        {
            var area = window.ScreenArea;
            window.Left   = area.Left;
            window.Top    = area.Top;
            window.Width  = area.Width;
            window.Height = height;
        }, System.Windows.Threading.DispatcherPriority.Render);
    }

    public static void Forget(IntPtr hwnd) => _registered.Remove(hwnd);

    public static void UnregisterBar(Window window)
    {
        var helper = new WindowInteropHelper(window);
        IntPtr hwnd = helper.Handle;
        if (hwnd == IntPtr.Zero) return;

        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(abd);
        abd.hWnd = hwnd;

        SHAppBarMessage(ABM_REMOVE, ref abd);
        _registered.Remove(hwnd);
        // Boşalan alanı Windows kendisi duyurur; burada tüm pencerelere yayın yapmak arayüzü saniyelerce donduruyordu
    }
}
