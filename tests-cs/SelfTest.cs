// SelfTest.cs — C# 後端自我測試（1:1 移植 tests/unit.ps1 的所有檢查項目）
// 編譯與執行：powershell -NoProfile -ExecutionPolicy Bypass -File tests-cs\build-test.ps1
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ImeHelper
{
    internal class FakeLangEntry
    {
        public string LanguageTag { get; set; }
        public List<string> InputMethodTips { get; set; }
        public FakeLangEntry(string tag)
        {
            LanguageTag = tag;
            InputMethodTips = new List<string>();
        }
    }

    internal static class SelfTest
    {
        private static int _pass;
        private static int _fail;

        private static void Check(string name, bool ok, string detail)
        {
            if (ok)
            {
                _pass++;
                Console.WriteLine("  OK  " + name);
            }
            else
            {
                _fail++;
                ConsoleColor prev = Console.ForegroundColor;
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("  NG  " + name + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
                Console.ForegroundColor = prev;
            }
        }

        private static void Check(string name, bool ok)
        {
            Check(name, ok, "");
        }

        private static bool Throws(Action action)
        {
            try
            {
                action();
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static string FindDryLine(Backend be, string prefix)
        {
            foreach (string line in be.GetDryLogSnapshot())
            {
                if (line.StartsWith(prefix, StringComparison.Ordinal)) return line;
            }
            return null;
        }

        private static int CountDryLines(Backend be, string prefix)
        {
            int count = 0;
            foreach (string line in be.GetDryLogSnapshot())
            {
                if (line.StartsWith(prefix, StringComparison.Ordinal)) count++;
            }
            return count;
        }

        private static int RunBench()
        {
            Backend be = new Backend();
            Stopwatch sw = new Stopwatch();
            sw.Start();
            ImeListState s1 = be.GetImeListState();
            sw.Stop();
            long coldMs = sw.ElapsedMilliseconds;

            sw.Reset();
            sw.Start();
            ImeListState s2 = be.GetImeListState();
            sw.Stop();
            long warmMs = sw.ElapsedMilliseconds;

            Console.WriteLine(string.Format("GetImeListState cold: {0} ms (tips={1})", coldMs, s1.Tips.Count));
            Console.WriteLine(string.Format("GetImeListState warm: {0} ms (tips={1})", warmMs, s2.Tips.Count));
            return 0;
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            if (args != null && args.Length > 0 && args[0] == "--bench")
            {
                return RunBench();
            }

            string outDir = Environment.GetEnvironmentVariable("IME_HELPER_TESTOUT");
            if (string.IsNullOrEmpty(outDir))
            {
                outDir = Path.Combine(Path.GetTempPath(), "IME-helper-test");
            }
            Directory.CreateDirectory(outDir);

            string dataDir = Path.Combine(outDir, "data-cs-" + DateTime.Now.ToString("HHmmss"));
            Environment.SetEnvironmentVariable("IME_HELPER_DRYRUN", "1");
            Environment.SetEnvironmentVariable("IME_HELPER_REGROOT", @"HKCU:\Software\ImeHelperTest");
            Environment.SetEnvironmentVariable("IME_HELPER_DATA", dataDir);
            Environment.SetEnvironmentVariable("IME_HELPER_TEST_UI_LANG", null);

            DeleteTestRegRoot();

            Backend be = new Backend();
            IImeBackend iface = be; // 確認完整實作 IImeBackend

            try
            {
                RunAllChecks(be, iface, outDir);
            }
            finally
            {
                Environment.SetEnvironmentVariable("IME_HELPER_TEST_UI_LANG", null);
                DeleteTestRegRoot();
            }

            Console.WriteLine("");
            Console.WriteLine(string.Format("通過 {0}、失敗 {1}", _pass, _fail));
            return _fail > 0 ? 1 : 0;
        }

        private static void DeleteTestRegRoot()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\ImeHelperTest", false);
            }
            catch
            {
                // 忽略不存在或刪除失敗
            }
        }

        private static void RunAllChecks(Backend be, IImeBackend iface, string outDir)
        {
            Console.WriteLine("== 輸入法清單");
            List<ImeItem> ims = iface.GetInstalledImes();
            ImeItem bopomofo = null;
            ImeItem liu = null;
            List<string> allNames = new List<string>();
            foreach (ImeItem it in ims)
            {
                allNames.Add(it.Name);
                if (string.Equals(it.Tip, Backend.BopomofoTip, StringComparison.OrdinalIgnoreCase)) bopomofo = it;
                if (liu == null && it.Name != null && it.Name.IndexOf("嘸蝦米", StringComparison.Ordinal) >= 0) liu = it;
            }
            Check("找得到微軟注音", bopomofo != null);
            Check("微軟注音顯示中文名稱", bopomofo != null && bopomofo.Name != null && bopomofo.Name.IndexOf("注音", StringComparison.Ordinal) >= 0, string.Join(",", allNames.ToArray()));

            if (liu != null)
            {
                be.ClearDryLog();
                iface.SetImeList(new List<string> { liu.Tip, Backend.BopomofoTip }, liu.Tip, false);
                string zhLine = FindDryLine(be, "語言清單 zh-Hant-TW");
                Check("預設排第一個", zhLine != null && zhLine.EndsWith(": " + liu.Tip + ", " + Backend.BopomofoTip, StringComparison.Ordinal), zhLine);
                string joinedDry = string.Join("|", be.GetDryLogSnapshot().ToArray());
                Check("寫入預設輸入法", joinedDry.IndexOf("預設輸入法 => " + liu.Tip, StringComparison.Ordinal) >= 0);
                Check("其他語言保留", CountDryLines(be, "語言清單") == be.GetWinUserLanguageListRaw().Count);
            }

            Check("清單空的要擋", Throws(delegate() { iface.SetImeList(new List<string>(), "", false); }));
            Check("預設不在清單要擋", Throws(delegate() { iface.SetImeList(new List<string> { Backend.BopomofoTip }, "0404:{X}{Y}", false); }));

            Console.WriteLine("== 簡體中文偵測與移除");
            List<FakeLangEntry> fakeWithSimp = new List<FakeLangEntry>
            {
                new FakeLangEntry("zh-Hant-TW"),
                new FakeLangEntry("zh-Hans-CN"),
                new FakeLangEntry("zh-cn"),
                new FakeLangEntry("zh-SG"),
                new FakeLangEntry("en-US")
            };
            List<FakeLangEntry> fakeNoSimp = new List<FakeLangEntry>
            {
                new FakeLangEntry("zh-Hant-TW"),
                new FakeLangEntry("en-US")
            };
            Check("偵測簡體中文項目", Backend.GetSimplifiedZhEntries(fakeWithSimp).Count == 3);
            Check("無簡體中文回傳空", Backend.GetSimplifiedZhEntries(fakeNoSimp).Count == 0);

            try
            {
                be.LanguageListOverride = delegate()
                {
                    IList l = Backend.NewWinUserLanguageListRaw("zh-Hant-TW");
                    Backend.AddLanguageTagToList(l, "zh-Hans-CN");
                    return l;
                };
                ImeListState stSimp = iface.GetImeListState();
                Check("Get-ImeListState 回報 Simplified", stSimp.SimplifiedTags.Contains("zh-Hans-CN"));

                be.ClearDryLog();
                iface.SetImeList(new List<string> { Backend.BopomofoTip }, Backend.BopomofoTip, false);
                Check("未勾移除時保留 zh-Hans-CN", FindDryLine(be, "語言清單 zh-Hans-CN") != null);

                be.ClearDryLog();
                iface.SetImeList(new List<string> { Backend.BopomofoTip }, Backend.BopomofoTip, true);
                Check("勾選 -RemoveSimplified 後移除 zh-Hans", FindDryLine(be, "語言清單 zh-Hans") == null);
                Check("移除簡體後仍保留 zh-Hant-TW", FindDryLine(be, "語言清單 zh-Hant-TW") != null);
            }
            finally
            {
                be.LanguageListOverride = null;
            }

            try
            {
                Environment.SetEnvironmentVariable("IME_HELPER_TEST_UI_LANG", "zh-Hans-CN");
                Check("顯示語言是簡體中文時偵測為 true", be.TestSimplifiedIsDisplayLanguage());
                string errMsg = "";
                try
                {
                    iface.SetImeList(new List<string> { Backend.BopomofoTip }, Backend.BopomofoTip, true);
                }
                catch (Exception ex)
                {
                    errMsg = ex.Message;
                }
                Check("顯示語言是簡體中文時阻擋移除", errMsg.IndexOf("Windows 介面是簡體中文", StringComparison.Ordinal) >= 0, errMsg);
            }
            finally
            {
                Environment.SetEnvironmentVariable("IME_HELPER_TEST_UI_LANG", null);
            }

            Console.WriteLine("== 微軟注音");
            BopomofoState bSet = new BopomofoState();
            bSet.EnglishDefault = true;
            bSet.Simplified = true;
            bSet.WidthHotkey = false;
            iface.SetBopomofo(bSet);
            Check("寫成字串 0x00000001", string.Equals(Convert.ToString(be.GetRegRaw(Backend.ImetcKey, "Default Input Mode")), "0x00000001", StringComparison.Ordinal));
            BopomofoState bGet = iface.GetBopomofo();
            Check("讀回一致", bGet.EnglishDefault && bGet.Simplified && !bGet.WidthHotkey);

            Console.WriteLine("== 切換鍵");
            be.ClearDryLog();
            HotkeyState hSet = new HotkeyState();
            hSet.Language = "2";
            hSet.Layout = "3";
            iface.SetHotkeys(hSet);
            HotkeyState hGet = iface.GetHotkeys();
            Check("寫入語言／輸入法切換鍵",
                hGet.Language == "2" && hGet.Layout == "3"
                && string.Equals(Convert.ToString(be.GetRegRaw(Backend.ToggleKey, "Hotkey")), "2", StringComparison.Ordinal));
            Check("同一組鍵要擋", Throws(delegate()
            {
                HotkeyState bad = new HotkeyState();
                bad.Language = "1";
                bad.Layout = "1";
                iface.SetHotkeys(bad);
            }));
            Check("兩個都不使用可以", !Throws(delegate()
            {
                HotkeyState off = new HotkeyState();
                off.Language = "3";
                off.Layout = "3";
                iface.SetHotkeys(off);
            }));
            Check("通知系統重讀（DryRun 記錄）", string.Join("|", be.GetDryLogSnapshot().ToArray()).IndexOf("切換鍵", StringComparison.Ordinal) >= 0);

            Console.WriteLine("== 備份與還原");
            DeleteTestRegRoot();
            be.SetRegString(Backend.ImetcKey, "Default Input Mode", "0x00000000");
            iface.SaveBackup();
            Check("建立備份檔", iface.HasBackup());

            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> bk = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(be.BackupFilePath, Encoding.UTF8));
            object layoutVal = "NOT_FOUND";
            foreach (Dictionary<string, object> r in Backend.ToDictList(Backend.GetDictValue(bk, "registry")))
            {
                if (string.Equals(Convert.ToString(Backend.GetDictValue(r, "name")), "Layout Hotkey", StringComparison.Ordinal))
                {
                    layoutVal = Backend.GetDictValue(r, "value");
                    break;
                }
            }
            Check("備份記下原本沒有的值為 null", layoutVal == null);

            iface.SetBopomofo(bSet);
            HotkeyState hMod = new HotkeyState();
            hMod.Language = "2";
            hMod.Layout = "1";
            iface.SetHotkeys(hMod);
            iface.SaveBackup(); // 第二次不可覆蓋
            Dictionary<string, object> bk2 = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(be.BackupFilePath, Encoding.UTF8));
            Check("備份不覆蓋", string.Equals(Convert.ToString(Backend.GetDictValue(bk2, "savedAt")), Convert.ToString(Backend.GetDictValue(bk, "savedAt")), StringComparison.Ordinal));

            be.ClearDryLog();
            Check("復原回傳 OK", be.RestoreBackupInternal() == "OK");
            Check("復原：原本有的值回原值", string.Equals(Convert.ToString(be.GetRegRaw(Backend.ImetcKey, "Default Input Mode")), "0x00000000", StringComparison.Ordinal));
            Check("復原：原本沒有的值移除", be.GetRegRaw(Backend.ToggleKey, "Layout Hotkey") == null);
            Check("復原：語言清單照備份重建", CountDryLines(be, "語言清單") == Backend.ToDictList(Backend.GetDictValue(bk, "languages")).Count);

            string pinyinTip = "0804:{81D4E9C9-1D3B-41BC-9E6C-4B40BF79E35E}{FA550B04-5AD7-411F-A5AC-CA038EC515D7}";
            Dictionary<string, object> simpBackup = new Dictionary<string, object>();
            simpBackup["savedAt"] = "2026-12-17 00:00:00";
            simpBackup["version"] = "1.0.2";
            simpBackup["override"] = Backend.BopomofoTip;
            simpBackup["languages"] = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "tag", "zh-Hant-TW" }, { "tips", new List<string> { Backend.BopomofoTip } } },
                new Dictionary<string, object> { { "tag", "zh-Hans-CN" }, { "tips", new List<string> { pinyinTip } } }
            };
            simpBackup["registry"] = new List<object>();
            simpBackup["perApp"] = false;
            simpBackup["legacyBar"] = false;

            string origBackupJson = File.ReadAllText(be.BackupFilePath, Encoding.UTF8);
            try
            {
                File.WriteAllText(be.BackupFilePath, ser.Serialize(simpBackup), new UTF8Encoding(false));
                be.ClearDryLog();
                Check("復原含簡體中文的備份回傳 OK", be.RestoreBackupInternal() == "OK");
                bool hasPinyin = false;
                foreach (string line in be.GetDryLogSnapshot())
                {
                    if (line == "語言清單 zh-Hans-CN: " + pinyinTip) hasPinyin = true;
                }
                Check("復原重新加回 zh-Hans-CN 與拼音", hasPinyin);
            }
            finally
            {
                File.WriteAllText(be.BackupFilePath, origBackupJson, new UTF8Encoding(false));
            }

            be.ClearDryLog();
            iface.RestoreWindowsDefault();
            BopomofoState bDef = iface.GetBopomofo();
            HotkeyState hDef = iface.GetHotkeys();
            Check("預設：注音選項回出廠值", !bDef.EnglishDefault && !bDef.Simplified && bDef.WidthHotkey);
            Check("預設：切換鍵 Alt+Shift／Ctrl+Shift", hDef.Language == "1" && hDef.Layout == "2");
            string defDry = string.Join("|", be.GetDryLogSnapshot().ToArray()) + "|";
            Check("預設：繁中只留微軟注音", defDry.IndexOf("zh-Hant-TW: " + Backend.BopomofoTip + "|", StringComparison.Ordinal) >= 0, defDry);

            Console.WriteLine("== 修復");
            be.ClearDryLog();
            iface.RestartTextInput();
            List<string> fixDry = be.GetDryLogSnapshot();
            Check("重啟輸入法（DryRun 記錄）", fixDry.Count > 0 && fixDry[0].IndexOf("ctfmon", StringComparison.Ordinal) >= 0);
            Check("登入畫面（DryRun）", be.CopyToLoginScreenInternal() == "OK");

            Console.WriteLine("== 狀況報告");
            string userProfile = Environment.GetEnvironmentVariable("USERPROFILE") ?? "";
            string userName = Environment.GetEnvironmentVariable("USERNAME") ?? "";
            iface.LogError("測試錯誤 " + userProfile + @"\x");
            string rep = iface.GetDiagReport();
            Check("有版本與輸入法",
                (rep.IndexOf("IME Helper " + iface.AppVersion, StringComparison.Ordinal) >= 0 && rep.IndexOf("微軟注音", StringComparison.Ordinal) >= 0)
                || rep.IndexOf("Bopomofo", StringComparison.OrdinalIgnoreCase) >= 0);
            Check("不含使用者資料夾", string.IsNullOrEmpty(userProfile) || rep.IndexOf(userProfile, StringComparison.OrdinalIgnoreCase) < 0);
            Check("不含使用者名稱", string.IsNullOrEmpty(userName) || !Regex.IsMatch(rep, Regex.Escape(userName), RegexOptions.IgnoreCase));

            Console.WriteLine("== 回報紀錄與回覆");
            string id = Backend.NewReportId();
            Check("回報編號 24 位十六進位", Regex.IsMatch(id, "^[0-9a-f]{24}$"));
            be.AddReportRecord(id, "測試標題");
            Check("記錄回報編號", be.GetReportIds().Contains(id));
            Dictionary<string, object> fakeReplies = new Dictionary<string, object>();
            fakeReplies[id] = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object>
                {
                    { "rid", "r1" },
                    { "kind", "fixed" },
                    { "version", "v1.0.1" },
                    { "text", "修好了" }
                }
            };
            List<ReplyItem> newReplies = be.FilterNewReplies(fakeReplies);
            Check("找到新回覆", newReplies.Count == 1 && newReplies[0].Title == "測試標題");
            iface.MarkRepliesSeen(newReplies);
            Check("看過就不再提醒", be.FilterNewReplies(fakeReplies).Count == 0);

            Console.WriteLine("== 版本比較");
            Check("1.0.1 > 1.0.0", iface.CompareVersion("v1.0.1", "1.0.0") == 1);
            Check("1.10.0 > 1.9.9", iface.CompareVersion("v1.10.0", "1.9.9") == 1);
            Check("相同", iface.CompareVersion("v1.0.0", "1.0.0") == 0);
            Check("舊版", iface.CompareVersion("v0.9.0", "1.0.0") == -1);

            Console.WriteLine("== 更新安全檢查");
            string tgt = Path.Combine(outDir, "target.exe");
            File.WriteAllText(tgt, "original", new UTF8Encoding(false));
            ReleaseInfo badHost = new ReleaseInfo();
            badHost.Url = "https://example.com/x.exe";
            badHost.Sha = "ab";
            badHost.Size = 1;
            Check("非 GitHub 網址不下載", iface.SaveUpdate(badHost, tgt).IndexOf("GitHub", StringComparison.Ordinal) >= 0);

            ReleaseInfo noSha = new ReleaseInfo();
            noSha.Url = "https://github.com/x";
            noSha.Sha = "";
            noSha.Size = 1;
            Check("沒指紋不下載", iface.SaveUpdate(noSha, tgt).IndexOf("指紋", StringComparison.Ordinal) >= 0);
            Check("原檔沒被動", File.ReadAllText(tgt, Encoding.UTF8) == "original");

            Console.WriteLine("== IX3 接線與本機自我更新掛鉤");
            string backupRaw = File.ReadAllText(be.BackupFilePath, Encoding.UTF8);
            Match savedAtMatch = Regex.Match(backupRaw, "\"savedAt\"\\s*:\\s*\"([^\"]+)\"");
            Check("backup.json savedAt 符合 UI 正規式",
                savedAtMatch.Success && Regex.IsMatch(savedAtMatch.Groups[1].Value, @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$"));
            Check("ReplyItem 填入 ReportId 與 At",
                newReplies.Count == 1 && newReplies[0].ReportId == id && !string.IsNullOrEmpty(newReplies[0].At));

            string localNew = Path.Combine(outDir, "candidate.exe");
            File.WriteAllText(localNew, "new-binary-content-v1.1.1", new UTF8Encoding(false));
            string localNewSha;
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            using (FileStream fs = File.OpenRead(localNew))
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                localNewSha = sb.ToString();
            }

            string prevUpdSrc = Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_SRC");
            string prevUpdSha = Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_SHA");
            string prevUpdTag = Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_TAG");
            try
            {
                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_SRC", localNew);
                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_SHA", new string('0', 64));
                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_TAG", "v1.1.1");

                // 即使開了本機掛鉤，非 GitHub 網址仍必須擋下
                Check("本機掛鉤不削弱非 GitHub 檢查", iface.SaveUpdate(badHost, tgt).IndexOf("GitHub", StringComparison.Ordinal) >= 0);

                ReleaseInfo wrongShaRel = iface.GetLatestRelease();
                string wrongRes = iface.SaveUpdate(wrongShaRel, tgt);
                Check("錯誤 SHA256 拒絕更新", wrongRes.IndexOf("SHA256", StringComparison.Ordinal) >= 0);
                Check("錯誤 SHA256 原檔不動且無殘留 .new",
                    File.ReadAllText(tgt, Encoding.UTF8) == "original" && !File.Exists(tgt + ".new"));

                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_SHA", localNewSha);
                ReleaseInfo okRel = iface.GetLatestRelease();
                string okRes = iface.SaveUpdate(okRel, tgt);
                Check("正確 SHA256 本機換檔成功", okRes == "OK" && File.ReadAllText(tgt, Encoding.UTF8) == "new-binary-content-v1.1.1");
                Check("換檔後無殘留 .new", !File.Exists(tgt + ".new"));
            }
            finally
            {
                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_SRC", prevUpdSrc);
                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_SHA", prevUpdSha);
                Environment.SetEnvironmentVariable("IME_HELPER_UPDATE_TAG", prevUpdTag);
            }
        }
    }
}
