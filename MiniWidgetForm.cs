using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class MiniWidgetForm : Form
    {
        private readonly AppConfig _cfg;
        private readonly Action _onSwitchPolicy;
        private readonly Action _onOpenMonitor;
        private readonly Action _onOpenFlyout;
        private readonly Action _onHide;
        private readonly Action<int, int> _onPositionSaved;

        private ThemePalette _p;
        private float _s = 1.0f;
        private bool _acrylicActive;
        private string _policyId = "";
        private string _policyLabel = "";
        private Color _policyColor = Color.FromArgb(96, 165, 250);
        private string _badge = "D";
        private int _pingMs = int.MinValue;
        private double _rxRate;
        private double _txRate;
        private bool _statusOk;
        private bool _awayMode;

        private Rectangle _badgeRect;
        private bool _dragging;
        private bool _dragMoved;
        private Point _dragStartScreen;
        private Point _dragStartForm;
        private bool _hoverBadge;

        private FluentMenuForm _menu;

        public MiniWidgetForm(
            AppConfig cfg,
            Action onSwitchPolicy,
            Action onOpenMonitor,
            Action onOpenFlyout,
            Action onHide,
            Action<int, int> onPositionSaved)
        {
            _cfg = cfg;
            _onSwitchPolicy = onSwitchPolicy;
            _onOpenMonitor = onOpenMonitor;
            _onOpenFlyout = onOpenFlyout;
            _onHide = onHide;
            _onPositionSaved = onPositionSaved;

            _p = ThemeHelper.GetPalette(true);
            _s = FluentNative.GetDpiScale(IntPtr.Zero);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = _p.Back;
            ForeColor = _p.Text;
            Cursor = Cursors.SizeAll;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            ClientSize = new Size(S(244), S(36));
            _badgeRect = new Rectangle(S(6), S(6), S(24), S(24));

            RestorePosition();
        }

        public void RefreshTheme()
        {
            if (IsDisposed) return;
            _p = ThemeHelper.GetPalette(true);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            if (IsHandleCreated)
                _acrylicActive = FluentNative.TryEnableAcrylic(Handle, _p.IsDark);
            Invalidate();
        }

        private int S(float v) { return (int)Math.Round(v * _s); }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            float winScale = FluentNative.GetDpiScale(Handle);
            if (Math.Abs(winScale - _s) > 0.02f)
            {
                _s = winScale;
                ClientSize = new Size(S(244), S(36));
                _badgeRect = new Rectangle(S(6), S(6), S(24), S(24));
                ClampToWorkingArea();
            }
            _acrylicActive = FluentNative.TryEnableAcrylic(Handle, _p.IsDark);
        }

        private void ShowFluentContextMenu()
        {
            if (_menu != null && !_menu.IsDisposed)
            {
                _menu.CloseAll();
                _menu = null;
            }
            ThemePalette mp = ThemeHelper.GetPalette(true);
            List<FluentMenuItemData> items = new List<FluentMenuItemData>
            {
                FluentMenuItemData.ActionItem(L.T("Open panel", "Открыть панель"), FluentGlyphs.Chart, () => { if (_onOpenFlyout != null) _onOpenFlyout(); }),
                FluentMenuItemData.ActionItem(L.T("Open monitoring", "Открыть мониторинг"), FluentGlyphs.Expand, () => { if (_onOpenMonitor != null) _onOpenMonitor(); }),
                FluentMenuItemData.Separator(),
                FluentMenuItemData.ActionItem(L.T("Hide mini widget", "Скрыть мини-виджет"), FluentGlyphs.Close, () => { if (_onHide != null) _onHide(); })
            };
            _menu = new FluentMenuForm(mp, items, null, null);
            _menu.FormClosed += (s, e) => { _menu = null; };
            Point pt = Cursor.Position;
            Rectangle wa = Screen.FromPoint(pt).WorkingArea;
            int x = Math.Min(wa.Right - _menu.Width - 6, Math.Max(wa.Left + 6, pt.X));
            int y = pt.Y - _menu.Height;
            if (y < wa.Top + 6) y = Math.Min(wa.Bottom - _menu.Height - 6, pt.Y);
            _menu.Location = new Point(x, y);
            _menu.Show();
            _menu.Activate();
        }

        private void RestorePosition()
        {
            if (_cfg != null && _cfg.MiniWidgetX >= 0 && _cfg.MiniWidgetY >= 0)
            {
                Location = new Point(_cfg.MiniWidgetX, _cfg.MiniWidgetY);
                ClampToWorkingArea();
            }
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(wa.Right - Width - S(16), wa.Bottom - Height - S(16));
            }
        }

        private void ClampToWorkingArea()
        {
            Rectangle wa = Screen.FromPoint(Location).WorkingArea;
            int x = Math.Max(wa.Left + 4, Math.Min(wa.Right - Width - 4, Left));
            int y = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - Height - 4, Top));
            Location = new Point(x, y);
        }

        public void UpdateData(
            string policyId,
            string policyLabel,
            Color policyColor,
            string badge,
            int pingMs,
            double rxRate,
            double txRate,
            bool statusOk,
            bool awayMode)
        {
            if (IsDisposed) return;
            _policyId = policyId ?? "";
            _policyLabel = policyLabel ?? "";
            _policyColor = policyColor;
            _badge = string.IsNullOrEmpty(badge) ? "D" : badge;
            _pingMs = pingMs;
            _rxRate = rxRate;
            _txRate = txRate;
            _statusOk = statusOk;
            _awayMode = awayMode;
            Invalidate();
        }

        private static string FormatCompactRate(double bytesPerSec)
        {
            if (bytesPerSec < 1024) return "0K";
            double kb = bytesPerSec / 1024.0;
            if (kb < 1024.0) return kb.ToString("0") + "K";
            double mb = kb / 1024.0;
            if (mb < 100.0) return mb.ToString("0.0") + "M";
            return mb.ToString("0") + "M";
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragMoved = false;
                _dragStartScreen = Cursor.Position;
                _dragStartForm = Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hov = _badgeRect.Contains(e.Location);
            if (hov != _hoverBadge)
            {
                _hoverBadge = hov;
                Cursor = hov ? Cursors.Hand : Cursors.SizeAll;
                Invalidate();
            }
            if (_dragging)
            {
                Point cur = Cursor.Position;
                int dx = cur.X - _dragStartScreen.X;
                int dy = cur.Y - _dragStartScreen.Y;
                if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3) _dragMoved = true;
                if (_dragMoved)
                {
                    Location = new Point(_dragStartForm.X + dx, _dragStartForm.Y + dy);
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverBadge)
            {
                _hoverBadge = false;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                ShowFluentContextMenu();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            bool wasMoved = _dragMoved;
            _dragging = false;
            _dragMoved = false;
            if (wasMoved)
            {
                ClampToWorkingArea();
                if (_onPositionSaved != null) _onPositionSaved(Left, Top);
            }
            else if (_badgeRect.Contains(e.Location))
            {
                if (_onSwitchPolicy != null) _onSwitchPolicy();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && !_badgeRect.Contains(e.Location))
            {
                if (_onOpenMonitor != null) _onOpenMonitor();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            GlassRender.RenderToDib(this, e.Graphics, delegate(Graphics g, int w, int h)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                bool dark = _p.IsDark;
                if (_acrylicActive)
                {
                    g.Clear(Color.Transparent);
                }
                else
                {
                    g.Clear(dark ? Color.FromArgb(24, 24, 28) : Color.FromArgb(244, 246, 250));
                }

                Rectangle outer = new Rectangle(0, 0, w - 1, h - 1);
                Color bgTint = dark ? Color.FromArgb(140, 20, 22, 26) : Color.FromArgb(190, 248, 250, 252);
                Color border = dark ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(34, 0, 0, 0);
                using (GraphicsPath gp = ThemeHelper.CreateRoundedRect(outer, S(8)))
                using (Brush bg = new SolidBrush(bgTint))
                using (Pen bp = new Pen(border, 1f))
                {
                    g.FillPath(bg, gp);
                    g.DrawPath(bp, gp);
                }

                Color textPrimary = dark ? Color.FromArgb(248, 249, 252) : Color.FromArgb(24, 24, 28);
                Color textMuted = dark ? Color.FromArgb(182, 186, 196) : Color.FromArgb(90, 96, 108);

                // Policy badge circle (clickable to switch policy)
                Color badgeCol = _statusOk && !_awayMode ? _policyColor : Color.FromArgb(120, 130, 145);
                if (_hoverBadge) badgeCol = ThemeHelper.Blend(badgeCol, Color.White, 0.18);
                using (Brush bb = new SolidBrush(badgeCol))
                    g.FillEllipse(bb, _badgeRect);
                Color fg = GlassRender.GetReadableForeground(badgeCol);
                using (Brush btb = new SolidBrush(fg))
                    IconFactory.DrawCenteredGlyph(
                        g,
                        _awayMode ? "—" : (_statusOk ? _badge : "?"),
                        ThemeHelper.DisplayFontName,
                        FontStyle.Bold,
                        Math.Max(8f, (_badge.Length > 1 ? 8.5f : 10.5f) * _s),
                        btb,
                        _badgeRect.X + _badgeRect.Width * 0.5f,
                        _badgeRect.Y + _badgeRect.Height * 0.5f);

                // Ping readout
                int px = _badgeRect.Right + S(8);
                int pingW = S(58);
                string pingTxt = _awayMode ? L.T("Away", "Вне") : PingMonitor.Format(_pingMs);
                Color pingCol = _awayMode ? textMuted : PingMonitor.LatencyColor(_pingMs, textMuted);
                int dot = S(6);
                using (Brush db = new SolidBrush(pingCol))
                    g.FillEllipse(db, px, (h - dot) / 2, dot, dot);
                using (Font pf = GlassRender.MakeUiFont(11.0f, _s, FontStyle.Bold))
                using (Brush pb = new SolidBrush(textPrimary))
                    g.DrawString(pingTxt, pf, pb, new RectangleF(px + S(9), 0, pingW - S(9), h), GlassRender.GetTrimFormat(StringAlignment.Near));

                // Divider
                int divX = px + pingW + S(2);
                using (Pen dp = new Pen(dark ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0), 1f))
                    g.DrawLine(dp, divX, S(9), divX, h - S(9));

                // Download / Upload speed
                int sx = divX + S(7);
                int halfW = (w - sx - S(8)) / 2;
                string rxTxt = "↓ " + FormatCompactRate(_rxRate);
                string txTxt = "↑ " + FormatCompactRate(_txRate);
                using (Font sf = GlassRender.MakeUiFont(10.5f, _s, FontStyle.Regular))
                using (Brush brx = new SolidBrush(Color.FromArgb(52, 211, 153)))
                using (Brush btx = new SolidBrush(Color.FromArgb(96, 165, 250)))
                {
                    g.DrawString(rxTxt, sf, brx, new RectangleF(sx, 0, halfW, h), GlassRender.GetTrimFormat(StringAlignment.Near));
                    g.DrawString(txTxt, sf, btx, new RectangleF(sx + halfW, 0, halfW, h), GlassRender.GetTrimFormat(StringAlignment.Near));
                }
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _menu != null && !_menu.IsDisposed)
            {
                try { _menu.CloseAll(); } catch { }
                _menu = null;
            }
            base.Dispose(disposing);
        }
    }
}
