using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace BackupTool.Interop;

/// <summary>Windows 11 原生互操作：Mica 背景、深浅色标题栏、圆角。</summary>
internal static class Win11
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int pvAttribute, int cbAttribute);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    // DWMWA 属性
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;       // 19041+
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;           // 22000+ (Win11)
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;      // 22000+

    // backdrop 类型
    private const int DWMSBT_AUTO = 0;
    private const int DWMSBT_NONE = 1;
    private const int DWMSBT_MAINWINDOW = 2; // Mica
    private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic
    private const int DWMSBT_TABBEDWINDOW = 4;

    // 圆角
    private const int DWMWCP_DEFAULT = 0;
    private const int DWMWCP_DONOTROUND = 1;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWCP_ROUNDSMALL = 3;

    private const int WCA_ACCENT_POLICY = 19;

    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    /// <summary>启用 Mica 背景与圆角，设置深浅色标题栏。</summary>
    public static void ApplyBackdrop(Window window, bool darkMode)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            window.SourceInitialized += (_, _) => ApplyBackdrop(window, darkMode);
            return;
        }

        // 深色标题栏
        int dark = darkMode ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

        // 圆角
        int round = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

        // Mica 背景（Win11 22H2+）
        int backdrop = DWMSBT_MAINWINDOW;
        int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
        if (hr != 0)
        {
            // 降级为亚克力
            SetAcrylic(hwnd);
        }

        // 使窗口背景透明以透出 Mica
        var src = PresentationSource.FromVisual(window) as HwndSource;
        src?.AddHook(WndProc);
        EnableMicaBackground(window);
    }

    private static void EnableMicaBackground(Window window)
    {
        // 通过设置窗口 Background=Transparent + 让 HwndSource 启用 Mica
        var hwndSource = PresentationSource.FromVisual(window) as HwndSource;
        if (hwndSource == null) return;
        // 设置扩展到客户区
        var margins = new MARGINS { Left = 0, Right = 0, Top = 1, Bottom = 0 };
        DwmExtendFrameIntoClientArea(hwndSource.Handle, ref margins);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hdc, ref MARGINS pMarInset);

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS { public int Left, Right, Top, Bottom; }

    private static void SetAcrylic(IntPtr hwnd)
    {
        var accent = new AccentPolicy
        {
            AccentState = 4, // ACCENT_ENABLE_ACRYLICBLURBEHIND
            GradientColor = unchecked((int)0x99000000)
        };
        var size = Marshal.SizeOf(accent);
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, ptr, false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WCA_ACCENT_POLICY,
                Data = ptr,
                SizeOfData = size
            };
            SetWindowCompositionAttribute(hwnd, ref data);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        => IntPtr.Zero;

    /// <summary>检测是否为 Windows 11（Build >= 22000）。</summary>
    public static bool IsWindows11()
    {
        try { return Environment.OSVersion.Version.Build >= 22000; }
        catch { return false; }
    }
}
