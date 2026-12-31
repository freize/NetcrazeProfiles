using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public static class GlassRender
    {
        private static readonly int BitmapInfoHeaderSize = Marshal.SizeOf(typeof(FluentNative.BITMAPINFOHEADER));
        private static readonly object MeasureLock = new object();
        private static Bitmap _measureBmp;
        private static Graphics _measureGraphics;

        public static readonly StringFormat CenterFormat = CreateFormat(StringAlignment.Center, false);
        public static readonly StringFormat TrimNearFormat = CreateFormat(StringAlignment.Near, true);
        public static readonly StringFormat TrimCenterFormat = CreateFormat(StringAlignment.Center, true);
        public static readonly StringFormat TrimFarFormat = CreateFormat(StringAlignment.Far, true);

        private static StringFormat CreateFormat(StringAlignment align, bool ellipsis)
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = align;
            sf.LineAlignment = StringAlignment.Center;
            if (ellipsis) sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        public static StringFormat GetTrimFormat(StringAlignment align)
        {
            if (align == StringAlignment.Far) return TrimFarFormat;
            if (align == StringAlignment.Center) return TrimCenterFormat;
            return TrimNearFormat;
        }

        public static float MeasureWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text) || font == null) return 0f;
            lock (MeasureLock)
            {
                if (_measureBmp == null)
                {
                    _measureBmp = new Bitmap(1, 1);
                    _measureGraphics = Graphics.FromImage(_measureBmp);
                }
                return _measureGraphics.MeasureString(text, font).Width;
            }
        }

        public static void RenderToDib(Control control, Graphics targetGraphics, Action<Graphics, int, int> draw)
        {
            if (control == null || targetGraphics == null || draw == null) return;
            int w = control.ClientSize.Width;
            int h = control.ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            IntPtr hdcScreen = targetGraphics.GetHdc();
            IntPtr hdcMem = IntPtr.Zero;
            IntPtr hDib = IntPtr.Zero;
            IntPtr hOld = IntPtr.Zero;
            try
            {
                FluentNative.BITMAPINFO bmi = new FluentNative.BITMAPINFO();
                bmi.bmiHeader.biSize = BitmapInfoHeaderSize;
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h; // top-down
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0; // BI_RGB

                IntPtr bits;
                hDib = FluentNative.CreateDIBSection(hdcScreen, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (hDib != IntPtr.Zero && bits != IntPtr.Zero)
                {
                    using (Bitmap bmp = new Bitmap(w, h, w * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, bits))
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        draw(g, w, h);
                    }
                    hdcMem = FluentNative.CreateCompatibleDC(hdcScreen);
                    hOld = FluentNative.SelectObject(hdcMem, hDib);
                    FluentNative.BitBlt(hdcScreen, 0, 0, w, h, hdcMem, 0, 0, FluentNative.SRCCOPY);
                }
            }
            finally
            {
                if (hOld != IntPtr.Zero && hdcMem != IntPtr.Zero) FluentNative.SelectObject(hdcMem, hOld);
                if (hDib != IntPtr.Zero) FluentNative.DeleteObject(hDib);
                if (hdcMem != IntPtr.Zero) FluentNative.DeleteDC(hdcMem);
                targetGraphics.ReleaseHdc(hdcScreen);
            }
        }

        public static Bitmap RenderPreview(
            Size clientSize,
            bool isDark,
            bool simulateGlassDarkTint,
            Color wallStart,
            Color wallEnd,
            Action<Graphics, int, int, bool> drawSurface)
        {
            Bitmap bmp = new Bitmap(clientSize.Width, clientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                if (simulateGlassDarkTint && isDark)
                {
                    using (LinearGradientBrush wall = new LinearGradientBrush(
                        new Rectangle(0, 0, bmp.Width, bmp.Height),
                        wallStart,
                        wallEnd,
                        LinearGradientMode.ForwardDiagonal))
                    {
                        g.FillRectangle(wall, 0, 0, bmp.Width, bmp.Height);
                    }
                    using (Bitmap overlay = new Bitmap(clientSize.Width, clientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics og = Graphics.FromImage(overlay))
                        {
                            drawSurface(og, overlay.Width, overlay.Height, true);
                        }
                        g.DrawImageUnscaled(overlay, 0, 0);
                    }
                }
                else
                {
                    drawSurface(g, bmp.Width, bmp.Height, false);
                }
            }
            return bmp;
        }

        public static Font MakeUiFont(float px96, float scale, FontStyle style)
        {
            return new Font(ThemeHelper.UiFontName, Math.Max(8f, px96 * scale), style, GraphicsUnit.Pixel);
        }

        public static Font MakeDisplayFontPx(float px96, float scale, FontStyle style)
        {
            return new Font(ThemeHelper.DisplayFontName, Math.Max(8f, px96 * scale), style, GraphicsUnit.Pixel);
        }

        public static Font MakeIconFontPx(float px96, float scale)
        {
            string family = string.IsNullOrEmpty(ThemeHelper.IconFontName) ? ThemeHelper.UiFontName : ThemeHelper.IconFontName;
            return new Font(family, Math.Max(8f, px96 * scale), FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Color GetReadableForeground(Color background)
        {
            double lum = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255.0;
            return lum > 0.52 ? Color.FromArgb(16, 18, 18) : Color.White;
        }

        public static void DrawElevatedGlassCard(Graphics g, Rectangle r, int radius, Color fill, Color topBorder, Color border)
        {
            using (GraphicsPath p = ThemeHelper.CreateRoundedRect(r, radius))
            using (Brush bg = new SolidBrush(fill))
            using (Pen bp = new Pen(border, 1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(bp, p);
            }
            using (Pen tp = new Pen(topBorder, 1f))
                g.DrawLine(tp, r.Left + radius, r.Top, r.Right - radius, r.Top);
        }

        public static void DrawAreaAndLine(Graphics g, Rectangle chart, PointF[] pts, Color color, int fillAlpha, float penWidth)
        {
            if (pts == null || pts.Length < 2) return;
            using (GraphicsPath area = new GraphicsPath())
            {
                area.AddLine(pts[0].X, chart.Bottom, pts[0].X, pts[0].Y);
                area.AddLines(pts);
                area.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, pts[pts.Length - 1].X, chart.Bottom);
                area.CloseFigure();
                using (LinearGradientBrush fb = new LinearGradientBrush(
                    chart,
                    Color.FromArgb(fillAlpha, color.R, color.G, color.B),
                    Color.FromArgb(2, color.R, color.G, color.B),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(fb, area);
                }
            }
            using (Pen lp = new Pen(color, Math.Max(1.2f, penWidth)))
            {
                lp.LineJoin = LineJoin.Round;
                lp.StartCap = LineCap.Round;
                lp.EndCap = LineCap.Round;
                g.DrawLines(lp, pts);
            }
        }

        public static void DrawSparkSeries(Graphics g, Rectangle chart, List<double> values, double maxVal, Color color, int fillAlpha, float penWidth)
        {
            if (values == null || values.Count < 2 || maxVal <= 0) return;
            PointF[] pts = new PointF[values.Count];
            float dx = (float)chart.Width / (float)(values.Count - 1);
            for (int i = 0; i < values.Count; i++)
            {
                double norm = values[i] / maxVal;
                if (norm < 0) norm = 0;
                if (norm > 1) norm = 1;
                pts[i] = new PointF(chart.Left + i * dx, chart.Bottom - (float)(norm * (chart.Height - 2)));
            }
            DrawAreaAndLine(g, chart, pts, color, fillAlpha, penWidth);
        }

        public static void DrawIndexedSparkSegment(Graphics g, Rectangle chart, List<float> xs, List<double> ys, double maxVal, Color color, int fillAlpha, float penWidth)
        {
            if (ys == null || xs == null || ys.Count < 2 || maxVal <= 0) return;
            PointF[] pts = new PointF[ys.Count];
            for (int i = 0; i < ys.Count; i++)
            {
                double norm = ys[i] / maxVal;
                if (norm < 0) norm = 0;
                if (norm > 1) norm = 1;
                pts[i] = new PointF(xs[i], chart.Bottom - (float)(norm * (chart.Height - 2)));
            }
            DrawAreaAndLine(g, chart, pts, color, fillAlpha, penWidth);
        }
    }
}
