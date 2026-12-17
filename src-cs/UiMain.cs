// UiMain.cs — 主視窗：標題與目前狀態、5 個分頁、底部連結與版本、非同步載入、啟動計時與離屏截圖
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ImeHelper
{
    internal sealed class UiMain
    {
        public Form Form { get; private set; }

        private readonly IImeBackend _backend;
        private readonly Label _statusLabel;
        private readonly TabControl _tabs;
        private readonly LinkLabel _replyLink;
        private readonly LinkLabel _updateLink;

        private readonly UiTabList _tabList;
        private readonly UiTabFix _tabFix;
        private readonly UiTabBopomofo _tabBopomofo;
        private readonly UiTabSwitch _tabSwitch;
        private readonly UiTabRestore _tabRestore;

        private ReleaseInfo _latestRelease;
        private List<ReplyItem> _newReplies;

        private sealed class FastSettingsData
        {
            public BopomofoState Bopomofo;
            public HotkeyState Hotkeys;
            public PerAppState PerApp;
            public bool HasBackup;
            public string BackupSavedAt;
        }

        private sealed class ImeListData
        {
            public List<ImeItem> Installed;
            public ImeListState State;
        }

        private sealed class StartupCheckData
        {
            public ReleaseInfo LatestRelease;
            public List<ReplyItem> NewReplies;
        }

        public UiMain(IImeBackend backend)
        {
            _backend = backend;
            UiCommon.AppTitle = backend.AppName;

            Form f = UiCommon.NewForm(backend.AppName, 520, 486);
            Form = f;
            UiCommon.MainForm = f;

            UiCommon.AddLabel(f, "輸入法小幫手", 16, 10, 300, 30,
                "專門解決 Windows 輸入法的各種疑難。滑鼠移到文字或按鈕上，會出現更詳細的說明。",
                UiCommon.NewFont(15f, true), null);

            _statusLabel = UiCommon.AddLabel(f, "讀取中…", 18, 44, 490, 22,
                "這台電腦目前的輸入法狀態。", UiCommon.NewFont(9.5f), UiCommon.ColorGray);

            _tabs = new TabControl();
            _tabs.SetBounds(12, 72, 496, 360);

            Action refreshAction = delegate { RefreshAllAsync(null); };
            _tabList = new UiTabList(backend, refreshAction);
            _tabFix = new UiTabFix(backend, refreshAction);
            _tabBopomofo = new UiTabBopomofo(backend, refreshAction);
            _tabSwitch = new UiTabSwitch(backend, refreshAction);
            _tabRestore = new UiTabRestore(backend, refreshAction);

            _tabs.TabPages.Add(_tabList.Page);
            _tabs.TabPages.Add(_tabFix.Page);
            _tabs.TabPages.Add(_tabBopomofo.Page);
            _tabs.TabPages.Add(_tabSwitch.Page);
            _tabs.TabPages.Add(_tabRestore.Page);
            f.Controls.Add(_tabs);

            LinkLabel report = UiCommon.AddLink(f, "回報問題", 16, 448, 110,
                "有問題或建議，直接寄給開發者。可以選擇附上輸入法狀況報告。");
            report.LinkClicked += delegate
            {
                UiFeedback.ShowFeedbackDialog(_backend, Form, "");
            };

            _replyLink = UiCommon.AddLink(f, "", 130, 448, 150,
                "開發者回覆了你之前送出的回報，點這裡看。");
            _replyLink.Visible = false;
            _replyLink.LinkClicked += delegate
            {
                if (_newReplies == null || _newReplies.Count == 0) return;
                List<ReplyItem> items = _newReplies;
                UiFeedback.ShowRepliesDialog(_backend, Form, items);
                try { _backend.MarkRepliesSeen(items); } catch { }
                _replyLink.Visible = false;
            };

            _updateLink = UiCommon.AddLink(f, "", 284, 448, 150,
                "有新版本，點這裡自動下載並更新（會核對檔案指紋，確保是官方版本）。");
            _updateLink.Visible = false;
            _updateLink.LinkColor = UiCommon.ColorOrange;
            _updateLink.LinkClicked += delegate { InvokeSelfUpdate(); };

            Label ver = UiCommon.AddLabel(f, "v" + backend.AppVersion, 440, 450, 68, 20,
                "目前版本。", UiCommon.NewFont(9f), UiCommon.ColorGray);
            ver.TextAlign = ContentAlignment.TopRight;

            // 初始顯示輕量「讀取中…」狀態，不呼叫任何後端
            _tabList.SetLoading();
            _tabBopomofo.SetLoading();
            _tabSwitch.SetLoading();
            _tabRestore.SetLoading();

            UiCommon.CompleteForm(f);
            f.Shown += OnFormShown;
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            string timingFile = Environment.GetEnvironmentVariable("IME_HELPER_TIMING");
            if (!string.IsNullOrEmpty(timingFile))
            {
                try
                {
                    double ms = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
                    string dir = Path.GetDirectoryName(timingFile);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(timingFile, Math.Round(ms).ToString(CultureInfo.InvariantCulture), Encoding.UTF8);
                }
                catch { }
            }

            if (string.Equals(Environment.GetEnvironmentVariable("IME_HELPER_AUTOCLOSE"), "1", StringComparison.Ordinal))
            {
                Form.BeginInvoke((Action)delegate { Form.Close(); });
                return;
            }

            if (IsAutoUpdateTest())
            {
                string exePath = Application.ExecutablePath;
                string oldPath = exePath + ".old";
                // 若剛重啟且 .old 正在背景刪除，短暫等它清完再記錄狀態
                for (int i = 0; i < 15 && File.Exists(oldPath); i++)
                {
                    Thread.Sleep(100);
                }
                AppendUpdateTestLog("START exe=" + Path.GetFileName(exePath) + " oldExists=" + File.Exists(oldPath) + " files=" + ListExeDirFiles(exePath));
                StartStartupCheck();
                return;
            }

            RefreshAllAsync(null);
            StartStartupCheck();
        }

        /// <summary>在背景執行緒分兩條讀取：快速登錄檔設定與較慢的語言清單，完成後各自填回畫面。</summary>
        public void RefreshAllAsync(Action onAllCompleted)
        {
            int pending = 2;
            Action markDone = delegate
            {
                pending--;
                if (pending == 0 && onAllCompleted != null) onAllCompleted();
            };

            // 1. 快速設定（注音、切換方式、備份狀態）
            UiCommon.RunBg<FastSettingsData>(Form, delegate
            {
                FastSettingsData d = new FastSettingsData();
                d.Bopomofo = _backend.GetBopomofo();
                d.Hotkeys = _backend.GetHotkeys();
                d.PerApp = _backend.GetPerApp();
                d.HasBackup = _backend.HasBackup();
                d.BackupSavedAt = d.HasBackup ? UiTabRestore.ReadBackupSavedAt(_backend.DataDir) : "";
                return d;
            }, delegate(FastSettingsData d, Exception err)
            {
                if (err != null)
                {
                    try { _backend.LogError("畫面更新失敗：" + err.Message); } catch { }
                }
                else if (d != null)
                {
                    _tabBopomofo.ApplyData(d.Bopomofo);
                    _tabSwitch.ApplyData(d.Hotkeys, d.PerApp);
                    _tabRestore.ApplyData(d.HasBackup, d.BackupSavedAt);
                }
                markDone();
            });

            // 2. 語言清單（可能較慢，不擋其他分頁）
            UiCommon.RunBg<ImeListData>(Form, delegate
            {
                ImeListData d = new ImeListData();
                d.Installed = _backend.GetInstalledImes();
                d.State = _backend.GetImeListState();
                return d;
            }, delegate(ImeListData d, Exception err)
            {
                if (err != null)
                {
                    try { _backend.LogError("畫面更新失敗：" + err.Message); } catch { }
                    _statusLabel.Text = "";
                }
                else if (d != null)
                {
                    _tabList.ApplyData(d.Installed, d.State);
                    UpdateStatusLabel(d.Installed, d.State);
                }
                markDone();
            });
        }

        private void UpdateStatusLabel(List<ImeItem> installed, ImeListState st)
        {
            if (st == null)
            {
                _statusLabel.Text = "";
                return;
            }
            string defTip = !string.IsNullOrEmpty(st.DefaultTip)
                ? st.DefaultTip
                : (st.Tips != null && st.Tips.Count > 0 ? st.Tips[0] : "");
            string defName = !string.IsNullOrEmpty(defTip) ? FindImeName(defTip, installed) : "（無）";
            int count = st.Tips != null ? st.Tips.Count : 0;
            _statusLabel.Text = "目前預設：" + defName + "　・　切換清單裡有 " + count + " 個中文輸入法";
        }

        private static string FindImeName(string tip, List<ImeItem> installed)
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
            return tip;
        }

        private void StartStartupCheck()
        {
            UiCommon.RunBg<StartupCheckData>(Form, delegate
            {
                StartupCheckData res = new StartupCheckData();
                try { res.LatestRelease = _backend.GetLatestRelease(); } catch { }
                try { res.NewReplies = _backend.GetNewReplies(); } catch { }
                return res;
            }, delegate(StartupCheckData res, Exception err)
            {
                if (res == null) return;
                if (res.LatestRelease != null && !string.IsNullOrEmpty(res.LatestRelease.Tag)
                    && _backend.CompareVersion(res.LatestRelease.Tag, _backend.AppVersion) > 0)
                {
                    _latestRelease = res.LatestRelease;
                    _updateLink.Text = "↑ 有新版 " + res.LatestRelease.Tag;
                    _updateLink.Visible = true;
                }
                if (res.NewReplies != null && res.NewReplies.Count > 0)
                {
                    _newReplies = res.NewReplies;
                    _replyLink.Text = "開發者回覆了你（" + res.NewReplies.Count + "）";
                    _replyLink.Visible = true;
                }
                if (IsAutoUpdateTest())
                {
                    if (_latestRelease != null)
                    {
                        InvokeSelfUpdate();
                    }
                    else
                    {
                        string exePath = Application.ExecutablePath;
                        AppendUpdateTestLog("UP_TO_DATE files=" + ListExeDirFiles(exePath));
                        Form.Close();
                    }
                }
            });
        }

        private static bool IsAutoUpdateTest()
        {
            return string.Equals(Environment.GetEnvironmentVariable("IME_HELPER_DRYRUN"), "1", StringComparison.Ordinal)
                && string.Equals(Environment.GetEnvironmentVariable("IME_HELPER_AUTOUPDATE_TEST"), "1", StringComparison.Ordinal);
        }

        private void AppendUpdateTestLog(string message)
        {
            string logPath = Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_LOG");
            if (string.IsNullOrEmpty(logPath)) return;
            try
            {
                string line = string.Format("[{0}] pid={1} ver={2} {3}",
                    DateTime.Now.ToString("HH:mm:ss.fff"),
                    Process.GetCurrentProcess().Id,
                    _backend.AppVersion,
                    message);
                File.AppendAllText(logPath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private static string ListExeDirFiles(string exePath)
        {
            try
            {
                string dir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "";
                string[] files = Directory.GetFiles(dir, "IME-Helper*");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                List<string> names = new List<string>();
                foreach (string f in files)
                {
                    FileInfo fi = new FileInfo(f);
                    names.Add(fi.Name + "(" + fi.Length + ")");
                }
                return string.Join(", ", names.ToArray());
            }
            catch
            {
                return "";
            }
        }

        private void InvokeSelfUpdate()
        {
            ReleaseInfo rel = _latestRelease;
            if (rel == null) return;
            // 一律換自己這支 exe；不讀 IME_HELPER_SELF（那是 .cmd 版用的，從過渡 .cmd 開啟時會繼承到指向 .cmd 的值）
            string self = Application.ExecutablePath;
            if (string.IsNullOrEmpty(self) || !File.Exists(self))
            {
                if (!string.IsNullOrEmpty(rel.Page)) Process.Start(rel.Page);
                return;
            }
            bool autoTest = IsAutoUpdateTest();
            if (!autoTest && !UiCommon.ConfirmMsg("有新版 " + rel.Tag + "（目前 v" + _backend.AppVersion + "）。\n要現在更新嗎？更新完會自動重新開啟。"))
            {
                return;
            }
            _updateLink.Text = "下載中…";
            _updateLink.Enabled = false;

            UiCommon.RunBg<string>(Form, delegate
            {
                return _backend.SaveUpdate(rel, self);
            }, delegate(string res, Exception err)
            {
                if (err == null && string.Equals(res, "OK", StringComparison.Ordinal))
                {
                    if (autoTest)
                    {
                        AppendUpdateTestLog("SAVE_OK target=" + Path.GetFileName(self) + " files=" + ListExeDirFiles(self));
                    }
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(self);
                        psi.UseShellExecute = false;
                        if (autoTest) psi.WindowStyle = ProcessWindowStyle.Minimized;
                        Process.Start(psi);
                    }
                    catch { }
                    Form.Close();
                    return;
                }
                string msg = err != null ? err.Message : (res ?? "更新失敗");
                try { _backend.LogError("更新失敗：" + msg); } catch { }
                if (autoTest)
                {
                    AppendUpdateTestLog("SAVE_FAIL msg=" + msg + " files=" + ListExeDirFiles(self));
                    Form.Close();
                    return;
                }
                _updateLink.Text = "↑ 有新版 " + rel.Tag;
                _updateLink.Enabled = true;
                if (UiCommon.ConfirmMsg(msg + "\n\n要打開下載頁手動更新嗎？"))
                {
                    if (!string.IsNullOrEmpty(rel.Page)) Process.Start(rel.Page);
                }
            });
        }

        /// <summary>離屏截圖模式：不連網、先拍讀取中狀態，等所有分頁資料載完後再將 5 個分頁與回報視窗畫成 PNG。</summary>
        public void SaveScreens(string dir)
        {
            Directory.CreateDirectory(dir);
            UiCommon.ShowOffScreen(Form);

            // 先拍「讀取中」狀態的 tab1（此時背景尚未載入，套用按鈕與底部列仍應完整顯示）
            _tabs.SelectedIndex = 0;
            UiCommon.SaveWindowShot(Form, Path.Combine(dir, "tab1-loading.png"));

            bool loaded = false;
            RefreshAllAsync(delegate { loaded = true; });
            DateTime deadline = DateTime.UtcNow.AddSeconds(15);
            while (!loaded && DateTime.UtcNow < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
            Application.DoEvents();

            for (int i = 0; i < _tabs.TabCount; i++)
            {
                if (i == 0 && _tabs.TabCount > 1 && _tabs.SelectedIndex == 0)
                {
                    _tabs.SelectedIndex = 1;
                    Application.DoEvents();
                }
                _tabs.SelectedIndex = i;
                Application.DoEvents();
                UiCommon.ForceRedraw(_tabs.SelectedTab);
                UiCommon.SaveWindowShot(Form, Path.Combine(dir, "tab" + (i + 1) + ".png"));
            }

            using (Form fb = UiFeedback.NewFeedbackForm(_backend, ""))
            {
                UiCommon.ShowOffScreen(fb);
                UiCommon.SaveWindowShot(fb, Path.Combine(dir, "feedback.png"));
                fb.Close();
            }
            Form.Close();
        }
    }
}
