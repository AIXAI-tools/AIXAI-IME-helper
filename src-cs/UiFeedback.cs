// UiFeedback.cs — 「回報問題」視窗與「開發者的回覆」視窗
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace ImeHelper
{
    internal static class UiFeedback
    {
        private static readonly Dictionary<string, string> FeedbackErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "daily_limit", "今天的回報已經達到上限，請明天再試。" },
            { "busy", "回報服務忙碌中，請稍後再試。" },
            { "network", "連不上回報服務（可能是網路問題）。" }
        };

        private static readonly Dictionary<string, string> ReplyKinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "fixed", "已經修好了" },
            { "test", "請幫忙測試" },
            { "info", "需要你補充一些資訊" },
            { "wontfix", "這個問題沒辦法處理" }
        };

        public static void ShowFeedbackDialog(IImeBackend backend, Form owner, string refId)
        {
            using (Form f = NewFeedbackForm(backend, refId))
            {
                f.ShowDialog(owner != null ? owner : UiCommon.MainForm);
            }
        }

        public static Form NewFeedbackForm(IImeBackend backend, string refId)
        {
            Form f = UiCommon.NewForm("回報問題", 480, 470);
            UiCommon.AddLabel(f, "遇到什麼問題？（越詳細越好：做了什麼、看到什麼）", 14, 12, 450, 22);

            TextBox desc = new TextBox();
            desc.Multiline = true;
            desc.ScrollBars = ScrollBars.Vertical;
            desc.SetBounds(14, 36, 452, 140);
            f.Controls.Add(desc);

            UiCommon.AddLabel(f, "聯絡方式（選填：Email 或 LINE ID）", 14, 186, 450, 22,
                "只有開發者看得到，用來在需要時聯絡你。");

            TextBox contact = new TextBox();
            contact.SetBounds(14, 210, 452, 26);
            f.Controls.Add(contact);

            CheckBox cDiag = UiCommon.AddCheck(f, "附上輸入法狀況報告（不含個人資料）", 14, 248, 330,
                "包含 Windows 版本、裝了哪些輸入法、目前的切換清單與設定。不含使用者名稱、資料夾路徑。");
            cDiag.Checked = true;

            LinkLabel see = UiCommon.AddLink(f, "看內容", 350, 251, 80, "");
            see.LinkClicked += delegate
            {
                UiTabFix.ShowReportDialog(f, backend);
            };

            CheckBox cReply = UiCommon.AddCheck(f, "接收開發者的回覆（之後打開小幫手就看得到）", 14, 280, 450,
                "勾選後，小幫手每次打開會用這份回報的編號查詢有沒有回覆（只送編號，不送其他資料），最多查 90 天。");
            cReply.Checked = true;

            UiCommon.AddLabel(f, "回報會寄給開發者，並保存一份在開發者的 Google 帳號（不公開）。",
                14, 316, 452, 40, "", UiCommon.NewFont(9f), UiCommon.ColorGray);

            Label status = UiCommon.AddLabel(f, "", 14, 372, 300, 40, "", UiCommon.NewFont(9.5f), UiCommon.ColorGray);
            Button send = UiCommon.AddButton(f, "送出", 258, 420, 100, "", true);
            Button cancel = UiCommon.AddButton(f, "取消", 366, 420, 100, "");
            cancel.Click += delegate { f.Close(); };

            send.Click += delegate
            {
                string text = desc.Text.Trim();
                if (string.IsNullOrEmpty(text))
                {
                    UiCommon.ShowMsg("請先寫一下遇到什麼問題。", MessageBoxIcon.Warning, f);
                    return;
                }

                string contactText = contact.Text.Trim();
                bool includeDiag = cDiag.Checked;
                bool wantReply = cReply.Checked;
                string firstLine = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                string title = "使用者回報：" + firstLine.Substring(0, Math.Min(30, firstLine.Length));

                send.Enabled = false;
                status.Text = "送出中…（可能要等幾十秒）";

                UiCommon.RunBg<string>(f, delegate
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("## 說明\n").Append(text).Append("\n");
                    if (!string.IsNullOrEmpty(contactText))
                    {
                        sb.Append("\n## 聯絡方式\n").Append(contactText).Append("\n");
                    }
                    if (includeDiag)
                    {
                        string diag = (backend.GetDiagReport() ?? "").Replace("\r\n", "\n");
                        sb.Append("\n## 狀況報告\n```\n").Append(diag).Append("\n```\n");
                    }
                    else
                    {
                        sb.Append("\n版本：IME Helper ").Append(backend.AppVersion).Append("\n");
                    }
                    string body = sb.ToString();
                    try
                    {
                        backend.SendFeedback(title, body, wantReply, refId ?? "");
                        return body;
                    }
                    catch (Exception ex)
                    {
                        // 把 body 附在 Data 裡，失敗時複製到剪貼簿
                        ex.Data["FeedbackBody"] = body;
                        throw;
                    }
                }, delegate(string bodyResult, Exception err)
                {
                    if (err == null)
                    {
                        UiCommon.ShowMsg("已送出，謝謝你的回報！", MessageBoxIcon.Information, f);
                        f.Close();
                        return;
                    }

                    string code = err.Message ?? "network";
                    const string prefix = "送出回報失敗：";
                    if (code.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        code = code.Substring(prefix.Length);
                    }
                    string msg;
                    if (!FeedbackErrors.TryGetValue(code, out msg))
                    {
                        msg = code.Length > 0 ? "送出失敗（" + code + "）。" : "送出失敗（network）。";
                    }
                    string savedBody = err.Data["FeedbackBody"] as string;
                    if (!string.IsNullOrEmpty(savedBody))
                    {
                        try { Clipboard.SetText(title + "\r\n\r\n" + savedBody); } catch { }
                    }
                    try { backend.LogError("回報送出失敗：" + code); } catch { }
                    status.Text = "";
                    send.Enabled = true;
                    UiCommon.ShowMsg(msg + "\n\n回報內容已經複製到剪貼簿，也可以貼到 GitHub 的 Issues 頁面。", MessageBoxIcon.Warning, f);
                });
            };

            UiCommon.CompleteForm(f);
            return f;
        }

        public static void ShowRepliesDialog(IImeBackend backend, Form owner, List<ReplyItem> items)
        {
            if (items == null || items.Count == 0) return;

            StringBuilder sb = new StringBuilder();
            ReplyItem lastInfo = null;
            for (int i = 0; i < items.Count; i++)
            {
                ReplyItem r = items[i];
                string head;
                if (string.IsNullOrEmpty(r.Kind) || !ReplyKinds.TryGetValue(r.Kind, out head))
                {
                    head = "開發者回覆";
                }
                if (i > 0) sb.Append("\r\n");
                sb.Append("【").Append(head).Append("】你回報的「").Append(r.Title).Append("」\r\n");
                sb.Append(r.Text).Append("\r\n");
                if (string.Equals(r.Kind, "info", StringComparison.OrdinalIgnoreCase))
                {
                    lastInfo = r;
                }
            }

            using (Form f = UiCommon.NewForm("開發者的回覆", 480, 360))
            {
                TextBox box = new TextBox();
                box.Multiline = true;
                box.ReadOnly = true;
                box.ScrollBars = ScrollBars.Vertical;
                box.SetBounds(14, 14, 452, 280);
                box.Text = sb.ToString();
                f.Controls.Add(box);

                if (lastInfo != null)
                {
                    Button reply = UiCommon.AddButton(f, "回覆開發者", 250, 308, 110,
                        "補充資訊給開發者，會接在原本那份回報後面。");
                    string refId = lastInfo.ReportId;
                    reply.Click += delegate
                    {
                        f.Close();
                        ShowFeedbackDialog(backend, owner, refId);
                    };
                }

                Button close = UiCommon.AddButton(f, "知道了", 366, 308, 100, "", true);
                close.Click += delegate { f.Close(); };

                UiCommon.CompleteForm(f);
                f.ShowDialog(owner != null ? owner : UiCommon.MainForm);
            }
        }
    }
}
