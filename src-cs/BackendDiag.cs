// BackendDiag.cs — 輸入法狀況報告（回報問題時附上；不含使用者名稱、路徑等個人資料）
// 對應 PowerShell 模組：src/diag.ps1
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;

namespace ImeHelper
{
    public partial class Backend
    {
        // 對應 diag.ps1: Get-ImeName
        internal static string GetImeName(string tip, List<ImeItem> installed)
        {
            if (installed != null)
            {
                foreach (ImeItem item in installed)
                {
                    if (string.Equals(item.Tip, tip, StringComparison.OrdinalIgnoreCase))
                    {
                        return item.Name;
                    }
                }
            }
            return tip ?? "";
        }

        private static string GetWindowsVersionLine()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (key != null)
                    {
                        string product = Convert.ToString(key.GetValue("ProductName", null)) ?? "";
                        string build = Convert.ToString(key.GetValue("CurrentBuildNumber", null)) ?? "";
                        string displayVer = Convert.ToString(key.GetValue("DisplayVersion", null)) ?? "";
                        if (!string.IsNullOrEmpty(product))
                        {
                            string ver = string.IsNullOrEmpty(displayVer)
                                ? Environment.OSVersion.Version.ToString()
                                : (displayVer + " / build " + build);
                            return string.Format("Windows：{0}（{1}）", product, ver);
                        }
                    }
                }
            }
            catch
            {
                // 失敗則退回 OSVersion
            }
            return "Windows：" + Environment.OSVersion.Version.ToString();
        }

        private static string GetHotkeyLabel(string code)
        {
            string label;
            if (code != null && HotkeyChoices.TryGetValue(code, out label))
            {
                return label;
            }
            return "";
        }

        // 對應 diag.ps1: Get-DiagReport
        public string GetDiagReport()
        {
            List<string> lines = new List<string>();
            lines.Add("IME Helper " + AppVersion);
            lines.Add(GetWindowsVersionLine());
            lines.Add(string.Format(".NET：{0}；系統管理員：{1}", Environment.Version, IsAdmin()));

            List<ImeItem> installed = GetInstalledImes();
            lines.Add("");
            lines.Add("已安裝的繁中輸入法：");
            foreach (ImeItem i in installed)
            {
                lines.Add(string.Format("  - {0}  {1}", i.Name, i.Tip));
            }

            lines.Add("");
            lines.Add("語言清單：");
            IList all = GetWinUserLanguageListRaw();
            foreach (object l in all)
            {
                string tag = GetLanguageTag(l);
                IList<string> tips = GetInputMethodTips(l);
                List<string> names = new List<string>();
                foreach (string t in tips)
                {
                    names.Add(GetImeName((t ?? "").ToUpperInvariant(), installed));
                }
                lines.Add(string.Format("  - {0}：{1}", tag, string.Join("、", names.ToArray())));
            }

            ImeListState st = GetImeListState();
            string defaultText = string.IsNullOrEmpty(st.DefaultTip)
                ? "（未指定）"
                : GetImeName(st.DefaultTip, installed);
            lines.Add("預設輸入法：" + defaultText);

            BopomofoState b = GetBopomofo();
            lines.Add(string.Format("微軟注音：預設英文={0}、簡體輸出={1}、Shift+空白切全半形={2}",
                b.EnglishDefault, b.Simplified, b.WidthHotkey));

            HotkeyState h = GetHotkeys();
            lines.Add(string.Format("切換鍵：語言={0}({1})、輸入法={2}({3})",
                GetHotkeyLabel(h.Language), h.Language, GetHotkeyLabel(h.Layout), h.Layout));

            PerAppState pa = GetPerApp();
            lines.Add(string.Format("每個程式各自記住={0}、桌面語言列={1}", pa.PerApp, pa.LegacyBar));

            List<string> runningNames = new List<string>();
            string[] procTargets = new string[] { "ctfmon", "TextInputHost" };
            foreach (string target in procTargets)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(target);
                    foreach (Process p in procs)
                    {
                        try { runningNames.Add(p.ProcessName); }
                        finally { p.Dispose(); }
                    }
                }
                catch
                {
                    // 忽略無法查詢的程序
                }
            }
            lines.Add("輸入法服務：" + (runningNames.Count > 0 ? string.Join("、", runningNames.ToArray()) : "沒有在執行"));
            lines.Add("已備份：" + HasBackup());

            List<string> errSnapshot;
            lock (_errLock)
            {
                errSnapshot = new List<string>(ErrorLog);
            }
            if (errSnapshot.Count > 0)
            {
                lines.Add("");
                lines.Add("最近的錯誤：");
                foreach (string e in errSnapshot)
                {
                    lines.Add("  " + e);
                }
            }

            return string.Join("\r\n", lines.ToArray());
        }
    }
}
