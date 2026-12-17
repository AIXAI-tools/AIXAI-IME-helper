// BackendSettings.cs — 微軟注音選項、切換快捷鍵、每個程式各自記住輸入法
// 對應 PowerShell 模組：src/settings.ps1
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Management.Automation;

namespace ImeHelper
{
    public partial class Backend
    {
        internal const string ImetcKey = @"Software\Microsoft\IME\15.0\IMETC";
        internal const string ToggleKey = @"Keyboard Layout\Toggle";

        internal static readonly Dictionary<string, string> HotkeyChoices = new Dictionary<string, string>
        {
            { "1", "Alt + Shift" },
            { "2", "Ctrl + Shift" },
            { "3", "不使用" }
        };

        // 對應 settings.ps1: ConvertTo-ImeFlag
        internal static string ConvertToImeFlag(bool on)
        {
            return on ? "0x00000001" : "0x00000000";
        }

        // 對應 settings.ps1: Test-ImeFlag
        internal static bool TestImeFlag(string v)
        {
            if (string.IsNullOrEmpty(v)) return false;
            string hex = v.Trim();
            if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                hex = hex.Substring(2);
            }
            int parsed;
            if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out parsed))
            {
                return parsed != 0;
            }
            return false;
        }

        // 對應 settings.ps1: Get-BopomofoState
        public BopomofoState GetBopomofo()
        {
            BopomofoState st = new BopomofoState();
            st.EnglishDefault = TestImeFlag(GetRegString(ImetcKey, "Default Input Mode", "0x00000000"));
            st.Simplified = TestImeFlag(GetRegString(ImetcKey, "Enable Simplified Chinese Output", "0x00000000"));
            st.WidthHotkey = TestImeFlag(GetRegString(ImetcKey, "Enable Switch Character Width Hotkey", "0x00000001"));
            return st;
        }

        // 對應 settings.ps1: Set-BopomofoState
        public void SetBopomofo(BopomofoState s)
        {
            if (s == null) throw new ArgumentNullException("s");
            SetRegString(ImetcKey, "Default Input Mode", ConvertToImeFlag(s.EnglishDefault));
            SetRegString(ImetcKey, "Enable Simplified Chinese Output", ConvertToImeFlag(s.Simplified));
            SetRegString(ImetcKey, "Enable Switch Character Width Hotkey", ConvertToImeFlag(s.WidthHotkey));
        }

        // 對應 settings.ps1: Get-HotkeyState
        public HotkeyState GetHotkeys()
        {
            HotkeyState st = new HotkeyState();
            st.Language = GetRegString(ToggleKey, "Language Hotkey", "1");
            st.Layout = GetRegString(ToggleKey, "Layout Hotkey", "2");
            return st;
        }

        // 對應 settings.ps1: Set-HotkeyState
        public void SetHotkeys(HotkeyState s)
        {
            if (s == null) throw new ArgumentNullException("s");
            string lang = s.Language ?? "1";
            string layout = s.Layout ?? "2";
            if (lang != "3" && lang == layout)
            {
                throw new InvalidOperationException("「切換語言」和「切換輸入法」不能用同一組按鍵。");
            }
            SetRegString(ToggleKey, "Language Hotkey", lang);
            SetRegString(ToggleKey, "Hotkey", lang);
            SetRegString(ToggleKey, "Layout Hotkey", layout);
            if (DryRun)
            {
                WriteDry("通知系統重新讀取切換鍵");
                return;
            }
            // SPI_SETLANGTOGGLE：叫系統重新讀切換鍵設定，不用登出
            NativeMethods.SystemParametersInfo(0x5B, 0, IntPtr.Zero, 2);
        }

        // 對應 settings.ps1: Get-PerAppState
        public PerAppState GetPerApp()
        {
            PerAppState st = new PerAppState();
            Collection<PSObject> res = InvokeCmdlet("Get-WinLanguageBarOption", null);
            if (res != null && res.Count > 0 && res[0] != null)
            {
                PSPropertyInfo pSwitch = res[0].Properties["IsLegacySwitchingMode"];
                PSPropertyInfo pBar = res[0].Properties["IsLegacyLanguageBar"];
                if (pSwitch != null && pSwitch.Value != null) st.PerApp = Convert.ToBoolean(pSwitch.Value);
                if (pBar != null && pBar.Value != null) st.LegacyBar = Convert.ToBoolean(pBar.Value);
            }
            return st;
        }

        // 對應 settings.ps1: Set-PerAppState
        public void SetPerApp(PerAppState s)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (DryRun)
            {
                WriteDry(string.Format("每個程式各自記住={0}、桌面語言列={1}", s.PerApp, s.LegacyBar));
                return;
            }
            Dictionary<string, object> p = new Dictionary<string, object>();
            p["UseLegacySwitchMode"] = new SwitchParameter(s.PerApp);
            p["UseLegacyLanguageBar"] = new SwitchParameter(s.LegacyBar);
            InvokeCmdlet("Set-WinLanguageBarOption", p);
        }
    }
}
