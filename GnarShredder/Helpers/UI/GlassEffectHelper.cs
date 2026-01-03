using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace GnarShredder.Helpers.UI;

public static class GlassEffectHelper
{
    private const int DwmwaExtendFrameIntoClientArea = 19;

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(
        IntPtr hWnd,
        ref Margins pMarInset);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;

        public Margins(int left, int right, int top, int bottom)
        {
            Left = left;
            Right = right;
            Top = top;
            Bottom = bottom;
        }
    }

    public static void ApplyGlassEffect(Window window)
    {
        try
        {
            var helper = new WindowInteropHelper(window);
            var mainWindowSrc = helper.Handle;

            if (mainWindowSrc == IntPtr.Zero)
            {
                return;
            }

            var margins = new Margins(-1, -1, -1, -1);
            DwmExtendFrameIntoClientArea(mainWindowSrc, ref margins);

            window.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 30, 30, 30));
        }
        catch
        {
            window.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 30, 30, 30));
        }
    }
}
