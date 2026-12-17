// BackendLanguage.cs — 繁中輸入法清單與內嵌 PowerShell Runspace（語言清單、預設輸入法、顯示語言）
// 對應 PowerShell 模組：src/imelist.ps1
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Management.Automation;
using System.Management.Automation.Runspaces;
using System.Threading;
using Microsoft.Win32;

namespace ImeHelper
{
    public partial class Backend
    {
        private static readonly object _runspaceLock = new object();
        private static Runspace _sharedRunspace;
        private static bool _warmUpStarted;

        // 測試用覆寫（對應 tests/unit.ps1 暫時覆寫 Get-WinUserLanguageList）
        internal Func<IList> LanguageListOverride = null;

        // 公開暖機方法：在背景執行緒建立共用 PowerShell Runspace
        public static void WarmUp()
        {
            lock (_runspaceLock)
            {
                if (_warmUpStarted) return;
                _warmUpStarted = true;
            }
            Thread t = new Thread(delegate()
            {
                try
                {
                    GetOrCreateRunspace();
                }
                catch
                {
                    // 背景暖機失敗留待正式呼叫時再處理
                }
            });
            t.IsBackground = true;
            t.Name = "ImeHelper-PsWarmUp";
            t.Start();
        }

        private static Runspace GetOrCreateRunspace()
        {
            lock (_runspaceLock)
            {
                if (_sharedRunspace == null || _sharedRunspace.RunspaceStateInfo.State != RunspaceState.Opened)
                {
                    if (_sharedRunspace != null)
                    {
                        try { _sharedRunspace.Dispose(); } catch { }
                    }
                    Runspace rs = RunspaceFactory.CreateRunspace();
                    rs.Open();
                    _sharedRunspace = rs;
                }
                return _sharedRunspace;
            }
        }

        // 以強型別參數執行 PowerShell cmdlet，不從使用者輸入組字串
        internal static Collection<PSObject> InvokeCmdlet(string commandName, IDictionary<string, object> parameters)
        {
            lock (_runspaceLock)
            {
                Runspace rs = GetOrCreateRunspace();
                using (PowerShell ps = PowerShell.Create())
                {
                    ps.Runspace = rs;
                    ps.AddCommand(commandName);
                    if (parameters != null)
                    {
                        foreach (KeyValuePair<string, object> kv in parameters)
                        {
                            if (kv.Value == SwitchMarker.Instance)
                            {
                                ps.AddParameter(kv.Key);
                            }
                            else
                            {
                                ps.AddParameter(kv.Key, kv.Value);
                            }
                        }
                    }
                    Collection<PSObject> result = ps.Invoke();
                    if (ps.HadErrors && ps.Streams.Error.Count > 0)
                    {
                        ErrorRecord err = ps.Streams.Error[0];
                        if (err.Exception != null) throw err.Exception;
                        throw new InvalidOperationException(err.ToString());
                    }
                    return result;
                }
            }
        }

        internal sealed class SwitchMarker
        {
            public static readonly SwitchMarker Instance = new SwitchMarker();
            private SwitchMarker() { }
        }

        // 對應 imelist.ps1: Get-InstalledImes
        public List<ImeItem> GetInstalledImes()
        {
            List<ImeItem> result = new List<ImeItem>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (RegistryKey tipRoot = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\CTF\TIP", false))
            {
                if (tipRoot == null) return result;
                foreach (string tipName in tipRoot.GetSubKeyNames())
                {
                    string langSub = tipName + @"\LanguageProfile\0x00000404";
                    using (RegistryKey langKey = tipRoot.OpenSubKey(langSub, false))
                    {
                        if (langKey == null) continue;
                        foreach (string profName in langKey.GetSubKeyNames())
                        {
                            using (RegistryKey profKey = langKey.OpenSubKey(profName, false))
                            {
                                if (profKey == null) continue;
                                string id = string.Format("0404:{0}{1}", tipName, profName).ToUpperInvariant();
                                if (seen.Contains(id)) continue;
                                seen.Add(id);

                                string displayDesc = Convert.ToString(profKey.GetValue("Display Description", null));
                                string name = ResolveIndirectString(displayDesc);
                                if (string.IsNullOrEmpty(name))
                                {
                                    name = Convert.ToString(profKey.GetValue("Description", null));
                                }
                                if (string.IsNullOrEmpty(name))
                                {
                                    name = id;
                                }
                                ImeItem item = new ImeItem();
                                item.Tip = id;
                                item.Name = name;
                                result.Add(item);
                            }
                        }
                    }
                }
            }
            return result;
        }

        // 對應 imelist.ps1: Test-SimplifiedTag
        internal static bool TestSimplifiedTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            return tag.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)
                || tag.Equals("zh-CN", StringComparison.OrdinalIgnoreCase)
                || tag.Equals("zh-SG", StringComparison.OrdinalIgnoreCase);
        }

