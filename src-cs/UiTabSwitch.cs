// UiTabSwitch.cs — 第 4 分頁：切換方式
using System;
using System.Windows.Forms;

namespace ImeHelper
{
    internal sealed class UiTabSwitch
    {
        public TabPage Page { get; private set; }

        private static readonly string[] HotkeyKeys = new string[] { "1", "2", "3" };
        private static readonly string[] HotkeyLabels = new string[] { "Alt + Shift", "Ctrl + Shift", "不使用" };

        private readonly IImeBackend _backend;
        private readonly Action _refreshAll;
        private readonly ComboBox _cLang;
        private readonly ComboBox _cLayout;
        private readonly CheckBox _cPer;
        private readonly Button _apply;

        public UiTabSwitch(IImeBackend backend, Action refreshAll)
        {
            _backend = backend;
            _refreshAll = refreshAll;

            TabPage p = UiCommon.NewPage("切換方式");
            Page = p;

            UiCommon.AddLabel(p, "切換語言（例：中文 ↔ 英文鍵盤）", 14, 16, 280, 24,
                "電腦裝了不只一種語言時（例如中文和英文），用這組鍵切換語言。");
            _cLang = CreateCombo(p, 13);

            UiCommon.AddLabel(p, "切換輸入法（例：嘸蝦米 ↔ 注音）", 14, 56, 280, 24,
                "同一個語言裡裝了好幾個輸入法時，用這組鍵切換。");
            _cLayout = CreateCombo(p, 53);

            UiCommon.AddLabel(p, "Windows 鍵＋空白鍵 永遠可以切換，不受上面設定影響。",
                14, 92, 456, 22, "", UiCommon.NewFont(9f), UiCommon.ColorGray);

            _cPer = UiCommon.AddCheck(p, "每個程式各自記住輸入法", 14, 130, 456,
                "打開後：在 LINE 切成中文、在瀏覽器切成英文，兩邊會各自記住，切回來不用重選。關閉（Windows 預設）＝所有程式共用同一個輸入法。");

            _apply = UiCommon.AddButton(p, "套用", 370, 270, 100, "第一次修改前會自動備份。", true);
            _apply.Click += delegate
            {
                int iLang = _cLang.SelectedIndex >= 0 ? _cLang.SelectedIndex : 2;
                int iLayout = _cLayout.SelectedIndex >= 0 ? _cLayout.SelectedIndex : 2;
                string lang = HotkeyKeys[iLang];
                string layout = HotkeyKeys[iLayout];
                bool perApp = _cPer.Checked;

                UiCommon.InvokeUiAction(
                    UiCommon.MainForm,
                    _backend,
                    delegate
                    {
                        HotkeyState hs = new HotkeyState();
                        hs.Language = lang;
                        hs.Layout = layout;
                        _backend.SetHotkeys(hs);

                        PerAppState cur = _backend.GetPerApp();
                        PerAppState next = new PerAppState();
                        next.PerApp = perApp;
                        next.LegacyBar = cur != null && cur.LegacyBar;
                        _backend.SetPerApp(next);
                    },
                    "切換方式已套用。",
                    false,
                    _refreshAll);
            };
        }

        private static ComboBox CreateCombo(Control parent, int y)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.SetBounds(300, y, 170, 26);
            foreach (string label in HotkeyLabels) c.Items.Add(label);
            parent.Controls.Add(c);
            return c;
        }

        public void SetLoading()
        {
            _cLang.Enabled = false;
            _cLayout.Enabled = false;
            _cPer.Enabled = false;
            _apply.Enabled = false;
        }

        public void ApplyData(HotkeyState h, PerAppState p)
        {
            if (h != null)
            {
                int idxLang = Array.IndexOf(HotkeyKeys, h.Language);
                _cLang.SelectedIndex = idxLang >= 0 ? idxLang : 2;
                int idxLayout = Array.IndexOf(HotkeyKeys, h.Layout);
                _cLayout.SelectedIndex = idxLayout >= 0 ? idxLayout : 2;
            }
            if (p != null)
            {
                _cPer.Checked = p.PerApp;
            }
            _cLang.Enabled = true;
            _cLayout.Enabled = true;
            _cPer.Enabled = true;
            _apply.Enabled = true;
        }
    }
}
