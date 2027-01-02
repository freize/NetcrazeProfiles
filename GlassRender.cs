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

        public static void DrawPolicyEventMarkers(Graphics g, Rectangle chart, DateTime nowUtc, TimeSpan window, List<PolicyEvent> events, float scale, bool showLabels)
        {
            if (events == null || events.Count == 0) return;
            double totalSec = Math.Max(1.0, window.TotalSeconds);
            DateTime startUtc = nowUtc - window;
            float lastLabelRight = -999f;

            using (Font lf = MakeUiFont(8.8f, scale, FontStyle.Bold))
            {
                for (int i = 0; i < events.Count; i++)
                {
                    PolicyEvent ev = events[i];
                    if (ev == null) continue;
                    double t = (ev.Utc - startUtc).TotalSeconds / totalSec;
                    if (t < 0 || t > 1) continue;
                    float x = chart.Left + (float)(t * chart.Width);
                    Color c = ev.ColorArgb != 0 ? Color.FromArgb(255, Color.FromArgb(ev.ColorArgb)) : Color.FromArgb(96, 165, 250);

                    using (Pen p = new Pen(Color.FromArgb(145, c.R, c.G, c.B), Math.Max(1f, 1.0f * scale)))
                    {
                        p.DashStyle = DashStyle.Dash;
                        g.DrawLine(p, x, chart.Top + 1, x, chart.Bottom);
                    }

                    if (showLabels && !string.IsNullOrEmpty(ev.Label))
                    {
                        string lbl = ev.Label.Length > 10 ? ev.Label.Substring(0, 9) + "…" : ev.Label;
                        SizeF sz = g.MeasureString(lbl, lf);
                        float pw = sz.Width + 8f * scale;
                        float ph = Math.Max(13f * scale, sz.Height + 1f);
                        float px = x + 3f * scale;
                        if (px + pw > chart.Right) px = x - pw - 3f * scale;
                        if (px > lastLabelRight + 2f)
                        {
                            RectangleF pr = new RectangleF(px, chart.Top + 2f * scale, pw, ph);
                            Rectangle ri = Rectangle.Round(pr);
                            using (GraphicsPath gp = ThemeHelper.CreateRoundedRect(ri, (int)Math.Max(3, Math.Round(4 * scale))))
                            using (Brush bg = new SolidBrush(Color.FromArgb(190, 20, 22, 28)))
                            using (Pen bp = new Pen(Color.FromArgb(140, c.R, c.G, c.B), 1f))
                            {
                                g.FillPath(bg, gp);
                                g.DrawPath(bp, gp);
                            }
                            using (Brush tb = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
                                g.DrawString(lbl, lf, tb, pr, CenterFormat);
                            lastLabelRight = pr.Right;
                        }
                    }
                }
            }
        }

        public static void DrawChartTooltip(Graphics g, Rectangle chart, float x, float y, string line1, string line2, bool dark, float scale)
        {
            if (x < chart.Left || x > chart.Right) return;
            Color crossCol = dark ? Color.FromArgb(130, 255, 255, 255) : Color.FromArgb(110, 24, 24, 24);
            using (Pen cp = new Pen(crossCol, 1f))
            {
                cp.DashStyle = DashStyle.Dot;
                g.DrawLine(cp, x, chart.Top, x, chart.Bottom);
            }
            if (y >= chart.Top && y <= chart.Bottom)
            {
                float d = Math.Max(5f, 6f * scale);
                using (Brush dotBg = new SolidBrush(dark ? Color.White : Color.FromArgb(24, 24, 24)))
                    g.FillEllipse(dotBg, x - d * 0.5f, y - d * 0.5f, d, d);
            }

            if (string.IsNullOrEmpty(line1) && string.IsNullOrEmpty(line2)) return;
            using (Font f1 = MakeUiFont(9.5f, scale, FontStyle.Bold))
            using (Font f2 = MakeUiFont(9.0f, scale, FontStyle.Regular))
            {
                SizeF s1 = string.IsNullOrEmpty(line1) ? SizeF.Empty : g.MeasureString(line1, f1);
                SizeF s2 = string.IsNullOrEmpty(line2) ? SizeF.Empty : g.MeasureString(line2, f2);
                float padX = 8f * scale;
                float padY = 4f * scale;
                float w = Math.Max(s1.Width, s2.Width) + padX * 2f;
                float h = (string.IsNullOrEmpty(line2) ? s1.Height : (s1.Height + s2.Height)) + padY * 2f;
                float tx = x + 10f * scale;
                if (tx + w > chart.Right) tx = x - w - 10f * scale;
                if (tx < chart.Left + 2f) tx = chart.Left + 2f;
                float ty = chart.Top + 4f * scale;

                Rectangle box = Rectangle.Round(new RectangleF(tx, ty, w, h));
                Color bgCol = dark ? Color.FromArgb(232, 24, 26, 32) : Color.FromArgb(240, 250, 250, 252);
                Color bdCol = dark ? Color.FromArgb(95, 255, 255, 255) : Color.FromArgb(65, 0, 0, 0);
                Color fg1 = dark ? Color.FromArgb(250, 250, 250) : Color.FromArgb(20, 20, 20);
                Color fg2 = dark ? Color.FromArgb(190, 196, 208) : Color.FromArgb(80, 86, 98);

                using (GraphicsPath gp = ThemeHelper.CreateRoundedRect(box, (int)Math.Max(4, Math.Round(6 * scale))))
                using (Brush bg = new SolidBrush(bgCol))
                using (Pen bp = new Pen(bdCol, 1f))
                {
                    g.FillPath(bg, gp);
                    g.DrawPath(bp, gp);
                }
                using (Brush b1 = new SolidBrush(fg1))
                using (Brush b2 = new SolidBrush(fg2))
                {
                    if (!string.IsNullOrEmpty(line1))
                        g.DrawString(line1, f1, b1, tx + padX, ty + padY);
                    if (!string.IsNullOrEmpty(line2))
                        g.DrawString(line2, f2, b2, tx + padX, ty + padY + s1.Height - 1f);
                }
            }
        }
    }
}
