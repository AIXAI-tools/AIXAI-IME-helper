// UiCommon.cs — 視窗共用：字型、色彩、控制項建立、DPI 縮放、背景執行緒、統一動作包裝、離屏截圖
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;

namespace ImeHelper
{
    internal static class UiCommon
    {
        public const string UiFontName = "Microsoft JhengHei UI";

        public static readonly Color ColorGreen = Color.FromArgb(34, 139, 87);
        public static readonly Color ColorGray = Color.FromArgb(110, 110, 110);
        public static readonly Color ColorOrange = Color.FromArgb(217, 72, 15);

        private static ToolTip _tips;
        private static float _uiScale = 0f;

        public static string AppTitle = "輸入法小幫手 IME Helper";
        public static Form MainForm;

        public static ToolTip Tips
        {
            get
            {
                if (_tips == null)
                {
                    _tips = new ToolTip();
                    _tips.AutoPopDelay = 30000;
                    _tips.InitialDelay = 300;
                    _tips.ReshowDelay = 100;
                }
                return _tips;
            }
        }

        public static float UiScale
        {
            get
            {
                if (_uiScale <= 0f)
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    {
                        _uiScale = g.DpiX / 96.0f;
                    }
                }
                return _uiScale;
            }
        }

        public static Font NewFont(float size, bool bold)
        {
            FontStyle style = bold ? FontStyle.Bold : FontStyle.Regular;
            return new Font(UiFontName, size, style);
        }

        public static Font NewFont(float size)
        {
            return NewFont(size, false);
        }

