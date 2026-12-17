// BackendBackup.cs — 第一次修改前備份全部相關設定；復原成備份、恢復 Windows 預設
// 對應 PowerShell 模組：src/backup.ps1
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ImeHelper
{
    public partial class Backend
    {
        private struct RegItemSpec
        {
            public string Key;
            public string Name;
            public RegItemSpec(string key, string name)
            {
                Key = key;
                Name = name;
            }
        }

        private static readonly RegItemSpec[] BackupRegItems = new RegItemSpec[]
        {
            new RegItemSpec(ImetcKey, "Default Input Mode"),
            new RegItemSpec(ImetcKey, "Enable Simplified Chinese Output"),
            new RegItemSpec(ImetcKey, "Enable Switch Character Width Hotkey"),
            new RegItemSpec(ToggleKey, "Hotkey"),
            new RegItemSpec(ToggleKey, "Language Hotkey"),
            new RegItemSpec(ToggleKey, "Layout Hotkey")
        };

        internal string BackupFilePath
        {
            get { return Path.Combine(DataDir, "backup.json"); }
        }

        // 對應 backup.ps1: Test-Backup
        public bool HasBackup()
        {
            return File.Exists(BackupFilePath);
        }

        // 對應 backup.ps1: Save-Backup
        public void SaveBackup()
        {
            if (HasBackup()) return;

            PerAppState bar = GetPerApp();
            IList all = GetWinUserLanguageListRaw();
            string ov = GetDefaultInputMethodOverrideTip();

            List<Dictionary<string, object>> languages = new List<Dictionary<string, object>>();
            foreach (object l in all)
            {
                Dictionary<string, object> langObj = new Dictionary<string, object>();
                langObj["tag"] = GetLanguageTag(l);
                IList<string> tips = GetInputMethodTips(l);
                List<string> tipCopy = new List<string>();
                foreach (string t in tips) tipCopy.Add(t);
                langObj["tips"] = tipCopy;
                languages.Add(langObj);
            }

            List<Dictionary<string, object>> regList = new List<Dictionary<string, object>>();
            foreach (RegItemSpec item in BackupRegItems)
            {
                Dictionary<string, object> r = new Dictionary<string, object>();
                r["key"] = item.Key;
                r["name"] = item.Name;
                r["value"] = GetRegRaw(item.Key, item.Name);
                regList.Add(r);
            }

            Dictionary<string, object> data = new Dictionary<string, object>();
            data["savedAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            data["version"] = AppVersion;
            data["override"] = ov ?? "";
            data["languages"] = languages;
            data["registry"] = regList;
            data["perApp"] = bar.PerApp;
            data["legacyBar"] = bar.LegacyBar;

            Directory.CreateDirectory(DataDir);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(data);
            File.WriteAllText(BackupFilePath, json, new UTF8Encoding(false));
        }

        // 對應 backup.ps1: Restore-RegItem
        internal void RestoreRegItem(string key, string name, object value)
        {
            if (value != null)
            {
                SetRegString(key, name, Convert.ToString(value));
                return;
            }
            DeleteRegValue(key, name);
        }

        // 對應 backup.ps1: Restore-Backup（內部回傳 'OK' 或 'NO_BACKUP'）
        internal string RestoreBackupInternal()
        {
            if (!HasBackup()) return "NO_BACKUP";

            string raw = File.ReadAllText(BackupFilePath, Encoding.UTF8);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> data = ser.Deserialize<Dictionary<string, object>>(raw);
            if (data == null) throw new InvalidOperationException("備份檔格式無法解析。");

            List<Dictionary<string, object>> langs = ToDictList(GetDictValue(data, "languages"));
            if (langs.Count > 0)
            {
                string firstTag = Convert.ToString(GetDictValue(langs[0], "tag") ?? "");
                IList list = NewWinUserLanguageListRaw(firstTag);
                for (int i = 1; i < langs.Count; i++)
                {
                    string tag = Convert.ToString(GetDictValue(langs[i], "tag") ?? "");
                    if (!string.IsNullOrEmpty(tag))
                    {
                        AddLanguageTagToList(list, tag);
                    }
                }

                foreach (Dictionary<string, object> l in langs)
                {
                    string tag = Convert.ToString(GetDictValue(l, "tag") ?? "");
                    List<string> tips = ToStringList(GetDictValue(l, "tips"));
                    if (tips.Count == 0) continue;

                    object entry = null;
                    foreach (object item in list)
                    {
                        if (string.Equals(GetLanguageTag(item), tag, StringComparison.OrdinalIgnoreCase))
                        {
                            entry = item;
                            break;
                        }
                    }
                    if (entry == null) continue;

                    IList<string> entryTips = GetInputMethodTips(entry);
                    entryTips.Clear();
                    foreach (string t in tips) entryTips.Add(t);
                }

                SaveLanguageList(list);
            }

            string ov = Convert.ToString(GetDictValue(data, "override") ?? "");
            SaveDefaultIme(ov);

            List<Dictionary<string, object>> regs = ToDictList(GetDictValue(data, "registry"));
            foreach (Dictionary<string, object> r in regs)
            {
                string k = Convert.ToString(GetDictValue(r, "key") ?? "");
                string n = Convert.ToString(GetDictValue(r, "name") ?? "");
                object v = GetDictValue(r, "value");
                if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(n))
                {
                    RestoreRegItem(k, n, v);
                }
            }

            PerAppState pa = new PerAppState();
            object perAppVal = GetDictValue(data, "perApp");
            object legacyBarVal = GetDictValue(data, "legacyBar");
            pa.PerApp = perAppVal != null && Convert.ToBoolean(perAppVal);
            pa.LegacyBar = legacyBarVal != null && Convert.ToBoolean(legacyBarVal);
            SetPerApp(pa);

            return "OK";
        }

        // 對應 Contract.cs: RestoreBackup
        public void RestoreBackup()
        {
            string res = RestoreBackupInternal();
            if (res == "NO_BACKUP")
            {
                throw new InvalidOperationException("找不到備份檔。");
            }
        }

        // 對應 backup.ps1: Restore-WindowsDefault
        public void RestoreWindowsDefault()
        {
            SaveBackup();
            IList list = GetWinUserLanguageListRaw();
            object zh = GetZhEntry(list);
            if (zh == null)
            {
                AddLanguageTagToList(list, ZhTag);
                zh = GetZhEntry(list);
            }
            IList<string> zhTips = GetInputMethodTips(zh);
            zhTips.Clear();
            zhTips.Add(BopomofoTip);
            SaveLanguageList(list);
            SaveDefaultIme("");

            BopomofoState b = new BopomofoState();
            b.EnglishDefault = false;
            b.Simplified = false;
            b.WidthHotkey = true;
            SetBopomofo(b);

            HotkeyState h = new HotkeyState();
            h.Language = "1";
            h.Layout = "2";
            SetHotkeys(h);

            PerAppState cur = GetPerApp();
            PerAppState next = new PerAppState();
            next.PerApp = false;
            next.LegacyBar = cur.LegacyBar;
            SetPerApp(next);
        }

        internal static object GetDictValue(Dictionary<string, object> dict, string key)
        {
            if (dict == null) return null;
            object v;
            return dict.TryGetValue(key, out v) ? v : null;
        }

        internal static List<Dictionary<string, object>> ToDictList(object raw)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (raw == null) return list;
            Dictionary<string, object> single = raw as Dictionary<string, object>;
            if (single != null)
            {
                list.Add(single);
                return list;
            }
            IEnumerable seq = raw as IEnumerable;
            if (seq != null)
            {
                foreach (object item in seq)
                {
                    Dictionary<string, object> d = item as Dictionary<string, object>;
                    if (d != null) list.Add(d);
                }
            }
            return list;
        }

        internal static List<string> ToStringList(object raw)
        {
            List<string> list = new List<string>();
            if (raw == null) return list;
            string s = raw as string;
            if (s != null)
            {
                if (s.Length > 0) list.Add(s);
                return list;
            }
            IEnumerable seq = raw as IEnumerable;
            if (seq != null)
            {
                foreach (object item in seq)
                {
                    if (item != null) list.Add(Convert.ToString(item));
                }
            }
            return list;
        }
    }
}
