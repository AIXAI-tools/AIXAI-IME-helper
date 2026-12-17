// BackendNet.cs — 連網：回報送出、查開發者回覆、檢查與下載更新、版本比較
// 對應 PowerShell 模組：src/net.ps1
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace ImeHelper
{
    public partial class Backend
    {
        internal const string FeedbackEndpoint = "https://script.google.com/macros/s/AKfycbwwgrA7unx2l2cNDO9h8YLX74Nu4OX1099WJAD-0OPEhAz8llSV1PS3YYESMXEXecRJ7Q/exec";
        internal const string FeedbackTool = "AIXAI-IME-helper";
        // 工具識別碼（公開在原始碼，用途是辨識與限流，不是機密）
        internal const string FeedbackPass = "aixai-ime-helper-feedback-1";

        internal static readonly string[] AllowedDownloadHosts = new string[]
        {
            "github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        private static bool IsAllowedDownloadHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            foreach (string h in AllowedDownloadHosts)
            {
                if (string.Equals(h, host, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // 對應 net.ps1: Invoke-HttpJson
        internal static Dictionary<string, object> InvokeHttpJson(string url, string jsonBody, int timeoutSec)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UserAgent;
            req.Timeout = timeoutSec * 1000;
            req.ReadWriteTimeout = timeoutSec * 1000;
            if (jsonBody != null)
            {
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                byte[] bytes = Encoding.UTF8.GetBytes(jsonBody);
                req.ContentLength = bytes.Length;
                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(bytes, 0, bytes.Length);
                }
            }
            else
            {
                req.Method = "GET";
            }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream respStream = resp.GetResponseStream())
            using (StreamReader reader = new StreamReader(respStream, Encoding.UTF8))
            {
                string raw = reader.ReadToEnd();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                return ser.Deserialize<Dictionary<string, object>>(raw);
            }
        }

        // 對應 net.ps1: Send-FeedbackNet
        internal static string SendFeedbackNet(string id, string title, string body, bool wantReply, string refId)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["pass"] = FeedbackPass;
            payload["tool"] = FeedbackTool;
            payload["id"] = id ?? "";
            payload["title"] = title ?? "";
            payload["body"] = body ?? "";
            payload["files"] = new object[0];
            payload["want_reply"] = wantReply;
            if (!string.IsNullOrEmpty(refId))
            {
                payload["ref"] = refId;
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(payload);

            for (int i = 0; i < 3; i++)
            {
                if (i > 0) Thread.Sleep(2000);
                Dictionary<string, object> res;
                try
                {
                    res = InvokeHttpJson(FeedbackEndpoint, json, 45);
                }
                catch (WebException ex)
                {
                    HttpWebResponse httpResp = ex.Response as HttpWebResponse;
                    if (httpResp != null)
                    {
                        int code = (int)httpResp.StatusCode;
                        if (code >= 400 && code < 500)
                        {
                            return "http_" + code;
                        }
                    }
                    continue;
                }
                catch
                {
                    continue;
                }

                object okVal = GetDictValue(res, "ok");
                if (okVal != null && Convert.ToBoolean(okVal))
                {
                    return "OK";
                }
                return Convert.ToString(GetDictValue(res, "error") ?? "unknown");
            }
            return "network";
        }

        // 對應 net.ps1: Get-RepliesNet
        internal static Dictionary<string, object> GetRepliesNet(List<string> ids)
        {
            if (ids == null || ids.Count == 0) return null;
            string url = string.Format("{0}?action=replies&tool={1}&ids={2}",
                FeedbackEndpoint, FeedbackTool, string.Join(",", ids.ToArray()));
            Dictionary<string, object> res = InvokeHttpJson(url, null, 15);
            object okVal = GetDictValue(res, "ok");
            if (okVal != null && Convert.ToBoolean(okVal))
            {
                return GetDictValue(res, "replies") as Dictionary<string, object>;
            }
            return null;
        }

        // 對應 net.ps1: Compare-Version
        public int CompareVersion(string a, string b)
        {
            int[] pa = ParseVersionParts(a);
            int[] pb = ParseVersionParts(b);
            for (int i = 0; i < 3; i++)
            {
                if (pa[i] > pb[i]) return 1;
                if (pa[i] < pb[i]) return -1;
            }
            return 0;
        }

        private static int[] ParseVersionParts(string v)
        {
            int[] parts = new int[3];
            if (string.IsNullOrEmpty(v)) return parts;
            string trimmed = v.TrimStart('v', 'V');
            string[] segs = trimmed.Split(new char[] { '.', '-' });
            for (int i = 0; i < 3 && i < segs.Length; i++)
            {
                string digits = Regex.Replace(segs[i], @"\D", "");
                int num;
                if (int.TryParse("0" + digits, out num))
                {
                    parts[i] = num;
                }
            }
            return parts;
        }

        // 對應 net.ps1: Get-LatestReleaseNet
        public ReleaseInfo GetLatestRelease()
        {
            // 僅在 IME_HELPER_DRYRUN=1 且指定 IME_HELPER_UPDATE_SRC 時啟用本機更新測試掛鉤
            if (DryRun)
            {
                string localSrc = Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_SRC");
                if (!string.IsNullOrEmpty(localSrc))
                {
                    ReleaseInfo localInfo = new ReleaseInfo();
                    string tag = Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_TAG");
                    localInfo.Tag = string.IsNullOrEmpty(tag) ? "v1.1.1" : tag;
                    localInfo.Page = "";
                    localInfo.Url = localSrc;
                    localInfo.Size = File.Exists(localSrc) ? new FileInfo(localSrc).Length : 0;
                    localInfo.Sha = (Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_SHA") ?? "").Trim().ToLowerInvariant();
                    return localInfo;
                }
            }

            string url = "https://api.github.com/repos/" + Repo + "/releases/latest";
            Dictionary<string, object> r = InvokeHttpJson(url, null, 10);

            List<Dictionary<string, object>> assets = ToDictList(GetDictValue(r, "assets"));
            Dictionary<string, object> asset = null;
            foreach (Dictionary<string, object> a in assets)
            {
                string name = Convert.ToString(GetDictValue(a, "name") ?? "");
                if (string.Equals(name, AssetName, StringComparison.OrdinalIgnoreCase))
                {
                    asset = a;
                    break;
                }
            }

            string sha = "";
            if (asset != null)
            {
                string digest = Convert.ToString(GetDictValue(asset, "digest") ?? "");
                if (!string.IsNullOrEmpty(digest))
                {
                    sha = Regex.Replace(digest, "^sha256:", "", RegexOptions.IgnoreCase);
                }
            }
            if (string.IsNullOrEmpty(sha))
            {
                string body = Convert.ToString(GetDictValue(r, "body") ?? "");
                Match m = Regex.Match(body, @"\b[0-9a-fA-F]{64}\b");
                if (m.Success) sha = m.Value;
            }

            ReleaseInfo info = new ReleaseInfo();
            info.Tag = Convert.ToString(GetDictValue(r, "tag_name") ?? "");
            info.Page = Convert.ToString(GetDictValue(r, "html_url") ?? "");
            if (asset != null)
            {
                info.Url = Convert.ToString(GetDictValue(asset, "browser_download_url") ?? "");
                object sizeObj = GetDictValue(asset, "size");
                if (sizeObj != null) info.Size = Convert.ToInt64(sizeObj);
            }
            info.Sha = sha.ToLowerInvariant();
            return info;
        }

        // 對應 net.ps1: Save-UpdateNet（支援正在執行中的 exe 改名換檔）
        public string SaveUpdate(ReleaseInfo info, string targetPath)
        {
            if (info == null || string.IsNullOrEmpty(info.Url) || string.IsNullOrEmpty(info.Sha))
            {
                return "這個版本沒有提供自動更新需要的檔案或指紋，請到下載頁手動更新。";
            }

            string localSrc = DryRun ? Environment.GetEnvironmentVariable("IME_HELPER_UPDATE_SRC") : null;
            bool useLocalTest = DryRun
                && !string.IsNullOrEmpty(localSrc)
                && string.Equals(info.Url, localSrc, StringComparison.OrdinalIgnoreCase);

            Uri uri = null;
            if (!useLocalTest)
            {
                if (!Uri.TryCreate(info.Url, UriKind.Absolute, out uri)
                    || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                    || !IsAllowedDownloadHost(uri.Host))
                {
                    return "下載網址不在 GitHub 範圍內，為了安全不更新。";
                }
            }

            string tmp = targetPath + ".new";
            try
            {
                if (useLocalTest)
                {
                    if (!File.Exists(localSrc))
                    {
                        return "下載失敗：找不到本機測試檔。";
                    }
                    File.Copy(localSrc, tmp, true);
                }
                else
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
                    req.UserAgent = UserAgent;
                    req.Timeout = 60000;
                    req.ReadWriteTimeout = 60000;
                    req.AllowAutoRedirect = true;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        Uri finalUri = resp.ResponseUri;
                        if (finalUri != null
                            && (!string.Equals(finalUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                                || !IsAllowedDownloadHost(finalUri.Host)))
                        {
                            return "下載被轉到不明網站，為了安全不更新。";
                        }

                        using (Stream respStream = resp.GetResponseStream())
                        using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            byte[] buf = new byte[81920];
                            int n;
                            while ((n = respStream.Read(buf, 0, buf.Length)) > 0)
                            {
                                fs.Write(buf, 0, n);
                            }
                        }
                    }
                }

                FileInfo fi = new FileInfo(tmp);
                if (info.Size > 0 && fi.Length != info.Size)
                {
                    return "下載的檔案大小不對，原程式沒有被改動。";
                }

                string actualSha = ComputeFileSha256(tmp);
                if (!string.Equals(actualSha, info.Sha, StringComparison.OrdinalIgnoreCase))
                {
                    return "下載檔案的指紋（SHA256）不符，原程式沒有被改動。";
                }

                ReplaceTargetFile(tmp, targetPath);
                return "OK";
            }
            catch (Exception ex)
            {
                return "下載失敗：" + ex.Message;
            }
            finally
            {
                try
                {
                    if (File.Exists(tmp)) File.Delete(tmp);
                }
                catch
                {
                    // 忽略暫存檔清理失敗
                }
            }
        }

        private static void ReplaceTargetFile(string newPath, string targetPath)
        {
            string oldPath = targetPath + ".old";
            if (File.Exists(oldPath))
            {
                try { File.Delete(oldPath); } catch { }
            }

            if (File.Exists(targetPath))
            {
                // Windows 允許把執行中的 exe 改名為 .old，再把新檔移到原位，下次啟動再刪 .old
                File.Move(targetPath, oldPath);
                try
                {
                    File.Move(newPath, targetPath);
                }
                catch
                {
                    try { File.Move(oldPath, targetPath); } catch { }
                    throw;
                }
                try { File.Delete(oldPath); } catch { }
            }
            else
            {
                File.Move(newPath, targetPath);
            }
        }

        private static string ComputeFileSha256(string filePath)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(filePath))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }
    }
}
