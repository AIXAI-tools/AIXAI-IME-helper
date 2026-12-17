// BackendCore.cs — 常數、路徑、登錄檔、系統呼叫、DryRun 紀錄與錯誤紀錄
// 對應 PowerShell 模組：src/core.ps1
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace ImeHelper
{
    internal static class NativeMethods
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        public static extern int SHLoadIndirectString(string src, StringBuilder outBuf, int cch, IntPtr reserved);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint winIni);
    }

    public partial class Backend : IImeBackend
    {
        public const string DefaultAppName = "輸入法小幫手 IME Helper";
#if TEST_NEXT_VERSION
        public const string DefaultAppVersion = "1.1.1";
#else
        public const string DefaultAppVersion = "1.1.0";
#endif
        public const string Repo = "AIXAI-tools/AIXAI-IME-helper";
        public const string AssetName = "IME-Helper.exe";
        public const string UserAgent = "AIXAI-IME-helper";
        public const string BopomofoTip = "0404:{B115690A-EA02-48D5-A231-E3578D2FDF80}{B2F9C502-1742-11D4-9790-0080C882687E}";
        public const string ZhTag = "zh-Hant-TW";

        private readonly object _dryLock = new object();
        private readonly object _errLock = new object();

        public readonly List<string> DryLog = new List<string>();
        internal readonly List<string> ErrorLog = new List<string>();

        static Backend()
        {
            // 對應 core.ps1: [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }

        public Backend()
        {
            CleanupOldExecutable();
        }

        // 啟動時清理上次自我更新留下的 .old 舊檔（若舊行程尚未完全結束則在背景短暫重試）
        private static void CleanupOldExecutable()
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                if (string.IsNullOrEmpty(exePath)) return;
                string oldPath = exePath + ".old";
                if (!File.Exists(oldPath)) return;
                try
                {
                    File.Delete(oldPath);
                }
                catch
                {
                    System.Threading.Thread t = new System.Threading.Thread(delegate()
                    {
                        for (int i = 0; i < 20; i++)
                        {
                            System.Threading.Thread.Sleep(100);
                            try
                            {
                                if (!File.Exists(oldPath)) return;
                                File.Delete(oldPath);
                                return;
                            }
                            catch { }
                        }
                    });
                    t.IsBackground = true;
                    t.Name = "ImeHelper-CleanupOld";
                    t.Start();
                }
            }
            catch
            {
                // 忽略清理失敗，不影響啟動
            }
        }

        public string AppName
        {
            get { return DefaultAppName; }
        }

        // 對應 core.ps1: $AppVersion（支援 IME_HELPER_VERSION 覆寫）
        public string AppVersion
        {
            get
            {
                string envVer = Environment.GetEnvironmentVariable("IME_HELPER_VERSION");
                return string.IsNullOrEmpty(envVer) ? DefaultAppVersion : envVer;
            }
        }

        // 對應 core.ps1: $DataDir（支援 IME_HELPER_DATA 覆寫）
        public string DataDir
        {
            get
            {
                string envData = Environment.GetEnvironmentVariable("IME_HELPER_DATA");
                if (!string.IsNullOrEmpty(envData)) return envData;
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localAppData, "AIXAI-IME-helper");
            }
        }

        // 對應 core.ps1: $DryRun（IME_HELPER_DRYRUN=1）
        public bool DryRun
        {
            get { return string.Equals(Environment.GetEnvironmentVariable("IME_HELPER_DRYRUN"), "1", StringComparison.Ordinal); }
        }

        // 對應 core.ps1: $RegRoot（IME_HELPER_REGROOT，例 HKCU:\Software\ImeHelperTest）
        internal string RegRootSubKey
        {
            get
            {
                string raw = Environment.GetEnvironmentVariable("IME_HELPER_REGROOT");
                if (string.IsNullOrEmpty(raw)) return "";
                string trimmed = raw.Trim().TrimEnd('\\');
                if (trimmed.Equals("HKCU:", StringComparison.OrdinalIgnoreCase)) return "";
                if (trimmed.StartsWith("HKCU:\\", StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed.Substring(6).Trim('\\');
                }
                if (trimmed.StartsWith("HKCU:", StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed.Substring(5).Trim('\\');
                }
                return trimmed.Trim('\\');
            }
        }

        // 對應 core.ps1: Write-Dry
        internal void WriteDry(string text)
        {
            lock (_dryLock)
            {
                DryLog.Add(text);
            }
        }

        public void ClearDryLog()
        {
            lock (_dryLock)
            {
                DryLog.Clear();
            }
        }

        public List<string> GetDryLogSnapshot()
        {
            lock (_dryLock)
            {
                return new List<string>(DryLog);
            }
        }

        // 對應 core.ps1: Add-ErrorLog
        public void LogError(string text)
        {
            if (text == null) text = "";
            string clean = text;
            string userProfile = Environment.GetEnvironmentVariable("USERPROFILE");
            if (!string.IsNullOrEmpty(userProfile))
            {
                clean = ReplaceIgnoreCase(clean, userProfile, "%USERPROFILE%");
            }
            string entry = string.Format("{0} {1}", DateTime.Now.ToString("HH:mm:ss"), clean);
            lock (_errLock)
            {
                ErrorLog.Add(entry);
                while (ErrorLog.Count > 20)
                {
                    ErrorLog.RemoveAt(0);
                }
            }
        }

        internal static string ReplaceIgnoreCase(string source, string oldValue, string newValue)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(oldValue)) return source;
            int idx = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return source;
            StringBuilder sb = new StringBuilder();
            int pos = 0;
            while (idx >= 0)
            {
                sb.Append(source, pos, idx - pos);
                sb.Append(newValue);
                pos = idx + oldValue.Length;
                idx = source.IndexOf(oldValue, pos, StringComparison.OrdinalIgnoreCase);
            }
            sb.Append(source, pos, source.Length - pos);
            return sb.ToString();
        }

        // 對應 core.ps1: Get-RegPath
        internal string GetRegSubKey(string sub)
        {
            string root = RegRootSubKey;
            string cleanSub = (sub ?? "").Trim('\\');
            if (string.IsNullOrEmpty(root)) return cleanSub;
            if (string.IsNullOrEmpty(cleanSub)) return root;
            return root + "\\" + cleanSub;
        }

        // 對應 core.ps1: Get-RegString
        internal string GetRegString(string sub, string name, string defaultValue)
        {
            object v = GetRegRaw(sub, name);
            if (v == null) return defaultValue;
            return Convert.ToString(v);
        }

        // 對應 core.ps1: Get-RegRaw
        internal object GetRegRaw(string sub, string name)
        {
            string path = GetRegSubKey(sub);
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
            {
                if (key == null) return null;
                return key.GetValue(name, null);
            }
        }

        // 對應 core.ps1: Set-RegString
        internal void SetRegString(string sub, string name, string value)
        {
            string path = GetRegSubKey(sub);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(path))
            {
                if (key != null)
                {
                    key.SetValue(name, value ?? "", RegistryValueKind.String);
                }
            }
        }

        // 對應 backup.ps1: Restore-RegItem 中移除不存在的值
        internal void DeleteRegValue(string sub, string name)
        {
            string path = GetRegSubKey(sub);
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, true))
            {
                if (key != null)
                {
                    key.DeleteValue(name, false);
                }
            }
        }

        // 對應 core.ps1: Resolve-IndirectString
        internal static string ResolveIndirectString(string s)
        {
            if (string.IsNullOrEmpty(s) || !s.StartsWith("@", StringComparison.Ordinal))
            {
                return s ?? "";
            }
            StringBuilder sb = new StringBuilder(512);
            if (NativeMethods.SHLoadIndirectString(s, sb, 512, IntPtr.Zero) == 0)
            {
                return sb.ToString();
            }
            return "";
        }

        // 對應 core.ps1: Test-IsAdmin
        public bool IsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
