// FakeBackend.cs — IX1 開發與驗收用假後端（內建範例資料，語言清單呼叫模擬 800 ms 延遲）
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ImeHelper
{
    public sealed class FakeBackend : IImeBackend
    {
        private const string BopomofoTip = "0404:{B115690A-EA02-48D5-A231-E3578D2FDF80}{B2F9C502-1742-11D4-9790-0080C882687E}";
        private const string BoshiamyTip = "0404:{A1111111-2222-3333-4444-555555555555}{66666666-7777-8888-9999-AAAAAAAAAAAA}";
        private const string ChangJieTip = "0404:{531FDEBF-9B4C-4A43-A2AA-960E8FCDC732}{4BDF9F03-C7D3-11D4-B2AB-0080C882687E}";
        private const string QuickTip    = "0404:{531FDEBF-9B4C-4A43-A2AA-960E8FCDC732}{6024B45F-5C54-11D4-B921-0080C882687E}";

        private readonly List<ImeItem> _installed;
        private ImeListState _listState;
        private BopomofoState _bopomofo;
        private HotkeyState _hotkeys;
        private PerAppState _perApp;
        private bool _hasBackup;
        private readonly List<string> _errorLog = new List<string>();

        public string AppName { get { return "輸入法小幫手 IME Helper"; } }
        public string AppVersion { get { return Environment.GetEnvironmentVariable("IME_HELPER_VERSION") ?? "1.1.0"; } }
        public string DataDir { get { return Path.Combine(Path.GetTempPath(), "IME-Helper-FakeData"); } }

        public FakeBackend()
        {
            _installed = new List<ImeItem>
            {
                MakeItem(BopomofoTip, "微軟注音"),
                MakeItem(BoshiamyTip, "嘸蝦米輸入法"),
                MakeItem(ChangJieTip, "微軟倉頡"),
                MakeItem(QuickTip, "微軟速成")
            };

            _listState = new ImeListState();
            _listState.Tips.Add(BoshiamyTip);
            _listState.Tips.Add(BopomofoTip);
            _listState.DefaultTip = BoshiamyTip;
            _listState.SimplifiedTags.Add("zh-Hans-CN");
            _listState.SimplifiedIsDisplayLanguage = false;

            _bopomofo = new BopomofoState();
            _bopomofo.EnglishDefault = false;
            _bopomofo.Simplified = false;
            _bopomofo.WidthHotkey = true;

            _hotkeys = new HotkeyState();
            _hotkeys.Language = "1";
            _hotkeys.Layout = "2";

            _perApp = new PerAppState();
            _perApp.PerApp = true;
            _perApp.LegacyBar = false;

            _hasBackup = false;
        }

        private static ImeItem MakeItem(string tip, string name)
        {
            ImeItem it = new ImeItem();
            it.Tip = tip;
            it.Name = name;
            return it;
        }

        public List<ImeItem> GetInstalledImes()
        {
            return new List<ImeItem>(_installed);
        }

        public ImeListState GetImeListState()
        {
            // 模擬真實環境 Get-WinUserLanguageList 約 800 ms 延遲
            Thread.Sleep(800);
            ImeListState copy = new ImeListState();
            copy.Tips = new List<string>(_listState.Tips);
            copy.DefaultTip = _listState.DefaultTip;
            copy.SimplifiedTags = new List<string>(_listState.SimplifiedTags);
            copy.SimplifiedIsDisplayLanguage = _listState.SimplifiedIsDisplayLanguage;
            return copy;
        }

        public void SetImeList(List<string> tips, string defaultTip, bool removeSimplified)
        {
            if (tips == null || tips.Count == 0) throw new InvalidOperationException("至少要保留一個輸入法。");
            Thread.Sleep(800);
            _listState.Tips = new List<string>(tips);
            _listState.DefaultTip = defaultTip ?? tips[0];
            if (removeSimplified) _listState.SimplifiedTags.Clear();
        }

        public BopomofoState GetBopomofo()
        {
            BopomofoState s = new BopomofoState();
            s.EnglishDefault = _bopomofo.EnglishDefault;
            s.Simplified = _bopomofo.Simplified;
            s.WidthHotkey = _bopomofo.WidthHotkey;
            return s;
        }

        public void SetBopomofo(BopomofoState s)
        {
            if (s == null) return;
            _bopomofo.EnglishDefault = s.EnglishDefault;
            _bopomofo.Simplified = s.Simplified;
            _bopomofo.WidthHotkey = s.WidthHotkey;
        }

        public HotkeyState GetHotkeys()
        {
            HotkeyState s = new HotkeyState();
            s.Language = _hotkeys.Language;
            s.Layout = _hotkeys.Layout;
            return s;
        }

        public void SetHotkeys(HotkeyState s)
        {
            if (s == null) return;
            if (s.Language != "3" && s.Language == s.Layout)
            {
                throw new InvalidOperationException("「切換語言」和「切換輸入法」不能用同一組按鍵。");
            }
            _hotkeys.Language = s.Language;
            _hotkeys.Layout = s.Layout;
        }

        public PerAppState GetPerApp()
        {
            PerAppState s = new PerAppState();
            s.PerApp = _perApp.PerApp;
            s.LegacyBar = _perApp.LegacyBar;
            return s;
        }

        public void SetPerApp(PerAppState s)
        {
            if (s == null) return;
            _perApp.PerApp = s.PerApp;
            _perApp.LegacyBar = s.LegacyBar;
        }

        public void RestartTextInput()
        {
            Thread.Sleep(150);
        }

        public void CopyToLoginScreen()
        {
            Thread.Sleep(150);
        }

        public bool IsAdmin()
        {
            return false;
        }

        public bool HasBackup()
        {
            return _hasBackup;
        }

        public void SaveBackup()
        {
            if (_hasBackup) return;
            _hasBackup = true;
        }

        public void RestoreBackup()
        {
            if (!_hasBackup) return;
            _listState.Tips = new List<string> { BoshiamyTip, BopomofoTip };
            _listState.DefaultTip = BoshiamyTip;
        }

        public void RestoreWindowsDefault()
        {
            SaveBackup();
            _listState.Tips = new List<string> { BopomofoTip };
            _listState.DefaultTip = "";
            _bopomofo.EnglishDefault = false;
            _bopomofo.Simplified = false;
            _bopomofo.WidthHotkey = true;
            _hotkeys.Language = "1";
            _hotkeys.Layout = "2";
            _perApp.PerApp = false;
        }

        public string GetDiagReport()
        {
            return "IME Helper " + AppVersion + " (FakeBackend)\r\n"
                + "OS: Windows 11 (Simulated)\r\n"
                + "Default: " + _listState.DefaultTip + "\r\n"
                + "Tips: " + string.Join(", ", _listState.Tips.ToArray()) + "\r\n";
        }

        public string SendFeedback(string title, string body, bool wantReply, string refId)
        {
            Thread.Sleep(300);
            return "FAKE-" + DateTime.Now.ToString("yyyyMMddHHmmss");
        }

        public List<ReplyItem> GetNewReplies()
        {
            return new List<ReplyItem>();
        }

        public void MarkRepliesSeen(List<ReplyItem> items)
        {
        }

        public ReleaseInfo GetLatestRelease()
        {
            return null;
        }

        public int CompareVersion(string a, string b)
        {
            return string.CompareOrdinal(a ?? "", b ?? "");
        }

        public string SaveUpdate(ReleaseInfo info, string targetPath)
        {
            return "FakeBackend 不執行實際更新。";
        }

        public void LogError(string text)
        {
            _errorLog.Add(DateTime.Now.ToString("HH:mm:ss") + " " + text);
        }
    }
}
