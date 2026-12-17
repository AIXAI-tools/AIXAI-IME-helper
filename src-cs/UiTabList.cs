// UiTabList.cs — 第 1 分頁：輸入法清單
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ImeHelper
{
    internal sealed class UiTabList
    {
        public TabPage Page { get; private set; }

        private readonly IImeBackend _backend;
        private readonly Action _refreshAll;
        private readonly CheckedListBox _list;
        private readonly ComboBox _combo;
        private readonly CheckBox _rmSimp;
        private readonly Button _apply;
        private bool _isLoading;

        public UiTabList(IImeBackend backend, Action refreshAll)
        {
            _backend = backend;
            _refreshAll = refreshAll;

            TabPage p = UiCommon.NewPage("輸入法清單");
            Page = p;

            UiCommon.AddLabel(p, "勾選要出現在切換清單裡的輸入法：", 14, 12, 440, 22,
                "按 Windows 鍵＋空白鍵、或點工作列右下角的「中／英」時，會輪流出現的就是這份清單。沒勾的輸入法不會被解除安裝，之後隨時可以再勾回來。");

            _list = new CheckedListBox();
            _list.SetBounds(14, 36, 456, 122);
            _list.CheckOnClick = true;
            _list.IntegralHeight = false; // 避免高 DPI 螢幕重複縮放
            _list.DisplayMember = "Name";
            UiCommon.SetTip(_list, "這裡列出這台電腦已經安裝的繁體中文輸入法。嘸蝦米等第三方輸入法要先自己安裝，才會出現在這裡。");
            p.Controls.Add(_list);

            UiCommon.AddLabel(p, "預設輸入法：", 14, 169, 100, 24,
                "每次打開新程式時，一開始用的輸入法。");

            _combo = new ComboBox();
            _combo.DropDownStyle = ComboBoxStyle.DropDownList;
            _combo.DisplayMember = "Name";
            _combo.SetBounds(116, 166, 250, 26);
            UiCommon.SetTip(_combo, "只能從上面有勾的輸入法裡選。");
            p.Controls.Add(_combo);

            _rmSimp = UiCommon.AddCheck(p,
                "同時移除「簡體中文（中國）」語言（拼音等簡體輸入法會一起從切換清單消失）",
                14, 200, 456,
                "如果這台電腦原本有簡體中文語言，勾選後會一併移除。移除後如果還需要，隨時可以到「還原」分頁復原。");
            _rmSimp.Height = 40;
            _rmSimp.Visible = false;

            UiCommon.AddLabel(p,
                "只會改「中文（台灣）」；英文、日文等其他語言不會動，簡體中文只有勾選上面那項才會移除。",
                14, 244, 456, 34, "", UiCommon.NewFont(9f), UiCommon.ColorGray);

            _apply = UiCommon.AddButton(p, "套用", 370, 282, 100,
                "第一次修改前會自動備份，隨時可以到「還原」分頁改回來。", true);

            // ItemCheck 發生在勾選狀態改變之前，延後再同步下拉選單
            _list.ItemCheck += delegate
            {
                if (_isLoading) return;
                if (_list.IsHandleCreated)
                {
                    _list.BeginInvoke((Action)SyncCombo);
                }
            };

            _apply.Click += OnApplyClick;
        }

        public void SetLoading()
        {
            _isLoading = true;
            _list.Items.Clear();
            _list.Items.Add("讀取中…", false);
            _list.Enabled = false;
            _combo.Items.Clear();
            _combo.Enabled = false;
            _apply.Enabled = false;
            _apply.BackColor = Color.FromArgb(180, 180, 180);
            _isLoading = false;
        }

        public void ApplyData(List<ImeItem> installed, ImeListState state)
        {
            _isLoading = true;
            try
            {
                _list.Items.Clear();
                HashSet<string> activeTips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (state != null && state.Tips != null)
                {
                    foreach (string t in state.Tips) activeTips.Add(t);
                }
                if (installed != null)
                {
                    foreach (ImeItem item in installed)
                    {
                        bool isChecked = activeTips.Contains(item.Tip);
                        _list.Items.Add(item, isChecked);
                    }
                }

                string preferredTip = state != null ? state.DefaultTip : null;
                SyncCombo(preferredTip);

                _list.Enabled = true;
                _combo.Enabled = true;
                _apply.Enabled = true;
                _apply.BackColor = UiCommon.ColorGreen;

                bool hasSimp = state != null && state.SimplifiedTags != null && state.SimplifiedTags.Count > 0;
                bool isSimpUi = state != null && state.SimplifiedIsDisplayLanguage;
                _rmSimp.Visible = hasSimp || isSimpUi;
                if (isSimpUi)
                {
                    _rmSimp.Checked = false;
                    _rmSimp.Enabled = false;
                    _rmSimp.ForeColor = UiCommon.ColorGray;
                    _rmSimp.Text = "無法移除簡體中文語言（目前 Windows 顯示語言是簡體中文，請先改為繁體中文）";
                }
                else
                {
                    _rmSimp.Enabled = true;
                    _rmSimp.ForeColor = SystemColors.ControlText;
                    _rmSimp.Text = "同時移除「簡體中文（中國）」語言（拼音等簡體輸入法會一起從切換清單消失）";
                    if (!hasSimp) _rmSimp.Checked = false;
                }

                UiCommon.ForceRedraw(Page);
            }
            finally
            {
                _isLoading = false;
            }
        }

        private void SyncCombo()
        {
            SyncCombo(null);
        }

        private void SyncCombo(string preferredTip)
        {
            object keep = _combo.SelectedItem;
            _combo.BeginUpdate();
            try
            {
                _combo.Items.Clear();
                foreach (object obj in _list.CheckedItems)
                {
                    if (obj is ImeItem) _combo.Items.Add(obj);
                }
                int targetIndex = -1;
                if (!string.IsNullOrEmpty(preferredTip))
                {
                    for (int i = 0; i < _combo.Items.Count; i++)
                    {
                        ImeItem it = _combo.Items[i] as ImeItem;
                        if (it != null && string.Equals(it.Tip, preferredTip, StringComparison.OrdinalIgnoreCase))
                        {
                            targetIndex = i;
                            break;
                        }
                    }
                }
                if (targetIndex >= 0)
                {
                    _combo.SelectedIndex = targetIndex;
                }
                else if (keep != null && _combo.Items.Contains(keep))
                {
                    _combo.SelectedItem = keep;
                }
                else if (_combo.Items.Count > 0)
                {
                    _combo.SelectedIndex = 0;
                }
            }
            finally
            {
                _combo.EndUpdate();
            }
        }

        private void OnApplyClick(object sender, EventArgs e)
        {
            List<string> tips = new List<string>();
            foreach (object obj in _list.CheckedItems)
            {
                ImeItem it = obj as ImeItem;
                if (it != null) tips.Add(it.Tip);
            }
            if (tips.Count == 0)
            {
                UiCommon.ShowMsg("至少要勾一個輸入法。", MessageBoxIcon.Warning);
                return;
            }
            ImeItem selected = _combo.SelectedItem as ImeItem;
            string defTip = selected != null ? selected.Tip : tips[0];
            bool rm = _rmSimp.Visible && _rmSimp.Enabled && _rmSimp.Checked;

            UiCommon.InvokeUiAction(
                UiCommon.MainForm,
                _backend,
                delegate { _backend.SetImeList(tips, defTip, rm); },
                "完成！切換清單已更新。已經開著的程式，可能要關掉重開才會套用。",
                false,
                _refreshAll);
        }
    }
}
