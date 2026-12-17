// UiTabRestore.cs — 第 5 分頁：還原
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ImeHelper
{
    internal sealed class UiTabRestore
    {
        public TabPage Page { get; private set; }

        private readonly IImeBackend _backend;
        private readonly Action _refreshAll;
        private readonly Label _info;
        private readonly Button _b1;

        public UiTabRestore(IImeBackend backend, Action refreshAll)
        {
            _backend = backend;
            _refreshAll = refreshAll;

            TabPage p = UiCommon.NewPage("還原");
            Page = p;
            Font bold = UiCommon.NewFont(10.5f, true);

            UiCommon.AddLabel(p, "回到第一次使用小幫手之前的樣子", 14, 14, 310, 24, "", bold, null);
            _info = UiCommon.AddLabel(p, "讀取中…", 14, 40, 310, 40, "", UiCommon.NewFont(9f), UiCommon.ColorGray);
            _b1 = UiCommon.AddButton(p, "復原", 330, 12, 140,
                "把小幫手改過的輸入法清單、預設、微軟注音、切換方式，全部改回第一次修改前的樣子。");
            _b1.Enabled = false;
            _b1.Click += delegate
            {
                if (!UiCommon.ConfirmMsg("要把輸入法設定復原成第一次使用小幫手之前的樣子嗎？")) return;
                UiCommon.InvokeUiAction(
                    UiCommon.MainForm,
                    _backend,
                    delegate { _backend.RestoreBackup(); },
                    "已復原。已經開著的程式可能要關掉重開才會套用。",
                    true,
                    _refreshAll);
            };

            UiCommon.AddLabel(p, "恢復 Windows 原廠設定", 14, 100, 310, 24, "", bold, null);
            UiCommon.AddLabel(p, "繁中只留微軟注音、注音選項和切換鍵回到出廠值。",
                14, 126, 310, 40, "", UiCommon.NewFont(9f), UiCommon.ColorGray);
            Button b2 = UiCommon.AddButton(p, "恢復預設", 330, 98, 140,
                "其他語言不會動。恢復前會先備份，之後還能用上面的「復原」改回來。");
            b2.Click += delegate
            {
                if (!UiCommon.ConfirmMsg("要恢復成 Windows 原廠的輸入法設定（微軟注音）嗎？")) return;
                UiCommon.InvokeUiAction(
                    UiCommon.MainForm,
                    _backend,
                    delegate { _backend.RestoreWindowsDefault(); },
                    "已恢復 Windows 預設。",
                    true,
                    _refreshAll);
            };
        }

        public void SetLoading()
        {
            _b1.Enabled = false;
            _info.Text = "讀取中…";
        }

        public void ApplyData(bool hasBackup, string savedAt)
        {
            _b1.Enabled = hasBackup;
            if (!hasBackup)
            {
                _info.Text = "還沒有修改過，不需要復原。";
            }
            else if (!string.IsNullOrEmpty(savedAt))
            {
                _info.Text = "備份時間：" + savedAt;
            }
            else
            {
                _info.Text = "已建立備份，可以復原。";
            }
        }

        /// <summary>從 backup.json 讀取 savedAt 欄位（純文字比對，避免額外相依）。</summary>
        public static string ReadBackupSavedAt(string dataDir)
        {
            if (string.IsNullOrEmpty(dataDir)) return "";
            string path = Path.Combine(dataDir, "backup.json");
            if (!File.Exists(path)) return "";
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                Match m = Regex.Match(raw, "\"savedAt\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : "";
            }
            catch
            {
                return "";
            }
        }
    }
}
