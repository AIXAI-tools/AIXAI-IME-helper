// UiTabFix.cs — 第 2 分頁：修復 ＋ 輸入法狀況報告視窗
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ImeHelper
{
    internal sealed class UiTabFix
    {
        public TabPage Page { get; private set; }

        private readonly IImeBackend _backend;
        private readonly Action _refreshAll;

        public UiTabFix(IImeBackend backend, Action refreshAll)
        {
            _backend = backend;
            _refreshAll = refreshAll;

            TabPage p = UiCommon.NewPage("修復");
            Page = p;
            Font bold = UiCommon.NewFont(10.5f, true);

            UiCommon.AddLabel(p, "打不出中文、輸入法卡住、選字窗不見", 14, 14, 330, 24,
                "常見狀況：切不到中文、按了沒反應、選字窗不出現、工作列的「中／英」圖示不見。重新啟動輸入法服務通常就會好，不用重開機。",
                bold, null);
            Button b1 = UiCommon.AddButton(p, "重新啟動輸入法", 330, 10, 140,
                "重新啟動 Windows 的文字輸入服務（ctfmon）和選字窗。正在選字的字會消失，已經打好的字不受影響。");
            b1.Click += delegate
            {
                UiCommon.InvokeUiAction(
                    UiCommon.MainForm,
                    _backend,
                    delegate { _backend.RestartTextInput(); },
                    "已重新啟動輸入法，請再試試看能不能打字。",
                    true,
                    _refreshAll);
            };

            UiCommon.AddLabel(p, "登入畫面、新帳號也用這套輸入法", 14, 74, 330, 24,
                "把目前帳號的語言與輸入法設定，複製到 Windows 登入畫面（輸入密碼的地方）和之後新增的帳號。",
                bold, null);
            Button b2 = UiCommon.AddButton(p, "套用到登入畫面", 330, 70, 140,
                "需要系統管理員權限，會跳出確認視窗按「是」。這一項不能用「還原」復原：要改回來，先把設定改好再按一次。");
            b2.Click += delegate
            {
                if (!_backend.IsAdmin())
                {
                    if (!UiCommon.ConfirmMsg("要把目前帳號的輸入法設定套用到登入畫面和新帳號嗎？\n（需要系統管理員權限，會跳出確認視窗；這一項不能用「還原」復原。）"))
                    {
                        return;
                    }
                }
                UiCommon.InvokeUiAction(
                    UiCommon.MainForm,
                    _backend,
                    delegate { _backend.CopyToLoginScreen(); },
                    "已套用到登入畫面和新帳號。",
                    true,
                    _refreshAll,
                    delegate(Exception err)
                    {
                        if (err is OperationCanceledException
                            || string.Equals(err.Message, "CANCELED", StringComparison.OrdinalIgnoreCase))
                        {
                            UiCommon.ShowMsg("沒有套用（系統管理員確認視窗被取消了）。");
                        }
                        else if (err is NotSupportedException
                            || string.Equals(err.Message, "UNSUPPORTED", StringComparison.OrdinalIgnoreCase))
                        {
                            UiCommon.ShowMsg("這台電腦的 Windows 版本不支援這個功能，請到「設定 → 時間與語言 → 語言與地區 → 系統管理語言設定」手動複製。", MessageBoxIcon.Warning);
                        }
                        else
                        {
                            try { _backend.LogError(err.Message); } catch { }
                            UiCommon.ShowMsg("沒有完成：" + err.Message + "\n\n可以到「還原」分頁回到原本的樣子；也可以按左下角「回報問題」告訴開發者。", MessageBoxIcon.Error);
                        }
                    });
            };

            UiCommon.AddLabel(p, "輸入法狀況報告", 14, 134, 330, 24,
                "把這台電腦目前的輸入法設定整理成一份文字，方便問別人或回報問題。不含使用者名稱、資料夾路徑等個人資料。",
                bold, null);
            Button b3 = UiCommon.AddButton(p, "看報告", 330, 130, 140,
                "可以複製下來貼給幫你看電腦的人。");
            b3.Click += delegate
            {
                ShowReportDialog(UiCommon.MainForm, _backend);
            };

            UiCommon.AddLabel(p,
                "小提示：字變得很寬（全形）多半是不小心按到 Shift＋空白鍵，再按一次就會恢復；用微軟注音的人可到「微軟注音」分頁關掉這組鍵。",
                14, 196, 456, 60, "", UiCommon.NewFont(9.5f), UiCommon.ColorGray);
        }

        public static void ShowReportDialog(Form owner, IImeBackend backend)
        {
            Form f = UiCommon.NewForm("輸入法狀況報告", 520, 420);
            TextBox box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Font = new Font("Consolas", 9.5f);
            box.SetBounds(12, 12, 496, 348);
            box.Text = "讀取中…";
            f.Controls.Add(box);

            Button copy = UiCommon.AddButton(f, "複製", 300, 370, 100, "", true);
            copy.Enabled = false;
            copy.Click += delegate
            {
                if (!string.IsNullOrEmpty(box.Text))
                {
                    Clipboard.SetText(box.Text);
                    copy.Text = "已複製";
                }
            };

            Button close = UiCommon.AddButton(f, "關閉", 408, 370, 100, "");
            close.Click += delegate { f.Close(); };

            UiCommon.CompleteForm(f);
            f.Shown += delegate
            {
                UiCommon.RunBg<string>(f, delegate
                {
                    return backend.GetDiagReport();
                }, delegate(string text, Exception err)
                {
                    if (err != null)
                    {
                        box.Text = "讀取報告失敗：" + err.Message;
                    }
                    else
                    {
                        box.Text = text ?? "";
                        copy.Enabled = true;
                    }
                });
            };
            f.ShowDialog(owner != null ? owner : UiCommon.MainForm);
        }
    }
}
