using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FiveStack.wpf.Theme;

// Window frame helpers. The title bar stays the native Windows one (snap layouts, the
// maximize menu and keyboard shortcuts keep working); it is only coloured to match the
// console header, so the two read as one dark surface.
public static class WindowFrame
{
    private const int DarkModeOld = 19;    // Windows 10 before 20H1
    private const int DarkMode = 20;       // DWMWA_USE_IMMERSIVE_DARK_MODE
    private const int BorderColor = 34;    // DWMWA_BORDER_COLOR (Windows 11)
    private const int CaptionColor = 35;   // DWMWA_CAPTION_COLOR (Windows 11)
    private const int TextColor = 36;      // DWMWA_TEXT_COLOR (Windows 11)

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // Call from SourceInitialized, when the window has a handle but is not yet shown.
    public static void ApplyDarkTitleBar(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        int on = 1;
        if (DwmSetWindowAttribute(handle, DarkMode, ref on, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, DarkModeOld, ref on, sizeof(int));

        // Same colours as the header panel, its text and its edge (ConsoleTheme.xaml).
        // Older Windows versions ignore these and keep the plain dark frame.
        Set(handle, CaptionColor, 0x17, 0x1B, 0x1F);
        Set(handle, TextColor, 0xE4, 0xE7, 0xE9);
        Set(handle, BorderColor, 0x2A, 0x30, 0x36);
    }

    // Opens at a comfortable size for the screen it is on, never below the 1280 x 720
    // minimum (REQ-USE-006), centred and not maximized, so the operator chooses.
    public static void FitToWorkArea(Window window, double preferredWidth, double preferredHeight)
    {
        Rect work = SystemParameters.WorkArea;
        window.Width = Math.Max(window.MinWidth, Math.Min(preferredWidth, work.Width * 0.9));
        window.Height = Math.Max(window.MinHeight, Math.Min(preferredHeight, work.Height * 0.9));
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = work.Left + Math.Max(0, (work.Width - window.Width) / 2);
        window.Top = work.Top + Math.Max(0, (work.Height - window.Height) / 2);
    }

    private static void Set(IntPtr handle, int attribute, byte r, byte g, byte b)
    {
        int colorRef = r | (g << 8) | (b << 16);
        DwmSetWindowAttribute(handle, attribute, ref colorRef, sizeof(int));
    }
}
