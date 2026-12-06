using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace PaviseApp
{
    internal static class IconArt
    {
        private static readonly Color Ink = Color.FromArgb(24, 26, 32);

        private static readonly Color Rim = Color.FromArgb(40, 255, 255, 255);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr h);

        public static Icon MakeIcon(int px)
        {
            return MakeIcon(px, PerformancePreset.Standard, true);
        }

        public static Icon MakeIcon(int px, PerformancePreset mode, bool enabled)
        {
            using (Bitmap bitmap = Render(px, mode, enabled))
            {
                IntPtr hicon = bitmap.GetHicon();
                try
                {
                    using (Icon icon = Icon.FromHandle(hicon))
                    {
                        return (Icon)icon.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hicon);
                }
            }
        }

        public static Icon MakeMultiIcon()
        {
            return MakeMultiIcon(PerformancePreset.Standard, true);
        }

        public static Icon MakeMultiIcon(PerformancePreset mode, bool enabled)
        {
            byte[] buffer = IcoWriter.Build(new int[9] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }, mode, enabled);
            using (MemoryStream stream = new MemoryStream(buffer))
            {
                return new Icon(stream);
            }
        }

        public static Bitmap Render(int px)
        {
            return Render(px, PerformancePreset.Standard, true);
        }

        public static Bitmap Render(int px, PerformancePreset mode, bool enabled)
        {
            Bitmap brand = BrandImage();
            if (brand != null)
            {
                Bitmap brandBitmap = new Bitmap(px, px, PixelFormat.Format32bppArgb);
                using (Graphics brandGraphics = Graphics.FromImage(brandBitmap))
                {
                    brandGraphics.Clear(Color.Transparent);
                    brandGraphics.SmoothingMode = SmoothingMode.AntiAlias;
                    brandGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    brandGraphics.InterpolationMode = (px <= 24 ? InterpolationMode.HighQualityBilinear : InterpolationMode.HighQualityBicubic);
                    brandGraphics.CompositingQuality = CompositingQuality.HighQuality;
                    brandGraphics.DrawImage(brand, new Rectangle(0, 0, px, px));
                }
                return brandBitmap;
            }
            Bitmap bitmap = new Bitmap(px, px, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.Clear(Color.Transparent);
                graphics.ScaleTransform((float)px / 100f, (float)px / 100f);
                Color color = Theme.ModeColor(mode);
                Color color2 = (enabled ? color : Col.Lerp(color, Color.FromArgb(105, 110, 121), 0.58f));
                Color color3 = (enabled ? Col.Alpha(color2, 105) : Rim);
                using (GraphicsPath path = Squircle(2.5f, 2.5f, 95f, 95f, 25f))
                {
                    using (SolidBrush brush = new SolidBrush(Ink))
                    {
                        graphics.FillPath(brush, path);
                    }
                    using (Pen pen = new Pen(color3, 1.8f))
                    {
                        graphics.DrawPath(pen, path);
                    }
                }
                using (SolidBrush brush2 = new SolidBrush(color2))
                {
                    graphics.FillPolygon(brush2, Bar(24f, 32f, 42f, 78f, 11f));
                    graphics.FillPolygon(brush2, Bar(63f, 74f, 81f, 38f, 11f));
                }
                using (SolidBrush brush3 = new SolidBrush(Color.White))
                {
                    graphics.FillPolygon(brush3, Bar(44f, 82f, 64f, 26f, 7f));
                    return bitmap;
                }
            }
        }

        private static Bitmap brandImage;

        private static bool brandLoaded;

        private static Bitmap BrandImage()
        {
            // 品牌图标以内嵌位图为准 保证 exe 与界面完全一致
            if (!brandLoaded)
            {
                brandLoaded = true;
                try
                {
                    using (Stream stream = typeof(IconArt).Assembly.GetManifestResourceStream("Velox.Icon.png"))
                    {
                        if (stream != null)
                        {
                            using (Bitmap raw = new Bitmap(stream))
                            {
                                brandImage = new Bitmap(raw);
                            }
                        }
                    }
                }
                catch
                {
                    brandImage = null;
                }
            }
            return brandImage;
        }

        private static GraphicsPath Squircle(float x, float y, float w, float h, float r)
        {
            GraphicsPath graphicsPath = new GraphicsPath();
            float scaledR = r * 2f;
            graphicsPath.AddArc(x, y, scaledR, scaledR, 180f, 90f);
            graphicsPath.AddArc(x + w - scaledR, y, scaledR, scaledR, 270f, 90f);
            graphicsPath.AddArc(x + w - scaledR, y + h - scaledR, scaledR, scaledR, 0f, 90f);
            graphicsPath.AddArc(x, y + h - scaledR, scaledR, scaledR, 90f, 90f);
            graphicsPath.CloseFigure();
            return graphicsPath;
        }

        private static PointF[] Bar(float x1, float y1, float x2, float y2, float width)
        {
            // 由中心线两端点 + 线宽生成平行四边形 0..100 坐标系
            double dx = x2 - x1;
            double dy = y2 - y1;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 0.001)
            {
                length = 0.001;
            }
            float half = width / 2f;
            float nx = (float)(-dy / length) * half;
            float ny = (float)(dx / length) * half;
            return new PointF[4]
            {
                new PointF(x1 + nx, y1 + ny),
                new PointF(x2 + nx, y2 + ny),
                new PointF(x2 - nx, y2 - ny),
                new PointF(x1 - nx, y1 - ny)
            };
        }
    }
}
