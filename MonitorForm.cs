using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class MonitorForm : Form
    {
        private class HitRegion
        {
            public string Id;
            public Rectangle Rect;
            public Action OnClick;
        }

        private class CardSpec
        {
            public string Title;
            public string SubRight;
            public bool IsDefaultGw;
            public bool Connected;
            public WanSeries Series;
            public Rectangle Bounds;
        }

        private readonly AppConfig _cfg;
        private ThemePalette _p;
        private readonly Action _onRefresh;
        private readonly Action<int> _onRangeChanged;
        private readonly Action<bool> _onPinChanged;
        private SpeedTracker _speedTracker;
        private PingTracker _pingTracker;
        private PingTracker _routerPingTracker;
        private SystemStatsTracker _sysTracker;
        private PolicyEventTracker _policyEvents;
        private List<WanInfo> _wans;
        private bool _statusOk;
        private bool _awayMode;

        private readonly List<HitRegion> _hits = new List<HitRegion>();
        private readonly List<CardSpec> _wanCards = new List<CardSpec>();
        private Rectangle _headerDragRect;
        private Rectangle _pingCardRect;
        private Rectangle _sysCardRect;
        private Rectangle _btnCloseRect;
        private Rectangle _btnRefreshRect;
        private Rectangle _btnPinRect;
        private readonly Rectangle[] _rangeRects = new Rectangle[3];
        private readonly int[] _rangeSeconds = new int[] { 60, 300, 900 };
        private int _selectedRangeIdx = 1; // default: 5m

        private readonly Timer _redrawTimer;
        private bool _acrylicActive;
        private float _s = 1.0f;
        private Color _accentFill;
        private Color _accentFg;
        private string _hoverId = "";
        private string _pressId = "";
        private Point _mousePt = new Point(-999, -999);

        private const int BaseW = 720;
        private const int BasePad = 16;
        private int _formW;
        private int _formH;
        private int _pad;

        public MonitorForm(
            AppConfig cfg,
            SpeedTracker speedTracker,
            PingTracker pingTracker,
            SystemStatsTracker sysTracker,
            List<WanInfo> wans,
            bool statusOk,
            bool awayMode,
            Action onRefresh,
            PingTracker routerPingTracker = null,
            PolicyEventTracker policyEvents = null,
            Action<int> onRangeChanged = null,
            Action<bool> onPinChanged = null)
        {
            _cfg = cfg ?? new AppConfig();
            _speedTracker = speedTracker;
            _pingTracker = pingTracker;
            _routerPingTracker = routerPingTracker;
            _sysTracker = sysTracker;
            _policyEvents = policyEvents;
            _wans = wans != null ? new List<WanInfo>(wans) : new List<WanInfo>();
            _statusOk = statusOk;
            _awayMode = awayMode;
            _onRefresh = onRefresh;
            _onRangeChanged = onRangeChanged;
            _onPinChanged = onPinChanged;
            TopMost = _cfg.MonitorPinned;

            for (int i = 0; i < _rangeSeconds.Length; i++)
            {
                if (_rangeSeconds[i] == _cfg.MonitorWindowSec)
                    _selectedRangeIdx = i;
            }

            _p = ThemeHelper.GetPalette(true);
            _s = FluentNative.GetDpiScale(IntPtr.Zero);
            _accentFill = FluentNative.GetWin11AccentFill(_p.IsDark);
            _accentFg = GlassRender.GetReadableForeground(_accentFill);

            Text = L.T("Netcraze Monitor", "Мониторинг — Netcraze Profiles");
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            KeyPreview = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            try { Icon = IconFactory.LoadAppIcon(); } catch { }

            ComputeLayout();

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.F5 && _onRefresh != null) _onRefresh();
            };

            _redrawTimer = new Timer();
            _redrawTimer.Interval = 1000;
            _redrawTimer.Tick += (s, e) => { if (!IsDisposed) Invalidate(); };
            _redrawTimer.Start();

            FormClosed += (s, e) =>
            {
                _redrawTimer.Stop();
                _redrawTimer.Dispose();
            };
        }

        public int SelectedRangeSeconds
        {
            get { return _rangeSeconds[_selectedRangeIdx]; }
            set
            {
                for (int i = 0; i < _rangeSeconds.Length; i++)
                {
                    if (_rangeSeconds[i] == value)
                    {
                        _selectedRangeIdx = i;
                        Invalidate();
                        return;
                    }
                }
            }
        }

        public void RefreshTheme()
        {
            if (IsDisposed) return;
            _p = ThemeHelper.GetPalette(true);
            _accentFill = FluentNative.GetWin11AccentFill(_p.IsDark);
            _accentFg = GlassRender.GetReadableForeground(_accentFill);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            if (IsHandleCreated)
                _acrylicActive = FluentNative.TryEnableAcrylic(Handle, _p.IsDark);
            Invalidate();
        }

        public void UpdateTelemetry(
            SpeedTracker speedTracker,
            PingTracker pingTracker,
            SystemStatsTracker sysTracker,
            List<WanInfo> wans,
            bool statusOk,
            bool awayMode,
            PingTracker routerPingTracker = null,
            PolicyEventTracker policyEvents = null)
        {
            if (IsDisposed) return;
            _speedTracker = speedTracker;
            _pingTracker = pingTracker;
            if (routerPingTracker != null) _routerPingTracker = routerPingTracker;
            _sysTracker = sysTracker;
            if (policyEvents != null) _policyEvents = policyEvents;
            int prevWanCount = _wans != null ? _wans.Count : 0;
            _wans = wans != null ? new List<WanInfo>(wans) : new List<WanInfo>();
            _statusOk = statusOk;
            _awayMode = awayMode;
            if (_wans.Count != prevWanCount)
            {
                ComputeLayout();
            }
            Invalidate();
        }

        private int S(float v) { return (int)Math.Round(v * _s); }
        private float SF(float v) { return v * _s; }

        private Font MakeUiFont(float px96, FontStyle style) { return GlassRender.MakeUiFont(px96, _s, style); }
        private Font MakeDisplayFontPx(float px96, FontStyle style) { return GlassRender.MakeDisplayFontPx(px96, _s, style); }
        private Font MakeIconFontPx(float px96) { return GlassRender.MakeIconFontPx(px96, _s); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            float winScale = FluentNative.GetDpiScale(Handle);
            if (Math.Abs(winScale - _s) > 0.02f)
            {
                _s = winScale;
                ComputeLayout();
            }
            _acrylicActive = FluentNative.TryEnableAcrylic(Handle, _p.IsDark);
        }

        private void BuildWanCardSpecs()
        {
            _wanCards.Clear();
            List<WanInfo> wans = _wans ?? new List<WanInfo>();
            int count = wans.Count;

            if (count == 0)
            {
                WanSeries tot = _speedTracker != null ? _speedTracker.GetTotalSeries() : null;
                _wanCards.Add(new CardSpec
                {
                    Title = L.T("All providers", "Все провайдеры"),
                    SubRight = _awayMode ? L.T("away", "вне дома") : L.T("waiting...", "ожидание..."),
                    Connected = _statusOk && !_awayMode,
                    Series = tot
                });
                return;
            }

            // For 3 WANs (or odd >= 3), include Total first so we get a perfectly balanced 2x2 grid.
            if (count >= 3 && (count % 2 == 1))
            {
                WanSeries tot = _speedTracker != null ? _speedTracker.GetTotalSeries() : null;
                int online = 0;
                for (int i = 0; i < wans.Count; i++) { if (wans[i].Connected) online++; }
                _wanCards.Add(new CardSpec
                {
                    Title = L.T("All providers", "Все провайдеры"),
                    SubRight = online + "/" + count + L.T(" online", " онлайн"),
                    IsDefaultGw = false,
                    Connected = online > 0,
                    Series = tot
                });
            }

            int maxCards = 6;
            for (int i = 0; i < wans.Count && _wanCards.Count < maxCards; i++)
            {
                WanInfo w = wans[i];
                WanSeries ws = _speedTracker != null ? _speedTracker.GetSeries(w.Id) : null;
                string sub;
                if (w.Connected) sub = string.IsNullOrWhiteSpace(w.Ip) ? L.T("online", "онлайн") : w.Ip;
                else if (w.Link) sub = L.T("no IP", "нет IP");
                else sub = L.T("offline", "нет связи");

                _wanCards.Add(new CardSpec
                {
                    Title = w.DisplayName,
                    SubRight = sub,
                    IsDefaultGw = w.IsDefaultGw,
                    Connected = w.Connected,
                    Series = ws
                });
            }
        }

        private void ComputeLayout()
        {
            _hits.Clear();
            BuildWanCardSpecs();

            _formW = S(BaseW);
            _pad = S(BasePad);
            int innerW = _formW - _pad * 2;
            int gap = S(12);

            int headerH = S(58);
            _headerDragRect = new Rectangle(0, 0, _formW, headerH);

            // Right-side header controls
            int closeW = S(34);
            int closeH = S(30);
            _btnCloseRect = new Rectangle(_formW - _pad - closeW, (headerH - closeH) / 2, closeW, closeH);
            _hits.Add(new HitRegion
            {
                Id = "close",
                Rect = _btnCloseRect,
                OnClick = () => Close()
            });

            int refW = S(30);
            _btnRefreshRect = new Rectangle(_btnCloseRect.Left - S(6) - refW, (headerH - closeH) / 2, refW, closeH);
            _hits.Add(new HitRegion
            {
                Id = "refresh",
                Rect = _btnRefreshRect,
                OnClick = () => { if (_onRefresh != null) _onRefresh(); }
            });

            _btnPinRect = new Rectangle(_btnRefreshRect.Left - S(4) - refW, (headerH - closeH) / 2, refW, closeH);
            _hits.Add(new HitRegion
            {
                Id = "pin",
                Rect = _btnPinRect,
                OnClick = () =>
                {
                    TopMost = !TopMost;
                    _cfg.MonitorPinned = TopMost;
                    if (_onPinChanged != null) _onPinChanged(TopMost);
                    Invalidate();
                }
            });

            // Range segmented pills (1m / 5m / 15m)
            int pillW = S(44);
            int pillH = S(26);
            int pillGap = S(4);
            int segPad = S(3);
            int segTotalW = pillW * 3 + pillGap * 2 + segPad * 2;
            int segX = _btnPinRect.Left - S(12) - segTotalW;
            int segY = (headerH - (pillH + segPad * 2)) / 2;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Rectangle rr = new Rectangle(segX + segPad + i * (pillW + pillGap), segY + segPad, pillW, pillH);
                _rangeRects[i] = rr;
                _hits.Add(new HitRegion
                {
                    Id = "range_" + i,
                    Rect = rr,
                    OnClick = () =>
                    {
                        _selectedRangeIdx = idx;
                        _cfg.MonitorWindowSec = _rangeSeconds[idx];
                        if (_onRangeChanged != null) _onRangeChanged(_rangeSeconds[idx]);
                        Invalidate();
                    }
                });
            }

            int y = headerH + S(4);

            // WAN provider cards grid
            int wanCount = _wanCards.Count;
            int cols = wanCount <= 1 ? 1 : 2;
            int wanCardH = wanCount <= 2 ? S(162) : S(148);
            int colW = (innerW - gap * (cols - 1)) / cols;
            for (int i = 0; i < wanCount; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int cw = (col == cols - 1) ? (innerW - col * (colW + gap)) : colW;
                _wanCards[i].Bounds = new Rectangle(_pad + col * (colW + gap), y + row * (wanCardH + gap), cw, wanCardH);
            }
            int wanRows = (wanCount + cols - 1) / cols;
            y += wanRows * wanCardH + Math.Max(0, wanRows - 1) * gap + gap;

            // Bottom row: Ping (left) + Router CPU & RAM (right)
            int bottomH = S(162);
            int halfW = (innerW - gap) / 2;
            _pingCardRect = new Rectangle(_pad, y, halfW, bottomH);
            _sysCardRect = new Rectangle(_pad + halfW + gap, y, innerW - halfW - gap, bottomH);
            y += bottomH + _pad;

            _formH = y;
            ClientSize = new Size(_formW, _formH);
        }

        private HitRegion HitTest(Point pt)
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                if (_hits[i].Rect.Contains(pt)) return _hits[i];
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point prevPt = _mousePt;
            _mousePt = e.Location;
            HitRegion h = HitTest(e.Location);
            string id = h != null ? h.Id : "";
            bool inCard = _pingCardRect.Contains(e.Location) || _sysCardRect.Contains(e.Location);
            if (!inCard)
            {
                for (int i = 0; i < _wanCards.Count; i++)
                {
                    if (_wanCards[i].Bounds.Contains(e.Location)) { inCard = true; break; }
                }
            }
            if (id != _hoverId)
            {
                _hoverId = id;
                Cursor = string.IsNullOrEmpty(id) ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
            else if (inCard && prevPt != _mousePt)
            {
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _mousePt = new Point(-999, -999);
            if (!string.IsNullOrEmpty(_hoverId) || !string.IsNullOrEmpty(_pressId))
            {
                _hoverId = "";
                _pressId = "";
                Cursor = Cursors.Default;
            }
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            HitRegion h = HitTest(e.Location);
            if (h != null)
            {
                _pressId = h.Id;
                Invalidate();
            }
            else if (_headerDragRect.Contains(e.Location))
            {
                FluentNative.ReleaseCapture();
                FluentNative.SendMessage(Handle, FluentNative.WM_NCLBUTTONDOWN, FluentNative.HTCAPTION, 0);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            HitRegion h = HitTest(e.Location);
            string id = h != null ? h.Id : "";
            string prev = _pressId;
            _pressId = "";
            Invalidate();
            if (h != null && id == prev && h.OnClick != null)
            {
                h.OnClick();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Rendered completely inside OnPaint via 32-bit DIB BitBlt
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            GlassRender.RenderToDib(this, e.Graphics, delegate(Graphics g, int w, int h)
            {
                DrawSurface(g, w, h, _acrylicActive);
            });
        }

        public Bitmap RenderPreviewBitmap(bool simulateGlassDarkTint)
        {
            return GlassRender.RenderPreview(
                ClientSize,
                _p.IsDark,
                simulateGlassDarkTint,
                Color.FromArgb(255, 18, 42, 70),
                Color.FromArgb(255, 34, 24, 54),
                DrawSurface);
        }

        private void DrawSurface(Graphics g, int w, int h, bool acrylic)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            bool dark = _p.IsDark;
            if (acrylic) g.Clear(Color.Transparent);
            else g.Clear(_p.Back);

            Color cardFill = dark ? Color.FromArgb(16, 255, 255, 255) : Color.FromArgb(182, 255, 255, 255);
            Color cardBorderTop = dark ? Color.FromArgb(32, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
            Color cardBorder = dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0);
            Color dividerCol = dark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0);
            Color segBg = dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0);
            Color hovBg = dark ? Color.FromArgb(32, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
            Color pressBg = dark ? Color.FromArgb(12, 255, 255, 255) : Color.FromArgb(38, 0, 0, 0);
            Color textPrimary = dark ? Color.FromArgb(250, 250, 252) : Color.FromArgb(24, 24, 26);
            Color textMuted = dark ? Color.FromArgb(190, 194, 202) : Color.FromArgb(90, 94, 102);

            DateTime nowUtc = DateTime.UtcNow;
            TimeSpan window = TimeSpan.FromSeconds(_rangeSeconds[_selectedRangeIdx]);
            string rangeLabel = _selectedRangeIdx == 0 ? L.T("1m", "1 м") : (_selectedRangeIdx == 1 ? L.T("5m", "5 м") : L.T("15m", "15 м"));

            // 1. Header bar
            Rectangle iconBox = new Rectangle(_pad, S(13), S(32), S(32));
            using (GraphicsPath ip = ThemeHelper.CreateRoundedRect(iconBox, S(8)))
            using (Brush ibg = new SolidBrush(Color.FromArgb(dark ? 44 : 28, _accentFill.R, _accentFill.G, _accentFill.B)))
            using (Pen irim = new Pen(Color.FromArgb(dark ? 82 : 54, _accentFill.R, _accentFill.G, _accentFill.B), 1f))
            {
                g.FillPath(ibg, ip);
                g.DrawPath(irim, ip);
            }
            if (ThemeHelper.HasIconFont)
            {
                using (Font icf = MakeIconFontPx(15f))
                using (Brush ib = new SolidBrush(_accentFill))
                    g.DrawString(FluentGlyphs.Chart, icf, ib, iconBox, MakeCenterFormat());
            }

            string title = L.T("Monitoring", "Мониторинг");
            string subtitle;
            if (_awayMode) subtitle = L.T("Away from home network — paused", "Вне домашней сети — опрос приостановлен");
            else if (_sysTracker != null && _sysTracker.HasData)
            {
                string model = !string.IsNullOrEmpty(_sysTracker.Model) ? _sysTracker.Model : (!string.IsNullOrEmpty(_sysTracker.Hostname) ? _sysTracker.Hostname : L.T("Router", "Роутер"));
                subtitle = model;
                if (_sysTracker.UptimeSec > 0)
                    subtitle += " · " + L.T("uptime ", "аптайм ") + TelemetryFormat.FormatUptime(_sysTracker.UptimeSec);
            }
            else if (_statusOk) subtitle = L.T("Live · 2s refresh", "Онлайн · обновление каждые 2 с");
            else subtitle = L.T("Disconnected from router", "Нет связи с роутером");

            int maxTitleW = Math.Max(S(120), _rangeRects[0].Left - (_pad + S(44)) - S(16));
            using (Font tf = MakeDisplayFontPx(15.5f, FontStyle.Bold))
            using (Brush tb = new SolidBrush(textPrimary))
                g.DrawString(title, tf, tb, new RectangleF(_pad + S(42), S(10), maxTitleW, S(21)), MakeTrimFormat(StringAlignment.Near));
            using (Font sf = MakeUiFont(11.0f, FontStyle.Regular))
            using (Brush sb = new SolidBrush(textMuted))
                g.DrawString(subtitle, sf, sb, new RectangleF(_pad + S(42), S(30), maxTitleW, S(17)), MakeTrimFormat(StringAlignment.Near));

            // Segmented time range selector (1m / 5m / 15m)
            Rectangle segOuter = new Rectangle(_rangeRects[0].Left - S(3), _rangeRects[0].Top - S(3), (_rangeRects[2].Right - _rangeRects[0].Left) + S(6), _rangeRects[0].Height + S(6));
            DrawElevatedGlassCard(g, segOuter, S(7), segBg, cardBorderTop, cardBorder);
            string[] rLabels = new string[] { L.T("1m", "1 м"), L.T("5m", "5 м"), L.T("15m", "15 м") };
            for (int i = 0; i < 3; i++)
            {
                bool active = i == _selectedRangeIdx;
                string hid = "range_" + i;
                bool hov = _hoverId == hid;
                Rectangle rr = _rangeRects[i];
                if (active)
                {
                    using (GraphicsPath rp = ThemeHelper.CreateRoundedRect(rr, S(5)))
                    using (Brush rb = new SolidBrush(_accentFill))
                        g.FillPath(rb, rp);
                }
                else if (hov)
                {
                    using (GraphicsPath rp = ThemeHelper.CreateRoundedRect(rr, S(5)))
                    using (Brush rb = new SolidBrush(hovBg))
                        g.FillPath(rb, rp);
                }
                using (Font rf = MakeUiFont(11.0f, active ? FontStyle.Bold : FontStyle.Regular))
                using (Brush tb = new SolidBrush(active ? _accentFg : (hov ? textPrimary : textMuted)))
                    g.DrawString(rLabels[i], rf, tb, rr, MakeCenterFormat());
            }

            // Pin button (Always on top)
            if (TopMost || _hoverId == "pin" || _pressId == "pin")
            {
                Color pBg = TopMost ? Color.FromArgb(46, _accentFill.R, _accentFill.G, _accentFill.B) : (_pressId == "pin" ? pressBg : hovBg);
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(_btnPinRect, S(6)))
                using (Brush hb = new SolidBrush(pBg))
                    g.FillPath(hb, hp);
            }
            if (ThemeHelper.HasIconFont)
            {
                Color pFg = TopMost ? _accentFill : (_hoverId == "pin" ? textPrimary : textMuted);
                using (Font icf = MakeIconFontPx(12.0f))
                using (Brush ib = new SolidBrush(pFg))
                    g.DrawString(TopMost ? FluentGlyphs.Unpin : FluentGlyphs.Pin, icf, ib, _btnPinRect, MakeCenterFormat());
            }

            // Refresh button
            if (_hoverId == "refresh" || _pressId == "refresh")
            {
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(_btnRefreshRect, S(6)))
                using (Brush hb = new SolidBrush(_pressId == "refresh" ? pressBg : hovBg))
                    g.FillPath(hb, hp);
            }
            if (ThemeHelper.HasIconFont)
            {
                using (Font icf = MakeIconFontPx(12.5f))
                using (Brush ib = new SolidBrush(_hoverId == "refresh" ? textPrimary : textMuted))
                    g.DrawString(FluentGlyphs.Refresh, icf, ib, _btnRefreshRect, MakeCenterFormat());
            }

            // Close button (red hover tint like Win11)
            if (_hoverId == "close" || _pressId == "close")
            {
                Color cBg = _pressId == "close" ? Color.FromArgb(200, 196, 43, 28) : Color.FromArgb(230, 196, 43, 28);
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(_btnCloseRect, S(6)))
                using (Brush hb = new SolidBrush(cBg))
                    g.FillPath(hb, hp);
            }
            if (ThemeHelper.HasIconFont)
            {
                using (Font icf = MakeIconFontPx(11.0f))
                using (Brush ib = new SolidBrush(_hoverId == "close" ? Color.White : textMuted))
                    g.DrawString(FluentGlyphs.Close, icf, ib, _btnCloseRect, MakeCenterFormat());
            }

            // 2. WAN Provider Cards
            for (int i = 0; i < _wanCards.Count; i++)
            {
                DrawWanCard(g, _wanCards[i], nowUtc, window, rangeLabel, dark, cardFill, cardBorderTop, cardBorder, dividerCol, textPrimary, textMuted);
            }

            // 3. Ping / Latency Card
            DrawPingCard(g, _pingCardRect, nowUtc, window, rangeLabel, dark, cardFill, cardBorderTop, cardBorder, dividerCol, textPrimary, textMuted);

            // 4. Router CPU & RAM Card
            DrawSystemCard(g, _sysCardRect, nowUtc, window, rangeLabel, dark, cardFill, cardBorderTop, cardBorder, dividerCol, textPrimary, textMuted);

            if (!acrylic)
            {
                using (Pen op = new Pen(_p.Border, 1f))
                    g.DrawRectangle(op, 0, 0, w - 1, h - 1);
            }
        }

        private void DrawWanCard(
            Graphics g,
            CardSpec spec,
            DateTime nowUtc,
            TimeSpan window,
            string rangeLabel,
            bool dark,
            Color cardFill,
            Color cardBorderTop,
            Color cardBorder,
            Color dividerCol,
            Color textPrimary,
            Color textMuted)
        {
            Rectangle r = spec.Bounds;
            DrawElevatedGlassCard(g, r, S(9), cardFill, cardBorderTop, cardBorder);

            Color rxCol = dark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(5, 150, 105);
            Color txCol = dark ? Color.FromArgb(96, 165, 250) : Color.FromArgb(37, 99, 235);
            Color dotCol = spec.Connected
                ? (spec.IsDefaultGw ? rxCol : txCol)
                : Color.FromArgb(248, 113, 113);

            int padX = S(13);
            int dotSz = S(7);
            using (Brush db = new SolidBrush(dotCol))
                g.FillEllipse(db, r.Left + padX, r.Top + S(15), dotSz, dotSz);

            float nameX = r.Left + padX + S(13);
            float rightReserve = S(104);
            using (Font nf = MakeDisplayFontPx(12.8f, FontStyle.Bold))
            using (Brush nb = new SolidBrush(spec.Connected ? textPrimary : textMuted))
            {
                SizeF sz = g.MeasureString(spec.Title, nf);
                float maxW = Math.Max(S(40), r.Width - padX * 2 - S(13) - rightReserve);
                g.DrawString(spec.Title, nf, nb, new RectangleF(nameX, r.Top + S(8), maxW, S(20)), MakeTrimFormat(StringAlignment.Near));
                if (spec.IsDefaultGw && ThemeHelper.HasIconFont)
                {
                    float sx = Math.Min(nameX + sz.Width + S(2), nameX + maxW - S(13));
                    using (Font sf = MakeIconFontPx(10.0f))
                    using (Brush sb = new SolidBrush(Color.FromArgb(245, 185, 66)))
                        g.DrawString(FluentGlyphs.Star, sf, sb, new RectangleF(sx, r.Top + S(8), S(13), S(20)), MakeCenterFormat());
                }
            }

            using (Font subf = MakeUiFont(10.5f, FontStyle.Regular))
            using (Brush subb = new SolidBrush(textMuted))
                g.DrawString(spec.SubRight, subf, subb, new RectangleF(r.Right - padX - rightReserve, r.Top + S(8), rightReserve, S(20)), MakeTrimFormat(StringAlignment.Far));

            WanSeries ws = spec.Series;
            bool hasSpd = ws != null && ws.HasSpeed;
            string rxTxt = hasSpd ? ("↓ " + SpeedTracker.FormatSpeed(ws.RxRate)) : "↓ —";
            string txTxt = hasSpd ? ("↑ " + SpeedTracker.FormatSpeed(ws.TxRate)) : "↑ —";
            using (Font mf = MakeUiFont(11.3f, FontStyle.Bold))
            {
                using (Brush br = new SolidBrush(rxCol))
                    g.DrawString(rxTxt, mf, br, new RectangleF(r.Left + padX, r.Top + S(29), r.Width / 2 - padX, S(16)), MakeTrimFormat(StringAlignment.Near));
                using (Brush bt = new SolidBrush(txCol))
                    g.DrawString(txTxt, mf, bt, new RectangleF(r.Left + r.Width / 2, r.Top + S(29), r.Width / 2 - padX, S(16)), MakeTrimFormat(StringAlignment.Far));
            }

            Rectangle chart = new Rectangle(r.Left + padX, r.Top + S(50), r.Width - padX * 2, Math.Max(S(32), r.Height - S(86)));
            DrawGrid(g, chart, dividerCol);

            List<RatePoint> pts = ws != null ? ws.GetWindow(nowUtc, window) : new List<RatePoint>();
            double maxVal = 10240.0;
            double winPeak = WanSeries.GetWindowPeak(pts);
            if (winPeak > maxVal) maxVal = winPeak;
            maxVal *= 1.15;

            if (pts.Count >= 2)
            {
                DrawTimedArea(g, chart, nowUtc, window, pts, true, maxVal, txCol, 28, SF(1.6f));
                DrawTimedArea(g, chart, nowUtc, window, pts, false, maxVal, rxCol, 48, SF(1.8f));
                if (_policyEvents != null)
                    GlassRender.DrawPolicyEventMarkers(g, chart, nowUtc, window, _policyEvents.GetWindow(nowUtc, window), _s, true);

                string scaleTxt = SpeedTracker.FormatSpeed(maxVal / 1.15);
                using (Font lf = MakeUiFont(9.5f, FontStyle.Regular))
                using (Brush lb = new SolidBrush(Color.FromArgb(165, textMuted.R, textMuted.G, textMuted.B)))
                    g.DrawString(scaleTxt, lf, lb, new RectangleF(chart.Left + S(2), chart.Top - S(1), S(90), S(13)), MakeTrimFormat(StringAlignment.Near));

                if (chart.Contains(_mousePt))
                {
                    DateTime startUtc = nowUtc - window;
                    double frac = (_mousePt.X - chart.Left) / (double)Math.Max(1, chart.Width);
                    DateTime targetUtc = startUtc.AddSeconds(frac * window.TotalSeconds);
                    RatePoint nearest = pts[0];
                    double bestDiff = Math.Abs((pts[0].Utc - targetUtc).TotalSeconds);
                    for (int i = 1; i < pts.Count; i++)
                    {
                        double d = Math.Abs((pts[i].Utc - targetUtc).TotalSeconds);
                        if (d < bestDiff) { bestDiff = d; nearest = pts[i]; }
                    }
                    double t = (nearest.Utc - startUtc).TotalSeconds / Math.Max(1.0, window.TotalSeconds);
                    float hx = chart.Left + (float)(Math.Max(0, Math.Min(1, t)) * chart.Width);
                    float hy = chart.Bottom - (float)(Math.Max(0, Math.Min(1, nearest.Rx / maxVal)) * (chart.Height - 2));
                    GlassRender.DrawChartTooltip(
                        g, chart, hx, hy,
                        "↓ " + SpeedTracker.FormatSpeed(nearest.Rx) + "   ↑ " + SpeedTracker.FormatSpeed(nearest.Tx),
                        nearest.Utc.ToLocalTime().ToString("HH:mm:ss"),
                        dark, _s);
                }
            }
            else
            {
                string waitTxt = spec.Connected ? L.T("collecting samples...", "сбор статистики...") : L.T("offline", "нет связи");
                using (Font wf = MakeUiFont(10.5f, FontStyle.Regular))
                using (Brush wb = new SolidBrush(textMuted))
                    g.DrawString(waitTxt, wf, wb, chart, MakeCenterFormat());
            }

            // Footer stats line
            int fy = r.Bottom - S(26);
            using (Pen dp = new Pen(dividerCol, 1f))
                g.DrawLine(dp, r.Left + padX, fy, r.Right - padX, fy);

            string peakStr = L.T("Peak: ", "Пик: ") + (winPeak > 0 ? SpeedTracker.FormatSpeed(winPeak) : "—");
            string sessStr = ws != null && (ws.SessionRxBytes > 0 || ws.SessionTxBytes > 0)
                ? ("↓ " + TelemetryFormat.FormatBytes(ws.SessionRxBytes) + "  ↑ " + TelemetryFormat.FormatBytes(ws.SessionTxBytes))
                : ("-" + rangeLabel + " → " + L.T("now", "сейчас"));

            using (Font ff = MakeUiFont(10.0f, FontStyle.Regular))
            using (Brush fb = new SolidBrush(textMuted))
            {
                g.DrawString(peakStr, ff, fb, new RectangleF(r.Left + padX, fy + S(2), r.Width / 2 - padX, S(22)), MakeTrimFormat(StringAlignment.Near));
                g.DrawString(sessStr, ff, fb, new RectangleF(r.Left + r.Width / 2 - S(14), fy + S(2), r.Width / 2 - padX + S(14), S(22)), MakeTrimFormat(StringAlignment.Far));
            }
        }

        private void DrawPingCard(
            Graphics g,
            Rectangle r,
            DateTime nowUtc,
            TimeSpan window,
            string rangeLabel,
            bool dark,
            Color cardFill,
            Color cardBorderTop,
            Color cardBorder,
            Color dividerCol,
            Color textPrimary,
            Color textMuted)
        {
            DrawElevatedGlassCard(g, r, S(9), cardFill, cardBorderTop, cardBorder);
            int padX = S(13);

            string host = string.IsNullOrWhiteSpace(_cfg.PingHost) ? "1.1.1.1" : _cfg.PingHost.Trim();
            PingStats st = _pingTracker != null ? _pingTracker.GetStats(nowUtc, window) : new PingStats();
            Color lineCol = st.CurrentMs != int.MinValue
                ? PingMonitor.LatencyColor(st.CurrentMs, dark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(5, 150, 105))
                : (dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6));
            if (lineCol == textMuted) lineCol = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);

            using (Font nf = MakeDisplayFontPx(12.8f, FontStyle.Bold))
            using (Brush nb = new SolidBrush(textPrimary))
                g.DrawString(L.T("Ping / Latency", "Пинг и потери"), nf, nb, new RectangleF(r.Left + padX, r.Top + S(8), r.Width - S(120), S(20)), MakeTrimFormat(StringAlignment.Near));

            using (Font hf = MakeUiFont(10.5f, FontStyle.Regular))
            using (Brush hb = new SolidBrush(textMuted))
                g.DrawString(host, hf, hb, new RectangleF(r.Right - padX - S(110), r.Top + S(8), S(110), S(20)), MakeTrimFormat(StringAlignment.Far));

            string curTxt = (st.CurrentMs != int.MinValue) ? PingMonitor.Format(st.CurrentMs) : "—";
            if (_routerPingTracker != null && _routerPingTracker.CurrentMs >= 0)
                curTxt += "  (" + L.T("gw ", "роут. ") + _routerPingTracker.CurrentMs + L.T("ms", "мс") + ")";
            using (Font cf = MakeUiFont(11.3f, FontStyle.Bold))
            using (Brush cb = new SolidBrush(lineCol))
                g.DrawString(curTxt, cf, cb, new RectangleF(r.Left + padX, r.Top + S(29), r.Width * 0.65f, S(16)), MakeTrimFormat(StringAlignment.Near));

            string lossTxt = st.TotalSamples > 0
                ? (L.T("loss ", "потери ") + st.LossPct.ToString("0.#", CultureInfo.InvariantCulture) + "%")
                : ("-" + rangeLabel);
            Color lossCol = st.LossPct > 0 ? Color.FromArgb(248, 113, 113) : textMuted;
            using (Font lf = MakeUiFont(10.5f, st.LossPct > 0 ? FontStyle.Bold : FontStyle.Regular))
            using (Brush lb = new SolidBrush(lossCol))
                g.DrawString(lossTxt, lf, lb, new RectangleF(r.Left + r.Width * 0.62f, r.Top + S(29), r.Width * 0.38f - padX, S(16)), MakeTrimFormat(StringAlignment.Far));

            Rectangle chart = new Rectangle(r.Left + padX, r.Top + S(50), r.Width - padX * 2, Math.Max(S(36), r.Height - S(86)));
            DrawGrid(g, chart, dividerCol);

            List<PingPoint> pts = _pingTracker != null ? _pingTracker.GetWindow(nowUtc, window) : new List<PingPoint>();
            if (pts.Count >= 2)
            {
                double maxMs = Math.Max(50.0, st.MaxMs * 1.2);
                DrawPingChart(g, chart, nowUtc, window, pts, maxMs, lineCol, SF(1.8f));
                if (_policyEvents != null)
                    GlassRender.DrawPolicyEventMarkers(g, chart, nowUtc, window, _policyEvents.GetWindow(nowUtc, window), _s, true);

                string scaleTxt = ((int)Math.Round(maxMs)) + L.T(" ms", " мс");
                using (Font lf = MakeUiFont(9.5f, FontStyle.Regular))
                using (Brush lb = new SolidBrush(Color.FromArgb(165, textMuted.R, textMuted.G, textMuted.B)))
                    g.DrawString(scaleTxt, lf, lb, new RectangleF(chart.Left + S(2), chart.Top - S(1), S(80), S(13)), MakeTrimFormat(StringAlignment.Near));

                if (chart.Contains(_mousePt))
                {
                    DateTime startUtc = nowUtc - window;
                    double frac = (_mousePt.X - chart.Left) / (double)Math.Max(1, chart.Width);
                    DateTime targetUtc = startUtc.AddSeconds(frac * window.TotalSeconds);
                    PingPoint nearest = pts[0];
                    double bestDiff = Math.Abs((pts[0].Utc - targetUtc).TotalSeconds);
                    for (int i = 1; i < pts.Count; i++)
                    {
                        double d = Math.Abs((pts[i].Utc - targetUtc).TotalSeconds);
                        if (d < bestDiff) { bestDiff = d; nearest = pts[i]; }
                    }
                    double t = (nearest.Utc - startUtc).TotalSeconds / Math.Max(1.0, window.TotalSeconds);
                    float hx = chart.Left + (float)(Math.Max(0, Math.Min(1, t)) * chart.Width);
                    float hy = nearest.Ms < 0 ? chart.Top + S(4) : chart.Bottom - (float)(Math.Max(0, Math.Min(1, nearest.Ms / maxMs)) * (chart.Height - 2));
                    string val = nearest.Ms < 0 ? L.T("timeout (loss)", "таймаут (потеря)") : (nearest.Ms + L.T(" ms", " мс"));
                    GlassRender.DrawChartTooltip(g, chart, hx, hy, val, nearest.Utc.ToLocalTime().ToString("HH:mm:ss"), dark, _s);
                }
            }
            else
            {
                using (Font wf = MakeUiFont(10.5f, FontStyle.Regular))
                using (Brush wb = new SolidBrush(textMuted))
                    g.DrawString(L.T("collecting ping...", "сбор пинга..."), wf, wb, chart, MakeCenterFormat());
            }

            int fy = r.Bottom - S(26);
            using (Pen dp = new Pen(dividerCol, 1f))
                g.DrawLine(dp, r.Left + padX, fy, r.Right - padX, fy);

            string summary = st.HasData && st.MaxMs > 0
                ? (L.T("min ", "мин ") + st.MinMs + " · " + L.T("avg ", "сред ") + st.AvgMs + " · " + L.T("max ", "макс ") + st.MaxMs +
                   " · " + L.T("jit ", "джит ") + st.JitterMs + L.T(" ms", " мс"))
                : L.T("waiting for samples...", "ожидание замеров...");
            using (Font ff = MakeUiFont(10.0f, FontStyle.Regular))
            using (Brush fb = new SolidBrush(textMuted))
                g.DrawString(summary, ff, fb, new RectangleF(r.Left + padX, fy + S(2), r.Width - padX * 2, S(22)), MakeTrimFormat(StringAlignment.Near));
        }

        private void DrawSystemCard(
            Graphics g,
            Rectangle r,
            DateTime nowUtc,
            TimeSpan window,
            string rangeLabel,
            bool dark,
            Color cardFill,
            Color cardBorderTop,
            Color cardBorder,
            Color dividerCol,
            Color textPrimary,
            Color textMuted)
        {
            DrawElevatedGlassCard(g, r, S(9), cardFill, cardBorderTop, cardBorder);
            int padX = S(13);

            Color cpuCol = dark ? Color.FromArgb(167, 139, 250) : Color.FromArgb(124, 58, 237);
            Color ramCol = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);

            using (Font nf = MakeDisplayFontPx(12.8f, FontStyle.Bold))
            using (Brush nb = new SolidBrush(textPrimary))
                g.DrawString(L.T("Router CPU & RAM", "CPU и RAM роутера"), nf, nb, new RectangleF(r.Left + padX, r.Top + S(8), r.Width - S(116), S(20)), MakeTrimFormat(StringAlignment.Near));

            string upTxt = (_sysTracker != null && _sysTracker.UptimeSec > 0)
                ? ("↑ " + TelemetryFormat.FormatUptime(_sysTracker.UptimeSec))
                : ("-" + rangeLabel);
            using (Font uf = MakeUiFont(10.5f, FontStyle.Regular))
            using (Brush ub = new SolidBrush(textMuted))
                g.DrawString(upTxt, uf, ub, new RectangleF(r.Right - padX - S(104), r.Top + S(8), S(104), S(20)), MakeTrimFormat(StringAlignment.Far));

            bool hasSys = _sysTracker != null && _sysTracker.HasData;
            string cpuTxt = hasSys ? ("CPU " + Math.Round(_sysTracker.CpuPct).ToString(CultureInfo.InvariantCulture) + "%") : "CPU —";
            string ramTxt = hasSys ? ("RAM " + Math.Round(_sysTracker.RamPct).ToString(CultureInfo.InvariantCulture) + "%") : "RAM —";
            using (Font mf = MakeUiFont(11.3f, FontStyle.Bold))
            {
                using (Brush bc = new SolidBrush(cpuCol))
                    g.DrawString(cpuTxt, mf, bc, new RectangleF(r.Left + padX, r.Top + S(29), r.Width / 2 - padX, S(16)), MakeTrimFormat(StringAlignment.Near));
                using (Brush br = new SolidBrush(ramCol))
                    g.DrawString(ramTxt, mf, br, new RectangleF(r.Left + r.Width / 2, r.Top + S(29), r.Width / 2 - padX, S(16)), MakeTrimFormat(StringAlignment.Far));
            }

            Rectangle chart = new Rectangle(r.Left + padX, r.Top + S(50), r.Width - padX * 2, Math.Max(S(36), r.Height - S(86)));
            DrawGrid(g, chart, dividerCol);

            List<SysPoint> pts = _sysTracker != null ? _sysTracker.GetWindow(nowUtc, window) : new List<SysPoint>();
            if (pts.Count >= 2)
            {
                DrawSysArea(g, chart, nowUtc, window, pts, true, ramCol, 28, SF(1.6f));
                DrawSysArea(g, chart, nowUtc, window, pts, false, cpuCol, 46, SF(1.8f));
                if (_policyEvents != null)
                    GlassRender.DrawPolicyEventMarkers(g, chart, nowUtc, window, _policyEvents.GetWindow(nowUtc, window), _s, false);

                using (Font lf = MakeUiFont(9.5f, FontStyle.Regular))
                using (Brush lb = new SolidBrush(Color.FromArgb(165, textMuted.R, textMuted.G, textMuted.B)))
                    g.DrawString("100%", lf, lb, new RectangleF(chart.Left + S(2), chart.Top - S(1), S(45), S(13)), MakeTrimFormat(StringAlignment.Near));

                if (chart.Contains(_mousePt))
                {
                    DateTime startUtc = nowUtc - window;
                    double frac = (_mousePt.X - chart.Left) / (double)Math.Max(1, chart.Width);
                    DateTime targetUtc = startUtc.AddSeconds(frac * window.TotalSeconds);
                    SysPoint nearest = pts[0];
                    double bestDiff = Math.Abs((pts[0].Utc - targetUtc).TotalSeconds);
                    for (int i = 1; i < pts.Count; i++)
                    {
                        double d = Math.Abs((pts[i].Utc - targetUtc).TotalSeconds);
                        if (d < bestDiff) { bestDiff = d; nearest = pts[i]; }
                    }
                    double t = (nearest.Utc - startUtc).TotalSeconds / Math.Max(1.0, window.TotalSeconds);
                    float hx = chart.Left + (float)(Math.Max(0, Math.Min(1, t)) * chart.Width);
                    float hy = chart.Bottom - (float)(Math.Max(0, Math.Min(1, nearest.CpuPct / 100.0)) * (chart.Height - 2));
                    GlassRender.DrawChartTooltip(
                        g, chart, hx, hy,
                        "CPU " + Math.Round(nearest.CpuPct) + "%   RAM " + Math.Round(nearest.RamPct) + "%",
                        nearest.Utc.ToLocalTime().ToString("HH:mm:ss"),
                        dark, _s);
                }
            }
            else
            {
                string waitMsg = hasSys ? L.T("collecting samples...", "сбор статистики...") : L.T("waiting for /rci/show/system...", "ожидание данных роутера...");
                using (Font wf = MakeUiFont(10.5f, FontStyle.Regular))
                using (Brush wb = new SolidBrush(textMuted))
                    g.DrawString(waitMsg, wf, wb, chart, MakeCenterFormat());
            }

            int fy = r.Bottom - S(26);
            using (Pen dp = new Pen(dividerCol, 1f))
                g.DrawLine(dp, r.Left + padX, fy, r.Right - padX, fy);

            string memInfo = (hasSys && _sysTracker.MemTotalBytes > 0)
                ? (L.T("Memory: ", "Память: ") + TelemetryFormat.FormatBytes(_sysTracker.MemUsedBytes) + " / " + TelemetryFormat.FormatBytes(_sysTracker.MemTotalBytes))
                : L.T("Scale: 0–100%", "Шкала: 0–100%");
            using (Font ff = MakeUiFont(10.0f, FontStyle.Regular))
            using (Brush fb = new SolidBrush(textMuted))
                g.DrawString(memInfo, ff, fb, new RectangleF(r.Left + padX, fy + S(2), r.Width - padX * 2, S(22)), MakeTrimFormat(StringAlignment.Near));
        }

        private void DrawGrid(Graphics g, Rectangle chart, Color dividerCol)
        {
            using (Pen grid = new Pen(dividerCol, 1f))
            {
                grid.DashStyle = DashStyle.Dot;
                g.DrawLine(grid, chart.Left, chart.Top, chart.Right, chart.Top);
                g.DrawLine(grid, chart.Left, chart.Top + chart.Height / 4, chart.Right, chart.Top + chart.Height / 4);
                g.DrawLine(grid, chart.Left, chart.Top + chart.Height / 2, chart.Right, chart.Top + chart.Height / 2);
                g.DrawLine(grid, chart.Left, chart.Top + chart.Height * 3 / 4, chart.Right, chart.Top + chart.Height * 3 / 4);
            }
            using (Pen baseLine = new Pen(dividerCol, 1f))
                g.DrawLine(baseLine, chart.Left, chart.Bottom, chart.Right, chart.Bottom);
        }

        private static void DrawTimedArea(Graphics g, Rectangle chart, DateTime nowUtc, TimeSpan window, List<RatePoint> pts, bool isTx, double maxVal, Color color, int fillAlpha, float penWidth)
        {
            if (pts == null || pts.Count < 2 || maxVal <= 0) return;
            double totalSec = Math.Max(1.0, window.TotalSeconds);
            DateTime startUtc = nowUtc - window;
            PointF[] arr = new PointF[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                double t = (pts[i].Utc - startUtc).TotalSeconds / totalSec;
                if (t < 0) t = 0;
                if (t > 1) t = 1;
                double v = isTx ? pts[i].Tx : pts[i].Rx;
                double n = v / maxVal;
                if (n < 0) n = 0;
                if (n > 1) n = 1;
                arr[i] = new PointF(chart.Left + (float)(t * chart.Width), chart.Bottom - (float)(n * (chart.Height - 2)));
            }
            DrawAreaAndLine(g, chart, arr, color, fillAlpha, penWidth);
        }

        private static void DrawSysArea(Graphics g, Rectangle chart, DateTime nowUtc, TimeSpan window, List<SysPoint> pts, bool isRam, Color color, int fillAlpha, float penWidth)
        {
            if (pts == null || pts.Count < 2) return;
            double totalSec = Math.Max(1.0, window.TotalSeconds);
            DateTime startUtc = nowUtc - window;
            PointF[] arr = new PointF[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                double t = (pts[i].Utc - startUtc).TotalSeconds / totalSec;
                if (t < 0) t = 0;
                if (t > 1) t = 1;
                double v = isRam ? pts[i].RamPct : pts[i].CpuPct;
                double n = v / 100.0;
                if (n < 0) n = 0;
                if (n > 1) n = 1;
                arr[i] = new PointF(chart.Left + (float)(t * chart.Width), chart.Bottom - (float)(n * (chart.Height - 2)));
            }
            DrawAreaAndLine(g, chart, arr, color, fillAlpha, penWidth);
        }

        private void DrawPingChart(Graphics g, Rectangle chart, DateTime nowUtc, TimeSpan window, List<PingPoint> pts, double maxMs, Color color, float penWidth)
        {
            if (pts == null || pts.Count < 2 || maxMs <= 0) return;
            double totalSec = Math.Max(1.0, window.TotalSeconds);
            DateTime startUtc = nowUtc - window;

            List<PointF> okSeg = new List<PointF>();
            Color lossRed = Color.FromArgb(248, 113, 113);
            for (int i = 0; i < pts.Count; i++)
            {
                double t = (pts[i].Utc - startUtc).TotalSeconds / totalSec;
                if (t < 0) t = 0;
                if (t > 1) t = 1;
                float x = chart.Left + (float)(t * chart.Width);

                if (pts[i].Ms < 0)
                {
                    if (okSeg.Count >= 2)
                        DrawAreaAndLine(g, chart, okSeg.ToArray(), color, 38, penWidth);
                    okSeg.Clear();

                    using (Pen lp = new Pen(Color.FromArgb(150, lossRed.R, lossRed.G, lossRed.B), SF(1.4f)))
                        g.DrawLine(lp, x, chart.Top + S(4), x, chart.Bottom);
                    float d = SF(5f);
                    using (Brush lb = new SolidBrush(lossRed))
                        g.FillEllipse(lb, x - d / 2f, chart.Top + S(2), d, d);
                }
                else
                {
                    double n = pts[i].Ms / maxMs;
                    if (n < 0) n = 0;
                    if (n > 1) n = 1;
                    okSeg.Add(new PointF(x, chart.Bottom - (float)(n * (chart.Height - 2))));
                }
            }
            if (okSeg.Count >= 2)
            {
                DrawAreaAndLine(g, chart, okSeg.ToArray(), color, 38, penWidth);
            }
        }

        private static void DrawAreaAndLine(Graphics g, Rectangle chart, PointF[] pts, Color color, int fillAlpha, float penWidth)
        {
            GlassRender.DrawAreaAndLine(g, chart, pts, color, fillAlpha, penWidth);
        }

        private static void DrawElevatedGlassCard(Graphics g, Rectangle r, int radius, Color fill, Color topBorder, Color border)
        {
            GlassRender.DrawElevatedGlassCard(g, r, radius, fill, topBorder, border);
        }

        private static StringFormat MakeCenterFormat() { return GlassRender.CenterFormat; }
        private static StringFormat MakeTrimFormat(StringAlignment align) { return GlassRender.GetTrimFormat(align); }
    }
}
