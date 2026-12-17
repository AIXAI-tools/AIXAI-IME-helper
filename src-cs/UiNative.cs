// UiNative.cs — Win32 API 呼叫（DPI 宣告、離屏顯示、PrintWindow 截圖）
using System;
using System.Runtime.InteropServices;

namespace ImeHelper
{
    internal static class UiNative
    {
        public const int SW_SHOWNOACTIVATE = 4;
        public const uint PW_RENDERFULLCONTENT = 2;

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    }
}