        // 對應 imelist.ps1: Get-SimplifiedZhEntries
        internal static List<object> GetSimplifiedZhEntries(IEnumerable list)
        {
            List<object> found = new List<object>();
            if (list == null) return found;
            foreach (object entry in list)
            {
                string tag = GetLanguageTag(entry);
                if (TestSimplifiedTag(tag))
                {
                    found.Add(entry);
                }
            }
            return found;
        }

        // 對應 imelist.ps1: Get-ZhEntry
        internal static object GetZhEntry(IEnumerable list)
        {
            if (list == null) return null;
            foreach (object entry in list)
            {
                string tag = GetLanguageTag(entry);
                if (string.Equals(tag, ZhTag, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
            return null;
        }

        // 對應 imelist.ps1: Test-SimplifiedIsDisplayLanguage
        internal bool TestSimplifiedIsDisplayLanguage()
        {
            List<string> candidates = new List<string>();
            string testUiLang = Environment.GetEnvironmentVariable("IME_HELPER_TEST_UI_LANG");
            if (!string.IsNullOrEmpty(testUiLang))
            {
                candidates.Add(testUiLang);
            }
            else
            {
                try
                {
                    Collection<PSObject> ov = InvokeCmdlet("Get-WinUILanguageOverride", null);
                    if (ov != null && ov.Count > 0 && ov[0] != null)
                    {
                        object baseObj = ov[0].BaseObject;
                        CultureInfo ci = baseObj as CultureInfo;
                        if (ci != null)
                        {
                            candidates.Add(ci.Name);
                        }
                        else if (ov[0].Properties["Name"] != null && ov[0].Properties["Name"].Value != null)
                        {
                            candidates.Add(Convert.ToString(ov[0].Properties["Name"].Value));
                        }
                    }
                }
                catch
                {
                    // 無覆寫或讀取失敗時略過
                }
                candidates.Add(CultureInfo.CurrentUICulture.Name);
            }

            foreach (string c in candidates)
            {
                if (TestSimplifiedTag(c)) return true;
            }
            return false;
        }

        internal static string GetLanguageTag(object entry)
        {
            if (entry == null) return "";
            PSObject pso = entry as PSObject;
            if (pso != null) entry = pso.BaseObject;
            if (entry == null) return "";
            var prop = entry.GetType().GetProperty("LanguageTag");
            if (prop == null) return "";
            object val = prop.GetValue(entry, null);
            return val == null ? "" : Convert.ToString(val);
        }

        internal static IList<string> GetInputMethodTips(object entry)
        {
            if (entry == null) return new List<string>();
            PSObject pso = entry as PSObject;
            if (pso != null) entry = pso.BaseObject;
            if (entry == null) return new List<string>();
            var prop = entry.GetType().GetProperty("InputMethodTips");
            if (prop == null) return new List<string>();
            IList<string> tips = prop.GetValue(entry, null) as IList<string>;
            if (tips != null) return tips;
            IEnumerable raw = prop.GetValue(entry, null) as IEnumerable;
            List<string> copy = new List<string>();
            if (raw != null)
            {
                foreach (object o in raw)
                {
                    if (o != null) copy.Add(Convert.ToString(o));
                }
            }
            return copy;
        }

        internal static void AddLanguageTagToList(IList list, string tag)
        {
            Type listType = list.GetType();
            if (listType.IsGenericType)
            {
                Type elemType = listType.GetGenericArguments()[0];
                object instance = Activator.CreateInstance(elemType, new object[] { tag });
                list.Add(instance);
                return;
            }
            list.Add(tag);
        }

        internal static IList UnwrapLanguageList(Collection<PSObject> results)
        {
            if (results == null || results.Count == 0) return new ArrayList();
            if (results.Count == 1 && results[0] != null && results[0].BaseObject is IList)
            {
                return (IList)results[0].BaseObject;
            }
            object first = results[0] != null ? results[0].BaseObject : null;
            if (first != null)
            {
                Type listType = typeof(List<>).MakeGenericType(first.GetType());
                IList typed = (IList)Activator.CreateInstance(listType);
                foreach (PSObject r in results)
                {
                    if (r != null && r.BaseObject != null) typed.Add(r.BaseObject);
                }
                return typed;
            }
            return new ArrayList();
        }

        internal IList GetWinUserLanguageListRaw()
        {
            if (LanguageListOverride != null)
            {
                return LanguageListOverride();
            }
            Collection<PSObject> res = InvokeCmdlet("Get-WinUserLanguageList", null);
            return UnwrapLanguageList(res);
        }

        internal static IList NewWinUserLanguageListRaw(string firstTag)
        {
            Dictionary<string, object> p = new Dictionary<string, object>();
            p["Language"] = firstTag;
            Collection<PSObject> res = InvokeCmdlet("New-WinUserLanguageList", p);
            return UnwrapLanguageList(res);
        }

        internal string GetDefaultInputMethodOverrideTip()
        {
            Collection<PSObject> res = InvokeCmdlet("Get-WinDefaultInputMethodOverride", null);
            if (res == null || res.Count == 0 || res[0] == null) return "";
            PSPropertyInfo prop = res[0].Properties["InputMethodTip"];
            if (prop == null || prop.Value == null) return "";
            return Convert.ToString(prop.Value) ?? "";
        }

        // 對應 imelist.ps1: Get-ImeListState
        public ImeListState GetImeListState()
        {
            IList list = GetWinUserLanguageListRaw();
            object zh = GetZhEntry(list);
            ImeListState state = new ImeListState();
            if (zh != null)
            {
                foreach (string t in GetInputMethodTips(zh))
                {
                    if (!string.IsNullOrEmpty(t))
                    {
                        state.Tips.Add(t.ToUpperInvariant());
                    }
                }
            }
            string ov = GetDefaultInputMethodOverrideTip();
            state.DefaultTip = string.IsNullOrEmpty(ov) ? "" : ov.ToUpperInvariant();
            foreach (object s in GetSimplifiedZhEntries(list))
            {
                state.SimplifiedTags.Add(GetLanguageTag(s));
            }
            state.SimplifiedIsDisplayLanguage = TestSimplifiedIsDisplayLanguage();
            return state;
        }

        // 對應 imelist.ps1: Save-LanguageList
        internal void SaveLanguageList(IList list)
        {
            if (DryRun)
            {
                foreach (object l in list)
                {
                    string tag = GetLanguageTag(l);
                    IList<string> tips = GetInputMethodTips(l);
                    string joined = string.Join(", ", ToStringArray(tips));
                    WriteDry(string.Format("語言清單 {0}: {1}", tag, joined));
                }
                return;
            }
            Dictionary<string, object> p = new Dictionary<string, object>();
            p["LanguageList"] = list;
            p["Force"] = SwitchMarker.Instance;
            InvokeCmdlet("Set-WinUserLanguageList", p);
        }

        // 對應 imelist.ps1: Save-DefaultIme
        internal void SaveDefaultIme(string tip)
        {
            if (DryRun)
            {
                string label = string.IsNullOrEmpty(tip) ? "(清除)" : tip;
                WriteDry("預設輸入法 => " + label);
                return;
            }
            if (!string.IsNullOrEmpty(tip))
            {
                Dictionary<string, object> p = new Dictionary<string, object>();
                p["InputTip"] = tip;
                InvokeCmdlet("Set-WinDefaultInputMethodOverride", p);
            }
            else
            {
                InvokeCmdlet("Set-WinDefaultInputMethodOverride", null);
            }
        }

        // 對應 imelist.ps1: Set-ImeList
        public void SetImeList(List<string> tips, string defaultTip, bool removeSimplified)
        {
            if (tips == null || tips.Count == 0)
            {
                throw new InvalidOperationException("至少要留一個輸入法。");
            }
            if (!string.IsNullOrEmpty(defaultTip) && !ContainsIgnoreCase(tips, defaultTip))
            {
                throw new InvalidOperationException("預設輸入法必須在保留清單裡。");
            }
            if (removeSimplified && TestSimplifiedIsDisplayLanguage())
            {
                throw new InvalidOperationException("Windows 介面是簡體中文，不能移除簡體中文語言；請先把顯示語言改成繁體中文。");
            }

            List<string> ordered = new List<string>();
            if (!string.IsNullOrEmpty(defaultTip))
            {
                ordered.Add(defaultTip);
            }
            foreach (string t in tips)
            {
                if (!string.Equals(t, defaultTip, StringComparison.OrdinalIgnoreCase))
                {
                    ordered.Add(t);
                }
            }

            IList list = GetWinUserLanguageListRaw();
            if (removeSimplified)
            {
                foreach (object s in GetSimplifiedZhEntries(list))
                {
                    list.Remove(s);
                }
            }

            object zh = GetZhEntry(list);
            if (zh == null)
            {
                AddLanguageTagToList(list, ZhTag);
                zh = GetZhEntry(list);
            }

            IList<string> zhTips = GetInputMethodTips(zh);
            zhTips.Clear();
            foreach (string t in ordered)
            {
                zhTips.Add(t);
            }

            SaveLanguageList(list);
            SaveDefaultIme(defaultTip ?? "");
        }

        internal static bool ContainsIgnoreCase(IList<string> list, string target)
        {
            foreach (string s in list)
            {
                if (string.Equals(s, target, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string[] ToStringArray(IList<string> items)
        {
            if (items == null) return new string[0];
            string[] arr = new string[items.Count];
            for (int i = 0; i < items.Count; i++) arr[i] = items[i];
            return arr;
        }
    }
}
