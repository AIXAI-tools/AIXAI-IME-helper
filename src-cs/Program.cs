// Program.cs — 進入點
using System;
using System.Windows.Forms;

namespace ImeHelper
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
#if !USE_FAKE_BACKEND
            // 程式一啟動就先在背景暖機 PowerShell Runspace，不擋視窗顯示
            Backend.WarmUp();
#endif
            // 若 app.manifest 已宣告 PerMonitorV2，此呼叫為無害的向下相容備援
            try { UiNative.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            IImeBackend backend = CreateBackend();
            string renderDir = Environment.GetEnvironmentVariable("IME_HELPER_RENDER");
            if (!string.IsNullOrEmpty(renderDir))
            {
                UiMain ui = new UiMain(backend);
                ui.SaveScreens(renderDir);
                return;
            }

            try
            {
                UiMain ui = new UiMain(backend);
                Application.Run(ui.Form);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "小幫手發生錯誤，沒有改動任何設定：\n" + ex.Message,
                    backend.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static IImeBackend CreateBackend()
        {
#if USE_FAKE_BACKEND
            return new FakeBackend();
#else
            return new Backend();
#endif
        }
    }
}
