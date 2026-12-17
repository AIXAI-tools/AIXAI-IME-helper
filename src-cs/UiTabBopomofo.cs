// UiTabBopomofo.cs — 第 3 分頁：微軟注音
using System;
using System.Windows.Forms;

namespace ImeHelper
{
    internal sealed class UiTabBopomofo
    {
        public TabPage Page { get; private set; }

        private readonly IImeBackend _backend;
        private readonly Action _refreshAll;
        private readonly CheckBox _c1;
        private readonly CheckBox _c2;
        private readonly CheckBox _c3;
        private readonly Button _apply;

        public UiTabBopomofo(IImeBackend backend, Action refreshAll)
        {
            _backend = backend;
            _refreshAll = refreshAll;

            TabPage p = UiCommon.NewPage("微軟注音");
            Page = p;

            UiCommon.AddLabel(p, "這一頁只對「微軟注音」有效；沒有用微軟注音可以略過。",
                14, 12, 456, 22, "", UiCommon.NewFont(9.5f), UiCommon.ColorGray);

            _c1 = UiCommon.AddCheck(p, "一開始是英文模式（不勾＝一開始是中文）", 14, 44, 456,
                "打開新程式時，注音預設是中文還是英文。常見抱怨「每次都要先按 Shift 才能打中文」就是這個被勾起來了。");
            _c2 = UiCommon.AddCheck(p, "打出簡體字（不勾＝繁體字）", 14, 80, 456,
                "注音突然打出簡體字，通常是這個被打開了。取消勾選再按「套用」就會回到繁體。");
            _c3 = UiCommon.AddCheck(p, "可以用 Shift＋空白鍵 切換全形／半形", 14, 116, 456,
                "字突然變很寬（全形）就是不小心按到這組鍵。取消勾選之後就不會再誤按。");

            UiCommon.AddLabel(p, "按「套用」後會自動重新啟動輸入法，讓設定馬上生效。",
                14, 160, 456, 22, "", UiCommon.NewFont(9f), UiCommon.ColorGray);

            _apply = UiCommon.AddButton(p, "套用", 370, 270, 100, "第一次修改前會自動備份。", true);
            _apply.Click += delegate
            {
                BopomofoState s = new BopomofoState();
                s.EnglishDefault = _c1.Checked;
                s.Simplified = _c2.Checked;
                s.WidthHotkey = _c3.Checked;
                UiCommon.InvokeUiAction(
                    UiCommon.MainForm,
                    _backend,
                    delegate
                    {
                        _backend.SetBopomofo(s);
                        _backend.RestartTextInput();
                    },
                    "微軟注音設定已套用。",
                    false,
                    _refreshAll);
            };
        }

        public void SetLoading()
        {
            _c1.Enabled = false;
            _c2.Enabled = false;
            _c3.Enabled = false;
            _apply.Enabled = false;
        }

        public void ApplyData(BopomofoState s)
        {
            if (s != null)
            {
                _c1.Checked = s.EnglishDefault;
                _c2.Checked = s.Simplified;
                _c3.Checked = s.WidthHotkey;
            }
            _c1.Enabled = true;
            _c2.Enabled = true;
            _c3.Enabled = true;
            _apply.Enabled = true;
        }
    }
}