        public static void SetTip(Control control, string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                Tips.SetToolTip(control, text);
            }
        }

        public static Form NewForm(string title, int w, int h)
        {
            Form f = new Form();
            f.SuspendLayout();
            // 座標都用 96 DPI 寫，CompleteForm 再依螢幕縮放一次（避免 WinForms 重複縮放）
            f.AutoScaleMode = AutoScaleMode.None;
            f.Text = title;
            f.ClientSize = new Size(w, h);
            f.StartPosition = FormStartPosition.CenterScreen;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.Font = NewFont(10.5f, false);
            f.BackColor = Color.White;
            return f;
        }

        public static TabPage NewPage(string title)
        {
            TabPage p = new TabPage();
            p.Text = title;
            p.BackColor = Color.White;
            return p;
        }

        private static void ResizeTree(Control parent, float scale)
        {
            foreach (Control c in parent.Controls)
            {
                // 分頁大小由 TabControl 決定，只縮放裡面的控制項
                if (!(c is TabPage))
                {
                    c.SetBounds(
                        (int)(c.Left * scale),
                        (int)(c.Top * scale),
                        (int)(c.Width * scale),
                        (int)(c.Height * scale));
                }
                ResizeTree(c, scale);
            }
        }

        public static void CompleteForm(Form f)
        {
            float scale = UiScale;
            Size cs = f.ClientSize;
            f.ClientSize = new Size((int)(cs.Width * scale), (int)(cs.Height * scale));
            ResizeTree(f, scale);
            f.ResumeLayout(false);
        }

        public static Label AddLabel(Control parent, string text, int x, int y, int w, int h, string tip, Font font, Color? color)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, h);
            if (font != null) l.Font = font;
            if (color.HasValue) l.ForeColor = color.Value;
            SetTip(l, tip);
            parent.Controls.Add(l);
            return l;
        }

        public static Label AddLabel(Control parent, string text, int x, int y, int w, int h, string tip)
        {
            return AddLabel(parent, text, x, y, w, h, tip, null, null);
        }

        public static Label AddLabel(Control parent, string text, int x, int y, int w, int h)
        {
            return AddLabel(parent, text, x, y, w, h, "", null, null);
        }

        public static Button AddButton(Control parent, string text, int x, int y, int w, string tip, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.SetBounds(x, y, w, 34);
            b.Cursor = Cursors.Hand;
            if (primary)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = ColorGreen;
                b.ForeColor = Color.White;
                b.Font = NewFont(10.5f, true);
            }
            SetTip(b, tip);
            parent.Controls.Add(b);
            return b;
        }

        public static Button AddButton(Control parent, string text, int x, int y, int w, string tip)
        {
            return AddButton(parent, text, x, y, w, tip, false);
        }

        public static CheckBox AddCheck(Control parent, string text, int x, int y, int w, string tip)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.SetBounds(x, y, w, 26);
            SetTip(c, tip);
            parent.Controls.Add(c);
            return c;
        }

        public static LinkLabel AddLink(Control parent, string text, int x, int y, int w, string tip)
        {
            LinkLabel l = new LinkLabel();
            l.Text = text;
            l.SetBounds(x, y, w, 22);
            SetTip(l, tip);
            parent.Controls.Add(l);
            return l;
        }

        public static void ShowMsg(string text, MessageBoxIcon icon, IWin32Window owner)
        {
            IWin32Window target = owner != null ? owner : MainForm;
            if (target != null)
            {
                MessageBox.Show(target, text, AppTitle, MessageBoxButtons.OK, icon);
            }
            else
            {
                MessageBox.Show(text, AppTitle, MessageBoxButtons.OK, icon);
            }
        }

        public static void ShowMsg(string text)
        {
            ShowMsg(text, MessageBoxIcon.Information, null);
        }

        public static void ShowMsg(string text, MessageBoxIcon icon)
        {
            ShowMsg(text, icon, null);
        }

        public static bool ConfirmMsg(string text)
        {
            DialogResult r = MainForm != null
                ? MessageBox.Show(MainForm, text, AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                : MessageBox.Show(text, AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            return r == DialogResult.Yes;
        }

        /// <summary>在背景執行緒執行 work，完成後切回 UI 執行緒呼叫 done(result, error)。</summary>
        public static void RunBg<T>(Control owner, Func<T> work, Action<T, Exception> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                T result = default(T);
                Exception error = null;
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                if (owner == null || owner.IsDisposed) return;
                try
                {
                    if (owner.IsHandleCreated)
                    {
                        owner.BeginInvoke((Action)delegate
                        {
                            if (!owner.IsDisposed) done(result, error);
                        });
                    }
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
            });
        }

        /// <summary>所有會改設定的按鈕共用包裝：背景備份 → 執行 → 成功訊息；失敗記錯誤並提示可復原，最後刷新畫面。</summary>
        public static void InvokeUiAction(
            Form owner,
            IImeBackend backend,
            Action action,
            string okText,
            bool noBackup,
            Action refreshAll,
            Action<Exception> customErrorHandler)
        {
            if (owner != null)
            {
                owner.Cursor = Cursors.WaitCursor;
                owner.Enabled = false;
            }
            RunBg<bool>(owner, delegate
            {
                if (!noBackup) backend.SaveBackup();
                action();
                return true;
            }, delegate(bool ok, Exception err)
            {
                if (owner != null && !owner.IsDisposed)
                {
                    owner.Cursor = Cursors.Default;
                    owner.Enabled = true;
                }
                if (err != null)
                {
                    if (customErrorHandler != null)
                    {
                        customErrorHandler(err);
                    }
                    else
                    {
                        try { backend.LogError(err.Message); } catch { }
                        ShowMsg("沒有完成：" + err.Message + "\n\n可以到「還原」分頁回到原本的樣子；也可以按左下角「回報問題」告訴開發者。", MessageBoxIcon.Error, owner);
                    }
                }
                else if (!string.IsNullOrEmpty(okText))
                {
                    ShowMsg(okText, MessageBoxIcon.Information, owner);
                }
                if (refreshAll != null) refreshAll();
            });
        }

        public static void InvokeUiAction(Form owner, IImeBackend backend, Action action, string okText, bool noBackup, Action refreshAll)
        {
            InvokeUiAction(owner, backend, action, okText, noBackup, refreshAll, null);
        }

        public static void InitializeHandles(Control c)
        {
            IntPtr h = c.Handle;
            if (h == IntPtr.Zero) return;
            foreach (Control child in c.Controls)
            {
                InitializeHandles(child);
            }
        }

        public static void ForceRedraw(Control c)
        {
            if (c == null || c.IsDisposed || !c.IsHandleCreated || !c.Visible) return;
            c.Invalidate(true);
            c.Update();
            foreach (Control child in c.Controls)
            {
                if (child.Visible) ForceRedraw(child);
            }
        }

        public static void ShowOffScreen(Form form)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-5000, -5000);
            form.ShowInTaskbar = false;
            InitializeHandles(form);
            UiNative.ShowWindow(form.Handle, UiNative.SW_SHOWNOACTIVATE);
            form.PerformLayout();
            ForceRedraw(form);
            Application.DoEvents();
        }

        public static void SaveWindowShot(Form form, string path)
        {
            ForceRedraw(form);
            Application.DoEvents();
            Thread.Sleep(100);
            Application.DoEvents();
            using (Bitmap bmp = new Bitmap(form.Width, form.Height))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try
                    {
                        UiNative.PrintWindow(form.Handle, hdc, UiNative.PW_RENDERFULLCONTENT);
                    }
                    finally
                    {
                        g.ReleaseHdc(hdc);
                    }
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }
}
