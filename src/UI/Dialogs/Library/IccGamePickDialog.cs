using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace PaviseApp
{
    // 选择要绑定 ICC 的游戏 列表来自游戏库 + 当前运行的程序
    internal sealed class IccGamePickDialog : Form
    {
        internal sealed class Entry
        {
            public string Name;
            public string Detail;
            public List<string> Processes = new List<string>();
            public bool Running;
        }

        private readonly List<Entry> entries = new List<Entry>();

        private readonly TechListBox list = new TechListBox();

        private readonly LibraryDialogButton confirm;

        private readonly LibraryDialogButton manual;

        private readonly LibraryDialogButton cancel;

        public Entry Selected { get; private set; }

        internal IccGamePickDialog(IEnumerable<GameProfile> profiles, IEnumerable<string> running)
        {
            HashSet<string> runningSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (running != null)
            {
                foreach (string name in running)
                {
                    if (!string.IsNullOrEmpty(name)) runningSet.Add(name);
                }
            }
            HashSet<string> covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (profiles != null)
            {
                foreach (GameProfile profile in profiles)
                {
                    if (profile == null) continue;
                    Entry entry = new Entry();
                    entry.Name = string.IsNullOrEmpty(profile.Name) ? Path.GetFileNameWithoutExtension(profile.ExecutablePath ?? "") : profile.Name;
                    foreach (string item in profile.Entries)
                    {
                        if (!string.IsNullOrEmpty(item)) entry.Processes.Add(item);
                    }
                    if (entry.Processes.Count == 0 && !string.IsNullOrEmpty(profile.ExecutablePath))
                    {
                        entry.Processes.Add(Path.GetFileNameWithoutExtension(profile.ExecutablePath));
                    }
                    if (entry.Processes.Count == 0) continue;
                    entry.Detail = string.Join(" / ", entry.Processes.ToArray()) + ".exe";
                    foreach (string item in entry.Processes)
                    {
                        covered.Add(item);
                        if (runningSet.Contains(item)) entry.Running = true;
                    }
                    entries.Add(entry);
                }
            }
            entries.Sort(delegate (Entry a, Entry b)
            {
                if (a.Running != b.Running) return a.Running ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            HashSet<string> extra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (running != null)
            {
                foreach (string name in running)
                {
                    if (string.IsNullOrEmpty(name) || covered.Contains(name) || extra.Contains(name)) continue;
                    extra.Add(name);
                    Entry entry = new Entry();
                    entry.Name = name;
                    entry.Detail = name + ".exe";
                    entry.Processes.Add(name);
                    entry.Running = true;
                    entries.Add(entry);
                }
            }

            base.AutoScaleMode = AutoScaleMode.None;
            base.FormBorderStyle = FormBorderStyle.None;
            base.StartPosition = FormStartPosition.CenterParent;
            base.MinimizeBox = false;
            base.MaximizeBox = false;
            base.ShowInTaskbar = false;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            Font = Theme.UI(9f, false);
            DoubleBuffered = true;
            Text = "选择游戏";
            base.AccessibleName = Text;
            int width = Theme.S(560);
            int left = Theme.S(26);
            int inner = width - left * 2;
            Label kicker = MakeLabel("ICC // BINDING", Theme.Mono(7.3f), Theme.Accent);
            kicker.SetBounds(left, Theme.S(21), inner, Theme.S(19));
            Label title = MakeLabel("选择要绑定的游戏", Theme.UI(15f, true), Theme.Fg);
            title.SetBounds(left, Theme.S(48), inner, Theme.S(34));
            Label hint = MakeLabel(entries.Count == 0 ? "游戏库里还没有游戏，先添加游戏，或手动选择 exe。" : "列表来自游戏库，优先级按运行中排序。", Theme.UI(8.6f, false), Theme.Dim);
            hint.SetBounds(left, Theme.S(84), inner, Theme.S(22));

            list.SetBounds(left, Theme.S(112), inner, Theme.S(300));
            list.Name = "iccGameList";
            Theme.StyleList(list);
            list.ItemHeight = Theme.S(46);
            list.DrawItem += DrawEntry;
            list.DoubleClick += delegate { Accept(); };
            foreach (Entry entry in entries) list.Items.Add(entry);
            if (list.Items.Count > 0) list.SelectedIndex = 0;

            int top = Theme.S(112) + Theme.S(300) + Theme.S(18);
            int buttonHeight = Theme.S(40);
            int buttonWidth = Theme.S(132);
            cancel = new LibraryDialogButton("取消", false);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(left, top, buttonWidth, buttonHeight);
            manual = new LibraryDialogButton("手动选程序", false);
            manual.SetBounds(left + buttonWidth + Theme.S(10), top, Theme.S(150), buttonHeight);
            manual.Click += delegate { PickManual(); };
            confirm = new LibraryDialogButton("绑定", true);
            confirm.SetBounds(width - left - buttonWidth, top, buttonWidth, buttonHeight);
            confirm.Click += delegate { Accept(); };
            base.ClientSize = new Size(width, top + buttonHeight + Theme.S(24));
            base.Controls.AddRange(new Control[7] { kicker, title, hint, list, cancel, manual, confirm });
            base.AcceptButton = confirm;
            base.CancelButton = cancel;
            base.ActiveControl = list;
        }

        private static List<string> RunningProcessNames()
        {
            List<string> names = new List<string>();
            System.Diagnostics.Process[] items = null;
            try
            {
                items = System.Diagnostics.Process.GetProcesses();
                foreach (System.Diagnostics.Process item in items)
                {
                    try
                    {
                        if (item.MainWindowHandle == IntPtr.Zero) continue;
                        string title = item.MainWindowTitle;
                        if (string.IsNullOrEmpty(title)) continue;
                        names.Add(item.ProcessName);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (items != null)
                {
                    foreach (System.Diagnostics.Process item in items)
                    {
                        try { item.Dispose(); } catch { }
                    }
                }
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        internal static List<string> RunningSnapshot()
        {
            return RunningProcessNames();
        }

        private void PickManual()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择要绑定的游戏";
                dialog.Filter = "程序 (*.exe)|*.exe";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Entry entry = new Entry();
                entry.Name = Path.GetFileNameWithoutExtension(dialog.FileName);
                entry.Detail = Path.GetFileName(dialog.FileName);
                entry.Processes.Add(entry.Name);
                Selected = entry;
                base.DialogResult = DialogResult.OK;
                Close();
            }
        }

        private void Accept()
        {
            Entry entry = list.SelectedItem as Entry;
            if (entry == null) return;
            Selected = entry;
            base.DialogResult = DialogResult.OK;
            Close();
        }

        private static Label MakeLabel(string text, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.UseCompatibleTextRendering = false;
            label.UseMnemonic = false;
            return label;
        }

        private void DrawEntry(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            Entry entry = list.Items[e.Index] as Entry;
            if (entry == null) return;
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = e.Bounds;
            bool highlighted = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush brush = new SolidBrush(highlighted ? Theme.CardHover : Theme.Card))
            {
                graphics.FillRectangle(brush, bounds);
            }
            if (highlighted)
            {
                using (Pen pen = new Pen(Theme.Accent))
                {
                    graphics.DrawLine(pen, bounds.Left, bounds.Top, bounds.Left, bounds.Bottom);
                }
            }
            Rectangle nameRect = new Rectangle(bounds.Left + Theme.S(16), bounds.Top + Theme.S(6), bounds.Width - Theme.S(120), Theme.S(20));
            TextRenderer.DrawText(graphics, entry.Name, Theme.UI(9.6f, true), nameRect, Theme.Fg, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            Rectangle detailRect = new Rectangle(bounds.Left + Theme.S(16), bounds.Top + Theme.S(24), bounds.Width - Theme.S(120), Theme.S(18));
            TextRenderer.DrawText(graphics, entry.Detail ?? "", Theme.Mono(7.4f), detailRect, Theme.Dim, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (entry.Running)
            {
                string tag = "运行中";
                Size size = TextRenderer.MeasureText(tag, Theme.UI(7.6f, true));
                Rectangle tagRect = new Rectangle(bounds.Right - size.Width - Theme.S(24), bounds.Top + (bounds.Height - Theme.S(22)) / 2, size.Width + Theme.S(14), Theme.S(22));
                using (GraphicsPath path = Theme.Rounded(tagRect, Theme.S(4)))
                {
                    using (SolidBrush brush2 = new SolidBrush(Theme.Sel)) graphics.FillPath(brush2, path);
                    using (Pen pen2 = new Pen(Theme.Accent)) graphics.DrawPath(pen2, path);
                }
                TextRenderer.DrawText(graphics, tag, Theme.UI(7.6f, true), tagRect, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, base.Width - 1, base.Height - 1);
            using (GraphicsPath path = Theme.TechPath(r, Theme.S(12)))
            {
                using (Pen pen = new Pen(Theme.StrokeHi)) graphics.DrawPath(pen, path);
            }
            using (Pen pen2 = new Pen(Theme.Accent, Math.Max(1, Theme.S(2))))
            {
                graphics.DrawLine(pen2, Theme.S(1), Theme.S(1), Theme.S(116), Theme.S(1));
                graphics.DrawLine(pen2, base.Width - Theme.S(13), Theme.S(1), base.Width - Theme.S(1), Theme.S(13));
            }
        }
    }
}
