// Contract.cs — UI 與後端之間的約定（IX1 介面、IX2 後端都照這份；要改先找 Claude）
// C# 5（Windows 內建 csc 4.8）：不可用 $"" 字串插值、?.、nameof、=> 屬性。
// 後端 1:1 對應 src/*.ps1 的行為（v1.0.2），包含 DRYRUN／REGROOT／DATA 測試環境變數。
using System;
using System.Collections.Generic;

namespace ImeHelper
{
    public class ImeItem
    {
        public string Tip;   // 例 0404:{...}{...}，一律大寫
        public string Name;  // 顯示名稱（嘸蝦米、微軟注音…）
        public override string ToString() { return Name; }
    }

    public class ImeListState
    {
        public List<string> Tips = new List<string>();        // 目前 zh-Hant-TW 底下的 tip（大寫）
        public string DefaultTip = "";                         // 預設輸入法 tip（大寫，可能空）
        public List<string> SimplifiedTags = new List<string>(); // 清單裡的簡體中文語言 tag
        public bool SimplifiedIsDisplayLanguage;               // Windows 介面是簡體中文
    }

    public class BopomofoState { public bool EnglishDefault; public bool Simplified; public bool WidthHotkey; }
    public class HotkeyState { public string Language = "1"; public string Layout = "2"; } // "1" Alt+Shift、"2" Ctrl+Shift、"3" 不使用
    public class PerAppState { public bool PerApp; public bool LegacyBar; }

    public class ReleaseInfo { public string Tag = ""; public string Page = ""; public string Url = ""; public long Size; public string Sha = ""; }
    public class ReplyItem { public string ReportId = ""; public string Title = ""; public string Text = ""; public string Kind = ""; public string At = ""; }

    public interface IImeBackend
    {
        string AppName { get; }
        string AppVersion { get; }      // 例 "1.1.0"
        string DataDir { get; }

        // 語言清單（底層是 Get/Set-WinUserLanguageList，第一次呼叫較慢；UI 要在背景執行緒呼叫）
        List<ImeItem> GetInstalledImes();
        ImeListState GetImeListState();
        void SetImeList(List<string> tips, string defaultTip, bool removeSimplified); // 錯誤用 Exception（中文訊息）

        BopomofoState GetBopomofo();
        void SetBopomofo(BopomofoState s);
        HotkeyState GetHotkeys();
        void SetHotkeys(HotkeyState s);
        PerAppState GetPerApp();
        void SetPerApp(PerAppState s);

        void RestartTextInput();
        void CopyToLoginScreen();       // 需要系統管理員；UI 先確認
        bool IsAdmin();

        bool HasBackup();
        void SaveBackup();              // 只在第一次修改前備份（已有就不動）
        void RestoreBackup();
        void RestoreWindowsDefault();

        string GetDiagReport();         // 「輸入法狀況報告」純文字

        // 回報與更新
        string SendFeedback(string title, string body, bool wantReply, string refId); // 回傳回報 id；失敗丟 Exception
        List<ReplyItem> GetNewReplies(); // 只回未看過的
        void MarkRepliesSeen(List<ReplyItem> items);
        ReleaseInfo GetLatestRelease();
        int CompareVersion(string a, string b);
        string SaveUpdate(ReleaseInfo info, string targetPath); // 'OK' 或中文錯誤訊息；任何不符都不動原檔

        void LogError(string text);
    }
}
