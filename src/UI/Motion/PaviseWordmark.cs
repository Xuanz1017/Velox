using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PaviseApp
{
    internal static class PaviseWordmark
    {
        // 品牌字标改为 VELOX：直接用字形轮廓生成矢量路径，保持与原先同样的填充方式
        private const string Wordmark = "VELOX";

        internal static GraphicsPath Create(Rectangle bounds)
        {
            GraphicsPath graphicsPath = new GraphicsPath(FillMode.Alternate);
            using (GraphicsPath raw = new GraphicsPath())
            {
                BuildGlyphs(raw);
                RectangleF ink = raw.GetBounds();
                if (ink.Width <= 0.01f || ink.Height <= 0.01f)
                {
                    return graphicsPath;
                }
                float scale = Math.Min((float)bounds.Height / ink.Height, Math.Max(1, bounds.Width - 1) / ink.Width);
                float offsetX = (float)bounds.Left - ink.Left * scale;
                float offsetY = (float)bounds.Top + ((float)bounds.Height - ink.Height * scale) / 2f - ink.Top * scale;
                using (Matrix matrix = new Matrix(scale, 0f, 0f, scale, offsetX, offsetY))
                {
                    raw.Transform(matrix);
                }
                graphicsPath.AddPath(raw, false);
            }
            return graphicsPath;
        }

        private static void BuildGlyphs(GraphicsPath path)
        {
            FontFamily family;
            try
            {
                family = new FontFamily("Segoe UI");
            }
            catch (ArgumentException)
            {
                family = FontFamily.GenericSansSerif;
            }
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.FormatFlags |= StringFormatFlags.NoWrap;
                path.AddString(Wordmark, family, (int)FontStyle.Bold, 200f, new PointF(0f, 0f), format);
            }
        }
    }
}
