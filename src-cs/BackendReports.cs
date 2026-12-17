// BackendReports.cs — 本機記錄送出過、要接收回覆的回報編號；整理開發者的新回覆
// 對應 PowerShell 模組：src/reports.ps1
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace ImeHelper
{
    public partial class Backend
    {
        // 對應 Contract.cs 的 ReplyItem 未公開 rid 欄位，保留對照以相容 v1.0.x reports.json 的 seen 陣列
        private readonly Dictionary<ReplyItem, string> _replyRidByRef = new Dictionary<ReplyItem, string>();
        private readonly Dictionary<string, string> _replyRidByKey = new Dictionary<string, string>();

        internal string ReportsFilePath
        {
            get { return Path.Combine(DataDir, "reports.json"); }
        }

        // 對應 reports.ps1: New-ReportId
        internal static string NewReportId()
        {
            byte[] b = new byte[12];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(b);
            }
            StringBuilder sb = new StringBuilder(24);
            for (int i = 0; i < b.Length; i++)
            {
                sb.Append(b[i].ToString("x2"));
            }
            return sb.ToString();
        }

        // 對應 reports.ps1: Get-ReportRecords
        internal List<Dictionary<string, object>> GetReportRecords()
        {
            List<Dictionary<string, object>> valid = new List<Dictionary<string, object>>();
            if (!File.Exists(ReportsFilePath)) return valid;

            string raw = File.ReadAllText(ReportsFilePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(raw)) return valid;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            object parsed = ser.DeserializeObject(raw);
            List<Dictionary<string, object>> all = ToDictList(parsed);

            // 回覆最多保留 90 天，超過就不再查
            DateTime limit = DateTime.Now.AddDays(-90);
            foreach (Dictionary<string, object> r in all)
            {
                string atStr = Convert.ToString(GetDictValue(r, "at") ?? "");
                DateTime at;
                if (DateTime.TryParse(atStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out at)
                    || DateTime.TryParse(atStr, out at))
                {
                    if (at > limit)
                    {
                        valid.Add(r);
                    }
                }
            }
            return valid;
        }

        // 對應 reports.ps1: Save-ReportRecords
        internal void SaveReportRecords(List<Dictionary<string, object>> records)
        {
            Directory.CreateDirectory(DataDir);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(records ?? new List<Dictionary<string, object>>());
            File.WriteAllText(ReportsFilePath, json, new UTF8Encoding(false));
        }

        // 對應 reports.ps1: Add-ReportRecord
        internal void AddReportRecord(string id, string title)
        {
            List<Dictionary<string, object>> records = GetReportRecords();
            Dictionary<string, object> entry = new Dictionary<string, object>();
            entry["id"] = id ?? "";
            entry["title"] = title ?? "";
            entry["at"] = DateTime.Now.ToString("s");
            entry["seen"] = new List<string>();
            records.Add(entry);

            if (records.Count > 20)
            {
                records = records.GetRange(records.Count - 20, 20);
            }
            SaveReportRecords(records);
        }

        // 對應 reports.ps1: Get-ReportIds
        internal List<string> GetReportIds()
        {
            List<string> ids = new List<string>();
            foreach (Dictionary<string, object> r in GetReportRecords())
            {
                string id = Convert.ToString(GetDictValue(r, "id") ?? "");
                if (!string.IsNullOrEmpty(id)) ids.Add(id);
            }
            return ids;
        }

        private static string BuildReplyKey(string reportId, string kind, string at, string text)
        {
            return (reportId ?? "") + "\0" + (kind ?? "") + "\0" + (at ?? "") + "\0" + (text ?? "");
        }

        // 對應 reports.ps1: Get-NewReplies（從收件端回傳的 replies 篩出未讀）
        internal List<ReplyItem> FilterNewReplies(Dictionary<string, object> replies)
        {
            List<ReplyItem> output = new List<ReplyItem>();
            if (replies == null) return output;

            foreach (Dictionary<string, object> r in GetReportRecords())
            {
                string id = Convert.ToString(GetDictValue(r, "id") ?? "");
                if (string.IsNullOrEmpty(id)) continue;

                object listObj = GetDictValue(replies, id);
                if (listObj == null) continue;

                List<string> seen = ToStringList(GetDictValue(r, "seen"));
                List<Dictionary<string, object>> replyList = ToDictList(listObj);
                string title = Convert.ToString(GetDictValue(r, "title") ?? "");

                foreach (Dictionary<string, object> x in replyList)
                {
                    string rid = Convert.ToString(GetDictValue(x, "rid") ?? "");
                    if (!string.IsNullOrEmpty(rid) && ContainsIgnoreCase(seen, rid))
                    {
                        continue;
                    }

                    ReplyItem item = new ReplyItem();
                    item.ReportId = id;
                    item.Title = title;
                    item.Kind = Convert.ToString(GetDictValue(x, "kind") ?? "");
                    item.Text = Convert.ToString(GetDictValue(x, "text") ?? "");
                    string created = Convert.ToString(GetDictValue(x, "created") ?? "");
                    if (string.IsNullOrEmpty(created))
                    {
                        created = Convert.ToString(GetDictValue(x, "version") ?? "");
                    }
                    item.At = created;

                    if (!string.IsNullOrEmpty(rid))
                    {
                        _replyRidByRef[item] = rid;
                        _replyRidByKey[BuildReplyKey(item.ReportId, item.Kind, item.At, item.Text)] = rid;
                    }
                    output.Add(item);
                }
            }
            return output;
        }

        // 對應 Contract.cs: SendFeedback
        public string SendFeedback(string title, string body, bool wantReply, string refId)
        {
            string id = NewReportId();
            string res = SendFeedbackNet(id, title, body, wantReply, refId);
            if (!string.Equals(res, "OK", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("送出回報失敗：" + res);
            }
            if (wantReply)
            {
                AddReportRecord(id, title);
            }
            return id;
        }

        // 對應 Contract.cs: GetNewReplies
        public List<ReplyItem> GetNewReplies()
        {
            List<string> ids = GetReportIds();
            if (ids.Count == 0) return new List<ReplyItem>();
            Dictionary<string, object> replies = GetRepliesNet(ids);
            return FilterNewReplies(replies);
        }

        // 對應 reports.ps1: Set-RepliesSeen
        public void MarkRepliesSeen(List<ReplyItem> items)
        {
            if (items == null || items.Count == 0) return;
            List<Dictionary<string, object>> records = GetReportRecords();
            foreach (Dictionary<string, object> r in records)
            {
                string id = Convert.ToString(GetDictValue(r, "id") ?? "");
                List<string> seen = ToStringList(GetDictValue(r, "seen"));
                bool changed = false;

                foreach (ReplyItem item in items)
                {
                    if (!string.Equals(item.ReportId, id, StringComparison.OrdinalIgnoreCase)) continue;
                    string rid;
                    if (!_replyRidByRef.TryGetValue(item, out rid))
                    {
                        string key = BuildReplyKey(item.ReportId, item.Kind, item.At, item.Text);
                        if (!_replyRidByKey.TryGetValue(key, out rid))
                        {
                            rid = item.At;
                        }
                    }
                    if (!string.IsNullOrEmpty(rid) && !ContainsIgnoreCase(seen, rid))
                    {
                        seen.Add(rid);
                        changed = true;
                    }
                }

                if (changed)
                {
                    r["seen"] = seen;
                }
            }
            SaveReportRecords(records);
        }
    }
}
