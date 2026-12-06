using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PaviseApp
{
    // ICC 配置项 胶囊卡片 与视觉定制页的动效卡片保持同一套绘制语言
    internal sealed class IccProfileChip : FxControl
    {
        internal IccProfileEntry Entry;
        internal bool Selected;
        internal Action<IccProfileChip> Picked;

        internal IccProfileChip(IccProfileEntry entry)
        {
            Entry = entry;
            Text = entry == null ? "" : entry.Name;
            Name = "IccProfileChip" + (entry == null ? "" : entry.Name);
            BackColor = Theme.Card;
            Bg = Theme.Card;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = Text;
            AccessibleRole = AccessibleRole.RadioButton;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (CanInteract && Picked != null) Picked(this);
        }

        protected override bool IsInputKey(Keys key)
        {
            return DsKeys.IsActivation(key) || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (DsKeys.IsPlainActivation(e) && CanInteract) { e.SuppressKeyPress = true; OnClick(EventArgs.Empty); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            FillBg(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color color = Theme.Accent;
            using (GraphicsPath path = Theme.TechPath(r, Theme.S(7)))
            {
                using (SolidBrush brush = new SolidBrush(Selected ? Col.Lerp(Theme.Inset, color, Theme.LightMode == true ? 0.10f : 0.16f) : Theme.Inset))
                {
                    g.FillPath(brush, path);
                }
                using (Pen pen = new Pen(Selected ? color : Theme.Stroke, Selected ? Math.Max(1.4f, Theme.S(1)) : 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
            Rectangle textRect = new Rectangle(Theme.S(12), 0, Math.Max(1, Width - Theme.S(22)), Height);
            TextRenderer.DrawText(g, Text, Theme.UI(8.4f, Selected), textRect, Selected ? Theme.Fg : Theme.Dim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Selected)
            {
                using (SolidBrush dot = new SolidBrush(color))
                {
                    int size = Theme.S(5);
                    g.FillEllipse(dot, Width - Theme.S(14), Height / 2 - size / 2, size, size);
                }
            }
            if (WantsFocusCue) DsFocus.Draw(g, DsFocus.Inset(ClientRectangle, 4), color, Theme.Inset);
        }
    }
}
