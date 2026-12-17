// BackendFixes.cs — 修復動作：重啟輸入法服務、套用到登入畫面
// 對應 PowerShell 模組：src/fixes.ps1
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management.Automation;
using System.Threading;

namespace ImeHelper
{
    public partial class Backend
    {
        // 對應 fixes.ps1: Restart-TextInput
        public void RestartTextInput()
        {
            if (DryRun)
            {
                WriteDry("重新啟動 ctfmon、TextInputHost");
                return;
            }
            string[] names = new string[] { "ctfmon", "TextInputHost" };
            foreach (string name in names)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(name);
                    foreach (Process p in procs)
                    {
                        try
                        {
                            p.Kill();
                        }
                        catch
                        {
                            // 忽略單一程序結束失敗
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
                catch
                {
                    // 忽略列舉程序失敗
                }
            }
            Thread.Sleep(500);
            string winDir = Environment.GetEnvironmentVariable("windir");
            if (string.IsNullOrEmpty(winDir)) winDir = @"C:\Windows";
            string ctfmon = Path.Combine(winDir, @"System32\ctfmon.exe");
            Process.Start(ctfmon);
        }

        // 對應 fixes.ps1: Copy-ToLoginScreen（內部回傳 'OK'、'CANCELED'、'UNSUPPORTED'）
        internal string CopyToLoginScreenInternal()
        {
            bool supported = false;
            try
            {
                Dictionary<string, object> p = new Dictionary<string, object>();
                p["Name"] = "Copy-UserInternationalSettingsToSystem";
                Collection<PSObject> cmds = InvokeCmdlet("Get-Command", p);
                supported = (cmds != null && cmds.Count > 0);
            }
            catch
            {
                supported = false;
            }
            if (!supported) return "UNSUPPORTED";
            if (DryRun)
            {
                WriteDry("以系統管理員執行 Copy-UserInternationalSettingsToSystem");
                return "OK";
            }

            string cmd = "Copy-UserInternationalSettingsToSystem -WelcomeScreen $true -NewUser $true; exit $(if ($?) {0} else {1})";
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "powershell";
            psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd + "\"";
            psi.Verb = "runas";
            psi.UseShellExecute = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;

            Process proc;
            try
            {
                proc = Process.Start(psi);
            }
            catch (Win32Exception)
            {
                return "CANCELED"; // 使用者在 UAC 視窗按了「否」
            }

            if (proc == null) return "CANCELED";
            using (proc)
            {
                proc.WaitForExit();
                if (proc.ExitCode != 0)
                {
                    throw new InvalidOperationException("系統指令失敗（代碼 " + proc.ExitCode + "）");
                }
            }
            return "OK";
        }

        // 對應 Contract.cs: CopyToLoginScreen
        public void CopyToLoginScreen()
        {
            string res = CopyToLoginScreenInternal();
            if (res == "UNSUPPORTED")
            {
                throw new NotSupportedException("此版本的 Windows 不支援套用到登入畫面。");
            }
            if (res == "CANCELED")
            {
                throw new OperationCanceledException("已取消套用到登入畫面。");
            }
        }
    }
}
