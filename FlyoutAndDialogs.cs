using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class PolicyTile : Control
    {
        private readonly ThemePalette _p;
        private readonly Color _badgeColor;
        private readonly string _badge;
        private readonly string _label;
        private readonly bool _active;
        private bool _hovered;
        private bool _pressed;

        public string PolicyId { get; private set; }
        public string LabelText { get { return _label; } }

        public PolicyTile(ThemePalette palette, string policyId, string label, Color badgeColor, string badge, bool active)
        {
            _p = palette;
            PolicyId = policyId ?? "";
            _label = label ?? "";
            _badgeColor = badgeColor;
            _badge = string.IsNullOrWhiteSpace(badge) ? "?" : badge.ToUpperInvariant();
            _active = active;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = ThemeHelper.MakeFont(9.0f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Color fill;
            Color border;
            if (_active)
            {
                fill = _pressed
                    ? ThemeHelper.Blend(_p.Surface, _badgeColor, 0.34)
                    : (_hovered ? ThemeHelper.Blend(_p.Surface, _badgeColor, 0.28) : ThemeHelper.Blend(_p.Surface, _badgeColor, 0.22));
                border = _badgeColor;
            }
            else
            {
                fill = _pressed
                    ? _p.HoverBack
                    : (_hovered ? ThemeHelper.Blend(_p.Surface, _p.Text, 0.08) : _p.Surface);
                border = _hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.18) : _p.Border;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 9))
            using (Brush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, _active ? 1.5f : 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (_p.IsDark && !_active)
            {
                using (Pen sheen = new Pen(Color.FromArgb(20, 255, 255, 255), 1f))
                    g.DrawLine(sheen, 10, 1, Width - 11, 1);
            }

            int bs = 28;
            Rectangle br = new Rectangle(10, (Height - bs) / 2, bs, bs);
            Color bottom = ThemeHelper.Blend(_badgeColor, Color.Black, 0.24);
            using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, 8))
            using (LinearGradientBrush bbg = new LinearGradientBrush(br, _badgeColor, bottom, LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(bbg, bp);
            }
            float bfs = _badge.Length > 1 ? 10.5f : 12.5f;
            using (Font bf = new Font(ThemeHelper.DisplayFontName, bfs, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush btb = new SolidBrush(Color.White))
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(_badge, bf, btb, new RectangleF(br.X, br.Y + 0.5f, br.Width, br.Height), sf);
            }

            int rightPad = _active ? 26 : 10;
            Rectangle tr = new Rectangle(br.Right + 10, 2, Math.Max(10, Width - br.Right - 10 - rightPad), Height - 4);
            TextRenderer.DrawText(
                g,
                _label,
                Font,
                tr,
                _p.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_active)
            {
                Rectangle cr = new Rectangle(Width - 24, 0, 18, Height);
                if (ThemeHelper.HasIconFont)
                {
                    using (Font cf = ThemeHelper.MakeIconFont(9.0f))
                        TextRenderer.DrawText(g, FluentGlyphs.Check, cf, cr, _badgeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                else
                {
                    float cx = Width - 14f;
                    float cy = Height * 0.5f;
                    using (Pen cp = new Pen(_badgeColor, 2f))
                    {
                        cp.StartCap = LineCap.Round;
                        cp.EndCap = LineCap.Round;
                        cp.LineJoin = LineJoin.Round;
                        g.DrawLines(cp, new PointF[]
                        {
                            new PointF(cx - 4f, cy),
                            new PointF(cx - 1f, cy + 3f),
                            new PointF(cx + 4.5f, cy - 3.5f)
                        });
                    }
                }
            }
        }
    }

    public class FlyoutForm : Form
    {
        private class HitRegion
        {
            public string Id;
            public Rectangle Rect;
            public Action OnClick;
        }

        private readonly ThemePalette _p;
        private readonly AppConfig _cfg;
        private readonly List<PolicyInfo> _policies;
        private readonly string _currentPolicy;
        private readonly List<WanInfo> _wans;
        private readonly bool _statusOk;
        private readonly bool _authPaused;
        private readonly bool _awayMode;
        private readonly bool _autoSwitched;
        private readonly string _matchedProc;
        private readonly DateTime _pauseUntilUtc;
        private readonly DateTime _tempSwitchUntilUtc;
        private readonly string _tempSwitchLabel;
        private readonly string _tempTargetLabel;
        private int _pingMs;
        private List<double> _rxHistory;
        private List<double> _txHistory;
        private double _rxRate;
        private double _txRate;
        private bool _hasSpeed;
        private readonly Func<string, string, Task> _onSelectPolicy;
        private readonly Action<int> _onTempSwitchMinutes;
        private readonly Action _onToggleAuto;
        private readonly Action<int> _onPauseMinutes;
        private readonly Action _onOpenRouter;
        private readonly Action _onOpenLog;
        private readonly Action _onRefresh;
        private readonly Action _onOpenSettings;

        private readonly List<HitRegion> _hits = new List<HitRegion>();
        private readonly List<PolicyInfo> _tilePolicies = new List<PolicyInfo>();
        private bool _acrylicActive;
        private string _hoverId = "";
        private string _pressId = "";
        private string _copiedIp = "";

        private const int FormW = 376;
        private const int Pad = 16;
        private const int InnerW = FormW - Pad * 2;

        // Cached layout rectangles
        private int _headerY;
        private int _wanCardY;
        private int _wanCardH;
        private int _sparkY;
        private int _sparkH;
        private int _tilesY;
        private int _ctrlCardY;
        private int _ctrlCardH;
        private int _ctrlDividerY;
        private int _footerY;
        private int _footerH = 48;
        private bool _showWanCard;
        private bool _showSparkCard;
        private bool _showTempRow;
        private bool _showPauseRow;

        public FlyoutForm(
            AppConfig cfg,
            List<PolicyInfo> policies,
            string currentPolicy,
            List<WanInfo> wans,
            bool statusOk,
            bool authPaused,
            bool awayMode,
            bool autoSwitched,
            string matchedProc,
            DateTime pauseUntilUtc,
            DateTime tempSwitchUntilUtc,
            string tempSwitchLabel,
            int pingMs,
            SpeedTracker speedTracker,
            Func<string, string, Task> onSelectPolicy,
            Action<int> onTempSwitchMinutes,
            Action onToggleAuto,
            Action<int> onPauseMinutes,
            Action onOpenRouter,
            Action onOpenLog,
            Action onRefresh,
            Action onOpenSettings)
            : this(cfg, policies, currentPolicy, wans, statusOk, authPaused, awayMode, autoSwitched,
                   matchedProc, pauseUntilUtc, tempSwitchUntilUtc, tempSwitchLabel, "", pingMs,
                   speedTracker, onSelectPolicy, onTempSwitchMinutes, onToggleAuto, onPauseMinutes,
                   onOpenRouter, onOpenLog, onRefresh, onOpenSettings)
        {
        }

        public FlyoutForm(
            AppConfig cfg,
            List<PolicyInfo> policies,
            string currentPolicy,
            List<WanInfo> wans,
            bool statusOk,
            bool authPaused,
            bool awayMode,
            bool autoSwitched,
            string matchedProc,
            DateTime pauseUntilUtc,
            DateTime tempSwitchUntilUtc,
            string tempSwitchLabel,
            string tempTargetLabel,
            int pingMs,
            SpeedTracker speedTracker,
            Func<string, string, Task> onSelectPolicy,
            Action<int> onTempSwitchMinutes,
            Action onToggleAuto,
            Action<int> onPauseMinutes,
            Action onOpenRouter,
            Action onOpenLog,
            Action onRefresh,
            Action onOpenSettings)
        {
            _cfg = cfg;
            _policies = policies ?? new List<PolicyInfo>();
            _currentPolicy = currentPolicy ?? "";
            _wans = wans ?? new List<WanInfo>();
            _statusOk = statusOk;
            _authPaused = authPaused;
            _awayMode = awayMode;
            _autoSwitched = autoSwitched;
            _matchedProc = matchedProc ?? "";
            _pauseUntilUtc = pauseUntilUtc;
            _tempSwitchUntilUtc = tempSwitchUntilUtc;
            _tempSwitchLabel = tempSwitchLabel ?? "";
            _pingMs = pingMs;
            if (speedTracker != null)
            {
                _rxHistory = new List<double>(speedTracker.RxHistory);
                _txHistory = new List<double>(speedTracker.TxHistory);
                _rxRate = speedTracker.RxRate;
                _txRate = speedTracker.TxRate;
                _hasSpeed = speedTracker.HasSpeed;
            }
            _onSelectPolicy = onSelectPolicy;
            _onTempSwitchMinutes = onTempSwitchMinutes;
            _onToggleAuto = onToggleAuto;
            _onPauseMinutes = onPauseMinutes;
            _onOpenRouter = onOpenRouter;
            _onOpenLog = onOpenLog;
            _onRefresh = onRefresh;
            _onOpenSettings = onOpenSettings;

            _p = ThemeHelper.GetPalette(true);

            BuildPolicyTileList();
            if (!string.IsNullOrEmpty(tempTargetLabel))
            {
                _tempTargetLabel = tempTargetLabel;
            }
            else
            {
                _tempTargetLabel = InferTempTargetLabel();
            }

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            KeyPreview = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            ComputeLayout();
            PositionNearTray();

            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            Deactivate += (s, e) => { try { Close(); } catch { } };
        }

        private void BuildPolicyTileList()
        {
            _tilePolicies.Clear();
            _tilePolicies.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
            foreach (PolicyInfo p in _policies)
            {
                if (p != null && !string.IsNullOrEmpty(p.Id)) _tilePolicies.Add(p);
            }
            if (_tilePolicies.Count == 1 && !string.IsNullOrWhiteSpace(_cfg.TargetPolicy))
            {
                _tilePolicies.Add(new PolicyInfo
                {
                    Id = _cfg.TargetPolicy,
                    Description = string.IsNullOrWhiteSpace(_cfg.TargetPolicyLabel) ? _cfg.TargetPolicy : _cfg.TargetPolicyLabel
                });
            }
        }

        private string InferTempTargetLabel()
        {
            if (_tilePolicies.Count < 2) return "";
            bool onTarget = !string.IsNullOrEmpty(_cfg.TargetPolicy) &&
                            string.Equals(_currentPolicy, _cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase);
            string nextId = onTarget ? "" : (!string.IsNullOrEmpty(_cfg.TargetPolicy) ? _cfg.TargetPolicy : "");
            if (string.Equals(nextId, _currentPolicy, StringComparison.OrdinalIgnoreCase))
            {
                foreach (PolicyInfo p in _tilePolicies)
                {
                    if (!string.Equals(p.Id ?? "", _currentPolicy, StringComparison.OrdinalIgnoreCase))
                    {
                        nextId = p.Id ?? "";
                        break;
                    }
                }
            }
            if (string.Equals(nextId, _currentPolicy, StringComparison.OrdinalIgnoreCase)) return "";
            return ResolveShortPolicyLabel(nextId);
        }

        private string ResolveShortPolicyLabel(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Default";
            foreach (PolicyInfo p in _policies)
            {
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                    return string.IsNullOrWhiteSpace(p.Description) ? p.Id : p.Description;
            }
            if (string.Equals(id, _cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(_cfg.TargetPolicyLabel))
                return _cfg.TargetPolicyLabel;
            return id;
        }

        private string ResolvePolicyLabel(string id)
        {
            if (string.IsNullOrEmpty(id)) return L.DefaultPolicy;
            return ResolveShortPolicyLabel(id);
        }

        public void UpdateLiveStats(int pingMs, SpeedTracker speedTracker)
        {
            if (IsDisposed) return;
            _pingMs = pingMs;
            if (speedTracker != null)
            {
                _rxHistory = new List<double>(speedTracker.RxHistory);
                _txHistory = new List<double>(speedTracker.TxHistory);
                _rxRate = speedTracker.RxRate;
                _txRate = speedTracker.TxRate;
                _hasSpeed = speedTracker.HasSpeed;
            }
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _acrylicActive = FluentNative.TryEnableAcrylic(Handle, _p.IsDark);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        private void ComputeLayout()
        {
            _hits.Clear();
            int y = 16;
            _headerY = y;
            y += 50;

            _showWanCard = _wans.Count > 0;
            if (_showWanCard)
            {
                _wanCardY = y;
                _wanCardH = _wans.Count * 30 + 8;
                for (int i = 0; i < _wans.Count; i++)
                {
                    WanInfo w = _wans[i];
                    if (w.Connected && !string.IsNullOrWhiteSpace(w.Ip))
                    {
                        string ip = w.Ip;
                        int ry = _wanCardY + 4 + i * 30;
                        Rectangle cr = new Rectangle(Pad + InnerW - 34, ry + 3, 26, 24);
                        _hits.Add(new HitRegion
                        {
                            Id = "copy_" + i,
                            Rect = cr,
                            OnClick = () =>
                            {
                                try
                                {
                                    Clipboard.SetText(ip);
                                    _copiedIp = ip;
                                    EventLog.Add(LogLevel.Info, L.T("Copied IP: ", "Скопирован IP: ") + ip);
                                    Invalidate();
                                }
                                catch { }
                            }
                        });
                    }
                }
                y += _wanCardH + 10;
            }

            _showSparkCard = !_awayMode && (_hasSpeed || _statusOk);
            if (_showSparkCard)
            {
                _sparkY = y;
                _sparkH = 66;
                y += _sparkH + 12;
            }

            // Policy Quick Toggle tiles (2 columns)
            _tilesY = y;
            const int colGap = 8;
            const int tileH = 48;
            int colW = (InnerW - colGap) / 2;
            for (int i = 0; i < _tilePolicies.Count; i++)
            {
                PolicyInfo pol = _tilePolicies[i];
                int col = i % 2;
                int row = i / 2;
                Rectangle tr = new Rectangle(Pad + col * (colW + colGap), _tilesY + row * (tileH + colGap), colW, tileH);
                string polId = pol.Id ?? "";
                string polLabel = ResolveShortPolicyLabel(polId);
                _hits.Add(new HitRegion
                {
                    Id = "tile_" + i,
                    Rect = tr,
                    OnClick = async () =>
                    {
                        Close();
                        if (_onSelectPolicy != null) await _onSelectPolicy(polId, polLabel);
                    }
                });
            }
            int tileRows = (_tilePolicies.Count + 1) / 2;
            y += tileRows * tileH + Math.Max(0, tileRows - 1) * colGap + 12;

            // Controls card: Auto-switch toggle + optional Pause row + crystal-clear Temp switch row
            bool isTempActive = _tempSwitchUntilUtc > DateTime.UtcNow;
            bool isPaused = _pauseUntilUtc > DateTime.UtcNow;
            _showPauseRow = _cfg.AutoSwitchEnabled;
            _showTempRow = isTempActive || !string.IsNullOrEmpty(_tempTargetLabel);

            _ctrlCardY = y;
            int cy = _ctrlCardY;

            // Auto toggle row (36px)
            Rectangle toggleRect = new Rectangle(Pad + InnerW - 54, cy + 7, 42, 22);
            _hits.Add(new HitRegion
            {
                Id = "auto_toggle",
                Rect = new Rectangle(Pad, cy, InnerW, 36),
                OnClick = () => { Close(); if (_onToggleAuto != null) _onToggleAuto(); }
            });
            cy += 36;

            // Pause sub-row (34px) when auto is enabled
            if (_showPauseRow)
            {
                if (isPaused)
                {
                    Rectangle rRes = new Rectangle(Pad + InnerW - 118, cy + 2, 106, 26);
                    _hits.Add(new HitRegion
                    {
                        Id = "pause_resume",
                        Rect = rRes,
                        OnClick = () => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(0); }
                    });
                }
                else
                {
                    Rectangle r30 = new Rectangle(Pad + InnerW - 144, cy + 2, 64, 26);
                    Rectangle r60 = new Rectangle(Pad + InnerW - 74, cy + 2, 62, 26);
                    _hits.Add(new HitRegion
                    {
                        Id = "pause_30",
                        Rect = r30,
                        OnClick = () => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(30); }
                    });
                    _hits.Add(new HitRegion
                    {
                        Id = "pause_60",
                        Rect = r60,
                        OnClick = () => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(60); }
                    });
                }
                cy += 34;
            }

            if (_showTempRow)
            {
                _ctrlDividerY = cy + 2;
                cy += 8;
                if (isTempActive)
                {
                    Rectangle rCancel = new Rectangle(Pad + InnerW - 102, cy + 3, 90, 26);
                    _hits.Add(new HitRegion
                    {
                        Id = "temp_cancel",
                        Rect = rCancel,
                        OnClick = () => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(0); }
                    });
                }
                else
                {
                    int pw = 48;
                    int gap = 5;
                    int xEnd = Pad + InnerW - 12;
                    Rectangle b60 = new Rectangle(xEnd - pw, cy + 3, pw, 26);
                    Rectangle b30 = new Rectangle(b60.Left - gap - pw, cy + 3, pw, 26);
                    Rectangle b15 = new Rectangle(b30.Left - gap - pw, cy + 3, pw, 26);
                    _hits.Add(new HitRegion
                    {
                        Id = "temp_15",
                        Rect = b15,
                        OnClick = () => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(15); }
                    });
                    _hits.Add(new HitRegion
                    {
                        Id = "temp_30",
                        Rect = b30,
                        OnClick = () => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(30); }
                    });
                    _hits.Add(new HitRegion
                    {
                        Id = "temp_60",
                        Rect = b60,
                        OnClick = () => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(60); }
                    });
                }
                cy += 36;
            }
            else
            {
                cy += 4;
            }

            _ctrlCardH = cy - _ctrlCardY;
            y = _ctrlCardY + _ctrlCardH + 12;

            // Flat Win11 Quick Settings footer bar
            _footerY = y;
            int fw = (FormW - 20) / 4;
            string[] fIds = new string[] { "ft_router", "ft_log", "ft_refresh", "ft_settings" };
            Action[] fActs = new Action[]
            {
                () => { Close(); if (_onOpenRouter != null) _onOpenRouter(); },
                () => { Close(); if (_onOpenLog != null) _onOpenLog(); },
                () => { Close(); if (_onRefresh != null) _onRefresh(); },
                () => { Close(); if (_onOpenSettings != null) _onOpenSettings(); }
            };
            for (int i = 0; i < 4; i++)
            {
                Rectangle fr = new Rectangle(10 + i * fw + 2, _footerY + 6, fw - 4, _footerH - 12);
                _hits.Add(new HitRegion { Id = fIds[i], Rect = fr, OnClick = fActs[i] });
            }

            ClientSize = new Size(FormW, _footerY + _footerH);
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
            HitRegion h = HitTest(e.Location);
            string id = h != null ? h.Id : "";
            if (id != _hoverId)
            {
                _hoverId = id;
                Cursor = string.IsNullOrEmpty(id) ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!string.IsNullOrEmpty(_hoverId) || !string.IsNullOrEmpty(_pressId))
            {
                _hoverId = "";
                _pressId = "";
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            HitRegion h = HitTest(e.Location);
            string id = h != null ? h.Id : "";
            if (id != _pressId)
            {
                _pressId = id;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            HitRegion h = HitTest(e.Location);
            string id = h != null ? h.Id : "";
            string prevPress = _pressId;
            _pressId = "";
            Invalidate();
            if (h != null && id == prevPress && h.OnClick != null)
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
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            IntPtr hdcScreen = e.Graphics.GetHdc();
            IntPtr hdcMem = IntPtr.Zero;
            IntPtr hDib = IntPtr.Zero;
            IntPtr hOld = IntPtr.Zero;
            try
            {
                FluentNative.BITMAPINFO bmi = new FluentNative.BITMAPINFO();
                bmi.bmiHeader.biSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(FluentNative.BITMAPINFOHEADER));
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
                        DrawSurface(g, w, h, _acrylicActive);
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
                e.Graphics.ReleaseHdc(hdcScreen);
            }
        }

        public Bitmap RenderPreviewBitmap(bool simulateGlassDarkTint)
        {
            Bitmap bmp = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                if (simulateGlassDarkTint && _p.IsDark)
                {
                    using (LinearGradientBrush wall = new LinearGradientBrush(
                        new Rectangle(0, 0, bmp.Width, bmp.Height),
                        Color.FromArgb(255, 18, 48, 82),
                        Color.FromArgb(255, 42, 22, 64),
                        LinearGradientMode.ForwardDiagonal))
                    {
                        g.FillRectangle(wall, 0, 0, bmp.Width, bmp.Height);
                    }
                    using (Bitmap overlay = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics og = Graphics.FromImage(overlay))
                        {
                            DrawSurface(og, overlay.Width, overlay.Height, true);
                        }
                        g.DrawImageUnscaled(overlay, 0, 0);
                    }
                }
                else
                {
                    DrawSurface(g, bmp.Width, bmp.Height, false);
                }
            }
            return bmp;
        }

        private void DrawSurface(Graphics g, int w, int h, bool acrylic)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            bool dark = _p.IsDark;
            if (acrylic)
            {
                // Authentic Windows 11 Quick Settings Acrylic opacity (readable even over bright windows)
                Color baseTint = dark
                    ? Color.FromArgb(204, 28, 28, 30)
                    : Color.FromArgb(212, 243, 244, 246);
                g.Clear(Color.Transparent);
                using (Brush tb = new SolidBrush(baseTint))
                    g.FillRectangle(tb, 0, 0, w, h);
            }
            else
            {
                g.Clear(_p.Back);
            }

            Color cardFill = dark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(195, 255, 255, 255);
            Color cardBorder = dark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0);
            Color dividerCol = dark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0);
            Color pillFill = dark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(170, 255, 255, 255);
            Color pillHover = dark ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(230, 255, 255, 255);
            Color pillPress = dark ? Color.FromArgb(14, 255, 255, 255) : Color.FromArgb(130, 255, 255, 255);
            Color pillBorder = dark ? Color.FromArgb(32, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
            Color footerFill = dark ? Color.FromArgb(90, 0, 0, 0) : Color.FromArgb(16, 0, 0, 0);
            Color textPrimary = dark ? Color.FromArgb(248, 248, 248) : Color.FromArgb(24, 24, 24);
            Color textMuted = dark ? Color.FromArgb(186, 190, 198) : Color.FromArgb(92, 96, 102);
            Color accentInk = dark ? ThemeHelper.Blend(_p.Accent, Color.White, 0.35) : _p.Accent;

            // 1. Header
            string curLabel = ResolvePolicyLabel(_currentPolicy);
            Color curColor = _statusOk ? PolicyStyleHelper.ResolveColor(_cfg, _currentPolicy) : Color.FromArgb(100, 116, 139);
            string curBadge = _statusOk ? PolicyStyleHelper.ResolveBadge(_cfg, _currentPolicy, curLabel) : "?";
            if (_autoSwitched && _statusOk) { curColor = Color.FromArgb(245, 158, 11); curBadge = "P"; }

            DrawRoundedBadge(g, new Rectangle(Pad, _headerY + 2, 36, 36), curColor, curBadge, 10);

            string devName = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
            if (string.IsNullOrWhiteSpace(devName)) devName = "Netcraze Profiles";
            bool showPing = _pingMs != int.MinValue && !_awayMode;
            int pingPillW = showPing ? 72 : 0;

            using (Font fTitle = ThemeHelper.MakeDisplayFont(11.0f, FontStyle.Bold))
            using (Brush bt = new SolidBrush(textPrimary))
            {
                StringFormat sf = MakeTrimFormat(StringAlignment.Near);
                g.DrawString(devName, fTitle, bt, new RectangleF(Pad + 46, _headerY, InnerW - 46 - pingPillW - (showPing ? 6 : 0), 22), sf);
            }

            string statusText;
            if (_awayMode) statusText = L.T("Away (paused)", "Вне дома (пауза)");
            else if (!_statusOk) statusText = _authPaused ? L.AuthPaused : L.Disconnected;
            else if (_autoSwitched && !string.IsNullOrEmpty(_matchedProc)) statusText = curLabel + " (" + L.AutoLabel + ": " + _matchedProc + ")";
            else statusText = curLabel;

            using (Font fSub = ThemeHelper.MakeFont(8.4f, FontStyle.Regular))
            using (Brush bm = new SolidBrush(textMuted))
            {
                StringFormat sf = MakeTrimFormat(StringAlignment.Near);
                g.DrawString(statusText, fSub, bm, new RectangleF(Pad + 46, _headerY + 21, InnerW - 46, 18), sf);
            }

            if (showPing)
            {
                Color pCol = PingMonitor.LatencyColor(_pingMs, textMuted);
                string pTxt = PingMonitor.Format(_pingMs);
                Rectangle pr = new Rectangle(FormW - Pad - pingPillW, _headerY + 4, pingPillW, 22);
                using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(pr, 11))
                using (Brush bg = new SolidBrush(Color.FromArgb(46, pCol.R, pCol.G, pCol.B)))
                using (Pen pen = new Pen(Color.FromArgb(110, pCol.R, pCol.G, pCol.B), 1f))
                {
                    g.FillPath(bg, bp);
                    g.DrawPath(pen, bp);
                }
                using (Font pf = ThemeHelper.MakeFont(7.8f, FontStyle.Bold))
                using (Brush pb = new SolidBrush(pCol))
                {
                    g.DrawString(pTxt, pf, pb, pr, MakeCenterFormat());
                }
            }

            // 2. Multi-WAN providers glass card
            if (_showWanCard)
            {
                Rectangle wr = new Rectangle(Pad, _wanCardY, InnerW, _wanCardH);
                DrawGlassCard(g, wr, 10, cardFill, cardBorder);
                for (int i = 0; i < _wans.Count; i++)
                {
                    WanInfo wi = _wans[i];
                    int ry = _wanCardY + 4 + i * 30;
                    if (i > 0)
                    {
                        using (Pen dp = new Pen(dividerCol, 1f))
                            g.DrawLine(dp, Pad + 12, ry, Pad + InnerW - 12, ry);
                    }

                    Color dotColor;
                    if (wi.Connected && wi.IsDefaultGw) dotColor = Color.FromArgb(16, 185, 129);
                    else if (wi.Connected) dotColor = Color.FromArgb(59, 130, 246);
                    else if (wi.Link) dotColor = Color.FromArgb(245, 158, 11);
                    else dotColor = Color.FromArgb(239, 68, 68);
                    using (Brush db = new SolidBrush(dotColor))
                        g.FillEllipse(db, Pad + 12, ry + 11, 8, 8);

                    string tag = wi.IsDefaultGw ? " ★" : "";
                    string stateText;
                    if (wi.Connected) stateText = string.IsNullOrWhiteSpace(wi.Ip) ? L.T("online", "онлайн") : wi.Ip;
                    else if (wi.Link) stateText = L.T("no IP", "нет IP");
                    else stateText = L.T("offline", "нет связи");

                    bool hasCopy = wi.Connected && !string.IsNullOrWhiteSpace(wi.Ip);
                    int rightPad = hasCopy ? 38 : 12;

                    using (Font fName = ThemeHelper.MakeFont(8.6f, wi.IsDefaultGw ? FontStyle.Bold : FontStyle.Regular))
                    using (Brush bn = new SolidBrush(wi.Connected ? textPrimary : textMuted))
                    {
                        g.DrawString(wi.DisplayName + tag, fName, bn, new RectangleF(Pad + 27, ry, InnerW - 27 - rightPad - 96, 30), MakeTrimFormat(StringAlignment.Near));
                    }

                    using (Font fIp = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
                    using (Brush bip = new SolidBrush(wi.Connected ? textMuted : Color.FromArgb(248, 113, 113)))
                    {
                        g.DrawString(stateText, fIp, bip, new RectangleF(Pad + InnerW - rightPad - 102, ry, 96, 30), MakeTrimFormat(StringAlignment.Far));
                    }

                    if (hasCopy)
                    {
                        string hid = "copy_" + i;
                        Rectangle cr = new Rectangle(Pad + InnerW - 34, ry + 3, 26, 24);
                        bool isCopied = !string.IsNullOrEmpty(_copiedIp) && _copiedIp == wi.Ip;
                        if (_hoverId == hid || _pressId == hid)
                        {
                            using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(cr, 6))
                            using (Brush hb = new SolidBrush(_pressId == hid ? pillPress : pillHover))
                                g.FillPath(hb, hp);
                        }
                        if (ThemeHelper.HasIconFont)
                        {
                            using (Font icf = ThemeHelper.MakeIconFont(8.8f))
                            using (Brush ib = new SolidBrush(isCopied ? Color.FromArgb(16, 185, 129) : textMuted))
                                g.DrawString(isCopied ? FluentGlyphs.Check : FluentGlyphs.Copy, icf, ib, cr, MakeCenterFormat());
                        }
                    }
                }
            }

            // 3. Live speed sparkline glass card
            if (_showSparkCard)
            {
                Rectangle sr = new Rectangle(Pad, _sparkY, InnerW, _sparkH);
                DrawGlassCard(g, sr, 10, cardFill, cardBorder);
                DrawSparkline(g, sr, textMuted, dividerCol);
            }

            // 4. Windows 11 Quick Settings Policy Tiles
            const int colGap = 8;
            const int tileH = 48;
            int colW = (InnerW - colGap) / 2;
            for (int i = 0; i < _tilePolicies.Count; i++)
            {
                PolicyInfo pol = _tilePolicies[i];
                int col = i % 2;
                int row = i / 2;
                Rectangle tr = new Rectangle(Pad + col * (colW + colGap), _tilesY + row * (tileH + colGap), colW, tileH);
                bool active = string.Equals(_currentPolicy, pol.Id ?? "", StringComparison.OrdinalIgnoreCase);
                string shortName = ResolveShortPolicyLabel(pol.Id ?? "");
                Color badgeColor = PolicyStyleHelper.ResolveColor(_cfg, pol.Id);
                string badge = PolicyStyleHelper.ResolveBadge(_cfg, pol.Id, shortName);
                string hid = "tile_" + i;
                bool hov = _hoverId == hid;
                bool prs = _pressId == hid;

                if (active)
                {
                    Color fill = prs
                        ? ThemeHelper.Blend(badgeColor, Color.Black, 0.16)
                        : (hov ? ThemeHelper.Blend(badgeColor, Color.White, 0.10) : badgeColor);
                    double lum = (0.299 * fill.R + 0.587 * fill.G + 0.114 * fill.B) / 255.0;
                    Color fg = lum > 0.62 ? Color.FromArgb(16, 16, 16) : Color.White;
                    Color badgeBg = lum > 0.62 ? Color.FromArgb(36, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255);

                    using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(tr, 9))
                    using (Brush bg = new SolidBrush(fill))
                    using (Pen sheen = new Pen(Color.FromArgb(48, 255, 255, 255), 1f))
                    {
                        g.FillPath(bg, tp);
                        g.DrawLine(sheen, tr.Left + 10, tr.Top + 1, tr.Right - 10, tr.Top + 1);
                    }

                    Rectangle br = new Rectangle(tr.Left + 10, tr.Top + (tr.Height - 28) / 2, 28, 28);
                    using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, 7))
                    using (Brush bbg = new SolidBrush(badgeBg))
                        g.FillPath(bbg, bp);
                    using (Font bf = new Font(ThemeHelper.DisplayFontName, badge.Length > 1 ? 10.5f : 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (Brush btb = new SolidBrush(fg))
                        g.DrawString(badge, bf, btb, new RectangleF(br.X, br.Y + 0.5f, br.Width, br.Height), MakeCenterFormat());

                    using (Font tf = ThemeHelper.MakeFont(9.0f, FontStyle.Bold))
                    using (Brush tb = new SolidBrush(fg))
                        g.DrawString(shortName, tf, tb, new RectangleF(br.Right + 9, tr.Top, tr.Width - 66, tr.Height), MakeTrimFormat(StringAlignment.Near));

                    if (ThemeHelper.HasIconFont)
                    {
                        using (Font cf = ThemeHelper.MakeIconFont(9.2f))
                        using (Brush cb = new SolidBrush(fg))
                            g.DrawString(FluentGlyphs.Check, cf, cb, new RectangleF(tr.Right - 24, tr.Top, 18, tr.Height), MakeCenterFormat());
                    }
                }
                else
                {
                    Color fill = prs ? pillPress : (hov ? pillHover : cardFill);
                    DrawGlassCard(g, tr, 9, fill, cardBorder);
                    DrawRoundedBadge(g, new Rectangle(tr.Left + 10, tr.Top + (tr.Height - 28) / 2, 28, 28), badgeColor, badge, 7);
                    using (Font tf = ThemeHelper.MakeFont(9.0f, FontStyle.Regular))
                    using (Brush tb = new SolidBrush(textPrimary))
                        g.DrawString(shortName, tf, tb, new RectangleF(tr.Left + 47, tr.Top, tr.Width - 54, tr.Height), MakeTrimFormat(StringAlignment.Near));
                }
            }

            // 5. Automation & Timed switch glass card
            Rectangle crAll = new Rectangle(Pad, _ctrlCardY, InnerW, _ctrlCardH);
            DrawGlassCard(g, crAll, 10, cardFill, cardBorder);

            bool isPaused = _pauseUntilUtc > DateTime.UtcNow;
            bool isTempActive = _tempSwitchUntilUtc > DateTime.UtcNow;

            int cy = _ctrlCardY;
            // Row 1: Auto-switch toggle (real Win11 pill switch)
            if (_hoverId == "auto_toggle")
            {
                Rectangle rowHov = new Rectangle(Pad + 3, cy + 3, InnerW - 6, 32);
                using (GraphicsPath rhp = ThemeHelper.CreateRoundedRect(rowHov, 7))
                using (Brush hb = new SolidBrush(Color.FromArgb(dark ? 16 : 12, dark ? 255 : 0, dark ? 255 : 0, dark ? 255 : 0)))
                    g.FillPath(hb, rhp);
            }
            if (ThemeHelper.HasIconFont)
            {
                using (Font icf = ThemeHelper.MakeIconFont(9.5f))
                using (Brush ib = new SolidBrush(_cfg.AutoSwitchEnabled && !isPaused ? accentInk : textMuted))
                    g.DrawString(FluentGlyphs.Lightning, icf, ib, new RectangleF(Pad + 10, cy, 20, 36), MakeCenterFormat());
            }
            string autoLabel = L.T("Auto-switch rules", "Автопереключение");
            using (Font af = ThemeHelper.MakeFont(8.8f, FontStyle.Regular))
            using (Brush ab = new SolidBrush(textPrimary))
                g.DrawString(autoLabel, af, ab, new RectangleF(Pad + 32, cy, InnerW - 92, 36), MakeTrimFormat(StringAlignment.Near));

            DrawPillToggle(g, new Rectangle(Pad + InnerW - 52, cy + 8, 40, 20), _cfg.AutoSwitchEnabled, dark);
            cy += 36;

            // Row 2: Pause auto-switch (ONLY when Auto is ON, symmetric pill buttons!)
            if (_showPauseRow)
            {
                Color pauseAmber = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);
                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = ThemeHelper.MakeIconFont(8.2f))
                    using (Brush ib = new SolidBrush(isPaused ? pauseAmber : textMuted))
                        g.DrawString(FluentGlyphs.Pause, icf, ib, new RectangleF(Pad + 11, cy - 1, 18, 30), MakeCenterFormat());
                }

                if (isPaused)
                {
                    int minsLeft = Math.Max(1, (int)Math.Ceiling((_pauseUntilUtc - DateTime.UtcNow).TotalMinutes));
                    string pTxt = L.T("Paused · " + minsLeft + " min left", "Пауза · ещё " + minsLeft + " мин");
                    using (Font pf = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
                    using (Brush pb = new SolidBrush(pauseAmber))
                        g.DrawString(pTxt, pf, pb, new RectangleF(Pad + 32, cy, InnerW - 156, 30), MakeTrimFormat(StringAlignment.Near));

                    Rectangle rRes = new Rectangle(Pad + InnerW - 118, cy + 2, 106, 26);
                    DrawPillButton(g, rRes, L.T("Resume", "Возобновить"), "pause_resume", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
                else
                {
                    using (Font pf = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
                    using (Brush pb = new SolidBrush(textMuted))
                        g.DrawString(L.T("Pause auto-switch:", "Пауза авто:"), pf, pb, new RectangleF(Pad + 32, cy, 140, 30), MakeTrimFormat(StringAlignment.Near));

                    Rectangle r30 = new Rectangle(Pad + InnerW - 144, cy + 2, 64, 26);
                    Rectangle r60 = new Rectangle(Pad + InnerW - 74, cy + 2, 62, 26);
                    DrawPillButton(g, r30, L.T("30 min", "30 мин"), "pause_30", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                    DrawPillButton(g, r60, L.T("1 hour", "1 час"), "pause_60", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
                cy += 34;
            }

            // Row 3: Crystal-clear Temporary Switch showing the EXACT destination policy!
            if (_showTempRow)
            {
                using (Pen dp = new Pen(dividerCol, 1f))
                    g.DrawLine(dp, Pad + 12, _ctrlDividerY, Pad + InnerW - 12, _ctrlDividerY);
                cy += 8;

                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = ThemeHelper.MakeIconFont(8.5f))
                    using (Brush ib = new SolidBrush(isTempActive ? accentInk : textMuted))
                        g.DrawString(FluentGlyphs.Timer, icf, ib, new RectangleF(Pad + 11, cy, 18, 32), MakeCenterFormat());
                }

                if (isTempActive)
                {
                    int minsLeft = Math.Max(1, (int)Math.Ceiling((_tempSwitchUntilUtc - DateTime.UtcNow).TotalMinutes));
                    string tTxt = _tempSwitchLabel + " · " + minsLeft + L.T("m left", " мин");
                    using (Font tf = ThemeHelper.MakeFont(8.3f, FontStyle.Bold))
                    using (Brush tb = new SolidBrush(accentInk))
                        g.DrawString(tTxt, tf, tb, new RectangleF(Pad + 32, cy, InnerW - 140, 32), MakeTrimFormat(StringAlignment.Near));

                    Rectangle rCancel = new Rectangle(Pad + InnerW - 102, cy + 3, 90, 26);
                    DrawPillButton(g, rCancel, L.T("Restore", "Вернуть"), "temp_cancel", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
                else
                {
                    string cap = L.T("Temp → ", "На время → ") + _tempTargetLabel;
                    using (Font tf = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
                    using (Brush tb = new SolidBrush(textMuted))
                        g.DrawString(cap, tf, tb, new RectangleF(Pad + 32, cy, InnerW - 196, 32), MakeTrimFormat(StringAlignment.Near));

                    int pw = 48;
                    int gap = 5;
                    int xEnd = Pad + InnerW - 12;
                    Rectangle b60 = new Rectangle(xEnd - pw, cy + 3, pw, 26);
                    Rectangle b30 = new Rectangle(b60.Left - gap - pw, cy + 3, pw, 26);
                    Rectangle b15 = new Rectangle(b30.Left - gap - pw, cy + 3, pw, 26);
                    DrawPillButton(g, b15, L.T("15m", "15 м"), "temp_15", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                    DrawPillButton(g, b30, L.T("30m", "30 м"), "temp_30", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                    DrawPillButton(g, b60, L.T("1h", "1 ч"), "temp_60", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
            }

            // 6. Flat Windows 11 Quick Settings Footer bar (no boxy borders!)
            Rectangle footerRect = new Rectangle(0, _footerY, w, _footerH);
            using (Brush fb = new SolidBrush(footerFill))
                g.FillRectangle(fb, footerRect);
            using (Pen fp = new Pen(dividerCol, 1f))
                g.DrawLine(fp, 0, _footerY, w, _footerY);

            string[] fIds = new string[] { "ft_router", "ft_log", "ft_refresh", "ft_settings" };
            string[] fGlyphs = new string[] { FluentGlyphs.Globe, FluentGlyphs.History, FluentGlyphs.Refresh, FluentGlyphs.Settings };
            string[] fLabels = new string[] { L.T("Router", "Роутер"), L.T("Log", "Журнал"), L.T("Sync", "Обнов."), L.T("Setup", "Опции") };
            int fw = (w - 20) / 4;
            for (int i = 0; i < 4; i++)
            {
                Rectangle fr = new Rectangle(10 + i * fw + 2, _footerY + 6, fw - 4, _footerH - 12);
                bool hov = _hoverId == fIds[i];
                bool prs = _pressId == fIds[i];
                if (hov || prs)
                {
                    using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(fr, 7))
                    using (Brush hb = new SolidBrush(prs ? pillPress : pillHover))
                        g.FillPath(hb, hp);
                }
                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = ThemeHelper.MakeIconFont(9.5f))
                    using (Brush ib = new SolidBrush(hov ? textPrimary : textMuted))
                        g.DrawString(fGlyphs[i], icf, ib, new RectangleF(fr.Left + 4, fr.Top, 22, fr.Height), MakeCenterFormat());
                    using (Font lf = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
                    using (Brush lb = new SolidBrush(hov ? textPrimary : textMuted))
                        g.DrawString(fLabels[i], lf, lb, new RectangleF(fr.Left + 25, fr.Top, fr.Width - 27, fr.Height), MakeTrimFormat(StringAlignment.Near));
                }
                else
                {
                    using (Font lf = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
                    using (Brush lb = new SolidBrush(hov ? textPrimary : textMuted))
                        g.DrawString(fLabels[i], lf, lb, fr, MakeCenterFormat());
                }
            }

            if (!acrylic)
            {
                using (Pen op = new Pen(_p.Border, 1f))
                    g.DrawRectangle(op, 0, 0, w - 1, h - 1);
            }
        }

        private void DrawGlassCard(Graphics g, Rectangle r, int radius, Color fill, Color border)
        {
            using (GraphicsPath p = ThemeHelper.CreateRoundedRect(r, radius))
            using (Brush bg = new SolidBrush(fill))
            using (Pen bp = new Pen(border, 1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(bp, p);
            }
        }

        private void DrawPillButton(Graphics g, Rectangle r, string text, string hitId, Color fill, Color hover, Color press, Color border, Color textCol, bool bold)
        {
            bool hov = _hoverId == hitId;
            bool prs = _pressId == hitId;
            Color bg = prs ? press : (hov ? hover : fill);
            using (GraphicsPath p = ThemeHelper.CreateRoundedRect(r, 6))
            using (Brush b = new SolidBrush(bg))
            using (Pen bp = new Pen(border, 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(bp, p);
            }
            using (Font f = ThemeHelper.MakeFont(7.9f, bold ? FontStyle.Bold : FontStyle.Regular))
            using (Brush tb = new SolidBrush(textCol))
                g.DrawString(text, f, tb, r, MakeCenterFormat());
        }

        private void DrawPillToggle(Graphics g, Rectangle track, bool isOn, bool dark)
        {
            using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(track, track.Height / 2))
            {
                if (isOn)
                {
                    using (Brush fb = new SolidBrush(_p.Accent))
                        g.FillPath(fb, tp);
                }
                else
                {
                    using (Pen bp = new Pen(dark ? Color.FromArgb(145, 255, 255, 255) : Color.FromArgb(130, 0, 0, 0), 1.2f))
                        g.DrawPath(bp, tp);
                }
            }
            int d = 12;
            int tx = isOn ? (track.Right - d - 4) : (track.Left + 4);
            int ty = track.Top + (track.Height - d) / 2;
            Color thumb = isOn ? _p.AccentText : (dark ? Color.FromArgb(208, 208, 208) : Color.FromArgb(92, 92, 92));
            using (Brush tb = new SolidBrush(thumb))
                g.FillEllipse(tb, tx, ty, d, d);
        }

        private static void DrawRoundedBadge(Graphics g, Rectangle br, Color badgeColor, string badge, int radius)
        {
            Color bottom = ThemeHelper.Blend(badgeColor, Color.Black, 0.22);
            using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, radius))
            using (LinearGradientBrush bbg = new LinearGradientBrush(br, badgeColor, bottom, LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(bbg, bp);
            }
            float bfs = (badge != null && badge.Length > 1) ? 10.5f : 13.0f;
            using (Font bf = new Font(ThemeHelper.DisplayFontName, bfs, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush btb = new SolidBrush(Color.White))
            {
                g.DrawString(string.IsNullOrEmpty(badge) ? "?" : badge.ToUpperInvariant(), bf, btb, new RectangleF(br.X, br.Y + 0.5f, br.Width, br.Height), MakeCenterFormat());
            }
        }

        private void DrawSparkline(Graphics g, Rectangle card, Color textMuted, Color dividerCol)
        {
            Color rxCol = Color.FromArgb(52, 211, 153);
            Color txCol = Color.FromArgb(96, 165, 250);
            if (!_p.IsDark)
            {
                rxCol = Color.FromArgb(5, 150, 105);
                txCol = Color.FromArgb(37, 99, 235);
            }

            string rxText = _hasSpeed ? ("↓ " + SpeedTracker.FormatSpeed(_rxRate)) : "↓ —";
            string txText = _hasSpeed ? ("↑ " + SpeedTracker.FormatSpeed(_txRate)) : "↑ —";
            using (Font bold = ThemeHelper.MakeFont(8.1f, FontStyle.Bold))
            {
                using (Brush br = new SolidBrush(rxCol))
                    g.DrawString(rxText, bold, br, new RectangleF(card.Left + 12, card.Top + 6, card.Width / 2 - 12, 16), MakeTrimFormat(StringAlignment.Near));
                using (Brush bt = new SolidBrush(txCol))
                    g.DrawString(txText, bold, bt, new RectangleF(card.Left + card.Width / 2, card.Top + 6, card.Width / 2 - 12, 16), MakeTrimFormat(StringAlignment.Far));
            }

            Rectangle chart = new Rectangle(card.Left + 12, card.Top + 26, card.Width - 24, Math.Max(16, card.Height - 34));
            using (Pen grid = new Pen(dividerCol, 1f))
            {
                grid.DashStyle = DashStyle.Dot;
                g.DrawLine(grid, chart.Left, chart.Top + chart.Height / 2, chart.Right, chart.Top + chart.Height / 2);
                g.DrawLine(grid, chart.Left, chart.Bottom, chart.Right, chart.Bottom);
            }

            int count = Math.Max(_rxHistory != null ? _rxHistory.Count : 0, _txHistory != null ? _txHistory.Count : 0);
            if (count < 2)
            {
                using (Font f = ThemeHelper.MakeFont(7.9f, FontStyle.Regular))
                using (Brush bm = new SolidBrush(textMuted))
                    g.DrawString(L.T("collecting samples...", "сбор статистики..."), f, bm, chart, MakeCenterFormat());
                return;
            }

            double maxVal = 10240.0;
            if (_rxHistory != null) for (int i = 0; i < _rxHistory.Count; i++) if (_rxHistory[i] > maxVal) maxVal = _rxHistory[i];
            if (_txHistory != null) for (int i = 0; i < _txHistory.Count; i++) if (_txHistory[i] > maxVal) maxVal = _txHistory[i];
            maxVal *= 1.15;

            DrawSparkSeries(g, chart, _txHistory, maxVal, txCol, 34);
            DrawSparkSeries(g, chart, _rxHistory, maxVal, rxCol, 52);
        }

        private static void DrawSparkSeries(Graphics g, Rectangle chart, List<double> values, double maxVal, Color color, int fillAlpha)
        {
            if (values == null || values.Count < 2) return;
            PointF[] pts = new PointF[values.Count];
            float dx = (float)chart.Width / (float)(values.Count - 1);
            for (int i = 0; i < values.Count; i++)
            {
                double norm = values[i] / maxVal;
                if (norm < 0) norm = 0;
                if (norm > 1) norm = 1;
                pts[i] = new PointF(chart.Left + i * dx, chart.Bottom - (float)(norm * (chart.Height - 2)));
            }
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
            using (Pen lp = new Pen(color, 1.7f))
            {
                lp.LineJoin = LineJoin.Round;
                lp.StartCap = LineCap.Round;
                lp.EndCap = LineCap.Round;
                g.DrawLines(lp, pts);
            }
        }

        private static StringFormat MakeCenterFormat()
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        private static StringFormat MakeTrimFormat(StringAlignment align)
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = align;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        private void PositionNearTray()
        {
            Point cursor = Cursor.Position;
            Screen scr = Screen.FromPoint(cursor);
            Rectangle wa = scr.WorkingArea;
            int x = Math.Min(wa.Right - Width - 12, Math.Max(wa.Left + 12, cursor.X - Width / 2));
            int y = wa.Bottom - Height - 12;
            if (cursor.Y < scr.Bounds.Top + 100) y = wa.Top + 12;
            Location = new Point(x, y);
        }
    }

    public class EventLogForm : Form
    {
        private readonly ThemePalette _p;
        private readonly ListBox _list;

        public EventLogForm()
        {
            _p = ThemeHelper.GetPalette(false);

            Text = L.T("Netcraze Profiles — Event Log", "Netcraze Profiles — Журнал событий");
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(640, 440);
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            Controls.Add(new FluentTitleBar(this, _p, Text, FluentGlyphs.History));

            FluentCard card = new FluentCard(_p)
            {
                Left = 18,
                Top = 48,
                Width = ClientSize.Width - 36,
                Height = ClientSize.Height - 122,
                CornerRadius = 9
            };

            _list = new ListBox
            {
                Left = 8,
                Top = 8,
                Width = card.Width - 16,
                Height = card.Height - 16,
                BorderStyle = BorderStyle.None,
                BackColor = _p.Surface,
                ForeColor = _p.Text,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26,
                IntegralHeight = false
            };
            _list.DrawItem += OnDrawLogItem;
            card.Controls.Add(_list);
            Controls.Add(card);

            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = _p.Surface
            };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnCopy = new ModernButton(_p, false)
            {
                IconGlyph = FluentGlyphs.Copy,
                Text = L.T("Copy all", "Копировать"),
                Left = 18,
                Top = 13,
                Width = 122,
                Height = 32
            };
            btnCopy.Click += (s, e) => CopyAll();

            ModernButton btnClear = new ModernButton(_p, false)
            {
                Text = L.T("Clear", "Очистить"),
                Left = 148,
                Top = 13,
                Width = 98,
                Height = 32
            };
            btnClear.Click += (s, e) => EventLog.Clear();

            ModernButton btnClose = new ModernButton(_p, true)
            {
                Text = L.T("Close", "Закрыть"),
                Left = ClientSize.Width - 118,
                Top = 13,
                Width = 100,
                Height = 32,
                DialogResult = DialogResult.OK
            };

            footer.Controls.Add(btnCopy);
            footer.Controls.Add(btnClear);
            footer.Controls.Add(btnClose);
            Controls.Add(footer);
            AcceptButton = btnClose;
            CancelButton = btnClose;

            RefreshItems();
            EventLog.Changed += OnLogChanged;
            FormClosed += (s, e) => EventLog.Changed -= OnLogChanged;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_p.Border, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private void OnLogChanged()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)RefreshItems); } catch { }
        }

        private void RefreshItems()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (EventLogEntry entry in EventLog.Snapshot())
                _list.Items.Add(entry);
            _list.EndUpdate();
        }

        private void OnDrawLogItem(object sender, DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (Brush bg = new SolidBrush(selected ? _p.HoverBack : _p.Surface))
                g.FillRectangle(bg, e.Bounds);

            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            EventLogEntry entry = _list.Items[e.Index] as EventLogEntry;
            if (entry == null) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush dot = new SolidBrush(EventLog.LevelColor(entry.Level)))
                g.FillEllipse(dot, e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - 7) / 2, 7, 7);

            string ts = entry.Timestamp.ToString("HH:mm:ss");
            Rectangle tsRect = new Rectangle(e.Bounds.X + 22, e.Bounds.Y, 60, e.Bounds.Height);
            TextRenderer.DrawText(g, ts, Font, tsRect, _p.MutedText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            Rectangle msgRect = new Rectangle(e.Bounds.X + 84, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 92), e.Bounds.Height);
            TextRenderer.DrawText(g, entry.Message, Font, msgRect, _p.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void CopyAll()
        {
            StringBuilder sb = new StringBuilder();
            foreach (EventLogEntry entry in EventLog.Snapshot())
            {
                sb.AppendLine(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss") + " [" + entry.Level + "] " + entry.Message);
            }
            try { Clipboard.SetText(sb.ToString()); } catch { }
        }
    }

    public class AutoRulesForm : Form
    {
        private readonly ThemePalette _p;
        private readonly List<PolicyInfo> _policies;
        private readonly List<AutoRule> _rules;
        private readonly Panel _rowsPanel;
        private readonly List<RuleRow> _rows = new List<RuleRow>();

        private class RuleRow
        {
            public ModernToggleSwitch Toggle;
            public TextBox TxtProcs;
            public ModernSelect CmbPolicy;
            public ModernButton BtnRemove;
            public Control[] All;
        }

        public List<AutoRule> ResultRules { get; private set; }

        public AutoRulesForm(List<AutoRule> currentRules, List<PolicyInfo> policies)
        {
            _p = ThemeHelper.GetPalette(false);
            _policies = policies ?? new List<PolicyInfo>();
            _rules = new List<AutoRule>();
            if (currentRules != null)
            {
                foreach (AutoRule r in currentRules)
                {
                    if (r == null) continue;
                    _rules.Add(new AutoRule { Processes = r.Processes ?? "", PolicyId = r.PolicyId ?? "", Enabled = r.Enabled });
                }
            }

            Text = L.T("Auto-Switch Rules (Process → Policy)", "Правила автопереключения (процесс → политика)");
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            ClientSize = new Size(624, 428);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            Controls.Add(new FluentTitleBar(this, _p, Text, FluentGlyphs.Lightning));

            Label hint = new Label
            {
                Text = L.T(
                    "First matching running process wins. These rules run in addition to the P2P → Default list.",
                    "Срабатывает первое совпавшее правило. Правила дополняют основной список P2P → Default."),
                Left = 20,
                Top = 46,
                Width = 584,
                Height = 20,
                ForeColor = _p.MutedText,
                Font = ThemeHelper.MakeFont(8.4f, FontStyle.Regular)
            };
            Controls.Add(hint);

            FluentCard card = new FluentCard(_p)
            {
                Left = 18,
                Top = 74,
                Width = 588,
                Height = 280,
                CornerRadius = 9
            };
            card.Controls.Add(new Label { Text = L.T("Processes (comma-separated)", "Процессы (через запятую)"), Left = 60, Top = 10, Width = 264, Height = 18, ForeColor = _p.MutedText, BackColor = Color.Transparent, Font = ThemeHelper.MakeFont(8.1f, FontStyle.Bold) });
            card.Controls.Add(new Label { Text = L.T("Target policy", "Политика"), Left = 336, Top = 10, Width = 190, Height = 18, ForeColor = _p.MutedText, BackColor = Color.Transparent, Font = ThemeHelper.MakeFont(8.1f, FontStyle.Bold) });
            card.AddDivider(34);

            _rowsPanel = new Panel
            {
                Left = 6,
                Top = 40,
                Width = 576,
                Height = 232,
                AutoScroll = true,
                BackColor = _p.Surface
            };
            card.Controls.Add(_rowsPanel);
            Controls.Add(card);

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = _p.Surface };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnAdd = new ModernButton(_p, false)
            {
                Text = L.T("+ Add rule", "+ Добавить"),
                Left = 18,
                Top = 13,
                Width = 122,
                Height = 32
            };
            btnAdd.Click += (s, e) => AddRow(new AutoRule { Processes = "", PolicyId = "", Enabled = true });

            ModernButton btnCancel = new ModernButton(_p, false)
            {
                Text = L.Cancel,
                Left = 508,
                Top = 13,
                Width = 98,
                Height = 32,
                DialogResult = DialogResult.Cancel
            };
            ModernButton btnSave = new ModernButton(_p, true)
            {
                Text = L.Save,
                Left = 398,
                Top = 13,
                Width = 102,
                Height = 32
            };
            btnSave.Click += OnSave;

            footer.Controls.Add(btnAdd);
            footer.Controls.Add(btnSave);
            footer.Controls.Add(btnCancel);
            Controls.Add(footer);
            AcceptButton = btnSave;
            CancelButton = btnCancel;

            foreach (AutoRule r in _rules) AddRow(r);
            if (_rows.Count == 0) AddRow(new AutoRule { Processes = "", PolicyId = "", Enabled = true });
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_p.Border, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private void AddRow(AutoRule rule)
        {
            RuleRow row = new RuleRow();
            row.Toggle = new ModernToggleSwitch(_p) { Checked = rule.Enabled, Width = 44, Height = 28 };
            row.TxtProcs = new TextBox { BorderStyle = BorderStyle.None, Text = rule.Processes ?? "" };
            ModernFieldHost host = new ModernFieldHost(_p, row.TxtProcs, 0, 0, 268, 30, new Padding(9, 6, 9, 5));

            row.CmbPolicy = new ModernSelect(_p, false) { Width = 194, Height = 30, MinDropDownWidth = 194 };
            row.CmbPolicy.Items.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
            int selIdx = 0;
            foreach (PolicyInfo p in _policies)
            {
                if (p == null || string.IsNullOrEmpty(p.Id)) continue;
                int idx = row.CmbPolicy.Items.Count;
                row.CmbPolicy.Items.Add(p);
                if (string.Equals(p.Id, rule.PolicyId, StringComparison.OrdinalIgnoreCase)) selIdx = idx;
            }
            row.CmbPolicy.SelectedIndex = selIdx;

            row.BtnRemove = new ModernButton(_p, false) { IconGlyph = FluentGlyphs.Close, Text = "", Width = 30, Height = 30 };
            row.BtnRemove.Click += (s, e) => RemoveRow(row);

            row.All = new Control[] { row.Toggle, host, row.CmbPolicy, row.BtnRemove };
            _rows.Add(row);
            foreach (Control c in row.All) _rowsPanel.Controls.Add(c);
            RelayoutRows();
        }

        private void RemoveRow(RuleRow row)
        {
            _rows.Remove(row);
            foreach (Control c in row.All)
            {
                _rowsPanel.Controls.Remove(c);
                c.Dispose();
            }
            RelayoutRows();
        }

        private void RelayoutRows()
        {
            int y = 4 - _rowsPanel.VerticalScroll.Value;
            foreach (RuleRow r in _rows)
            {
                r.Toggle.Left = 6; r.Toggle.Top = y + 1;
                r.All[1].Left = 54; r.All[1].Top = y;
                r.CmbPolicy.Left = 330; r.CmbPolicy.Top = y;
                r.BtnRemove.Left = 532; r.BtnRemove.Top = y;
                y += 38;
            }
        }

        private void OnSave(object sender, EventArgs e)
        {
            List<AutoRule> res = new List<AutoRule>();
            foreach (RuleRow r in _rows)
            {
                string procs = r.TxtProcs.Text.Trim();
                if (string.IsNullOrEmpty(procs)) continue;
                PolicyInfo pol = r.CmbPolicy.SelectedItem as PolicyInfo;
                res.Add(new AutoRule
                {
                    Processes = procs,
                    PolicyId = pol != null ? (pol.Id ?? "") : "",
                    Enabled = r.Toggle.Checked
                });
            }
            ResultRules = res;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class PolicyStylesForm : Form
    {
        private readonly ThemePalette _p;
        private readonly AppConfig _cfg;
        private readonly Panel _rowsPanel;
        private readonly List<StyleRow> _rows = new List<StyleRow>();

        private class StyleRow
        {
            public string PolicyId;
            public string DisplayName;
            public Color Color;
            public PictureBox Preview;
            public TextBox TxtBadge;
            public Panel ColorBtn;
        }

        public List<PolicyStyle> ResultStyles { get; private set; }

        public PolicyStylesForm(AppConfig cfg, List<PolicyInfo> policies)
        {
            _cfg = cfg;
            _p = ThemeHelper.GetPalette(false);

            Text = L.T("Policy Icons & Colors", "Иконки и цвета политик");
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            ClientSize = new Size(578, 428);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            Controls.Add(new FluentTitleBar(this, _p, Text, FluentGlyphs.Palette));

            Label hint = new Label
            {
                Text = L.T("Customize tray badge letter (1–2 chars) and color for each policy.", "Настройте букву (1–2 символа) и цвет иконки в трее для каждой политики."),
                Left = 20,
                Top = 46,
                Width = 538,
                Height = 20,
                ForeColor = _p.MutedText,
                Font = ThemeHelper.MakeFont(8.4f, FontStyle.Regular)
            };
            Controls.Add(hint);

            FluentCard card = new FluentCard(_p)
            {
                Left = 18,
                Top = 74,
                Width = 542,
                Height = 280,
                CornerRadius = 9
            };

            _rowsPanel = new Panel
            {
                Left = 8,
                Top = 8,
                Width = 526,
                Height = 264,
                AutoScroll = true,
                BackColor = _p.Surface
            };
            card.Controls.Add(_rowsPanel);
            Controls.Add(card);

            List<PolicyInfo> list = new List<PolicyInfo>();
            list.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
            if (policies != null)
            {
                foreach (PolicyInfo p in policies)
                {
                    if (p != null && !string.IsNullOrEmpty(p.Id)) list.Add(p);
                }
            }
            if (list.Count == 1 && !string.IsNullOrWhiteSpace(cfg.TargetPolicy))
            {
                list.Add(new PolicyInfo { Id = cfg.TargetPolicy, Description = cfg.TargetPolicyLabel });
            }

            int y = 4;
            foreach (PolicyInfo p in list)
            {
                AddStyleRow(p, y);
                y += 44;
            }

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = _p.Surface };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnCancel = new ModernButton(_p, false)
            {
                Text = L.Cancel,
                Left = 462,
                Top = 13,
                Width = 98,
                Height = 32,
                DialogResult = DialogResult.Cancel
            };
            ModernButton btnSave = new ModernButton(_p, true)
            {
                Text = L.Save,
                Left = 352,
                Top = 13,
                Width = 102,
                Height = 32
            };
            btnSave.Click += OnSave;

            footer.Controls.Add(btnSave);
            footer.Controls.Add(btnCancel);
            Controls.Add(footer);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_p.Border, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private void AddStyleRow(PolicyInfo pol, int y)
        {
            StyleRow row = new StyleRow();
            row.PolicyId = pol.Id ?? "";
            row.DisplayName = pol.DisplayName;
            row.Color = PolicyStyleHelper.ResolveColor(_cfg, row.PolicyId);
            string badge = PolicyStyleHelper.ResolveBadge(_cfg, row.PolicyId, row.DisplayName);

            row.Preview = new PictureBox
            {
                Left = 8,
                Top = y + 2,
                Width = 32,
                Height = 32,
                SizeMode = PictureBoxSizeMode.CenterImage,
                Image = PolicyStyleHelper.CreateBadgeBitmap(row.Color, badge, 30),
                BackColor = Color.Transparent
            };
            _rowsPanel.Controls.Add(row.Preview);

            Label lbl = new Label
            {
                Text = row.DisplayName,
                Left = 48,
                Top = y + 8,
                Width = 172,
                Height = 20,
                ForeColor = _p.Text,
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };
            _rowsPanel.Controls.Add(lbl);

            row.TxtBadge = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Text = badge,
                MaxLength = 2,
                TextAlign = HorizontalAlignment.Center
            };
            row.TxtBadge.TextChanged += (s, e) => RefreshPreview(row);
            ModernFieldHost badgeHost = new ModernFieldHost(_p, row.TxtBadge, 228, y + 3, 46, 29, new Padding(4, 6, 4, 5));
            _rowsPanel.Controls.Add(badgeHost);

            int sx = 288;
            for (int i = 0; i < PolicyStyleHelper.Swatches.Length; i++)
            {
                Color sw = PolicyStyleHelper.ParseColor(PolicyStyleHelper.Swatches[i], Color.Gray);
                Panel sp = new Panel { Left = sx, Top = y + 8, Width = 20, Height = 20, BackColor = Color.Transparent, Cursor = Cursors.Hand };
                sp.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Brush sb = new SolidBrush(sw))
                        e.Graphics.FillEllipse(sb, 1, 1, 18, 18);
                };
                sp.Click += (s, e) => { row.Color = sw; RefreshPreview(row); };
                _rowsPanel.Controls.Add(sp);
                sx += 24;
            }

            row.ColorBtn = new Panel { Left = sx + 6, Top = y + 5, Width = 26, Height = 26, BackColor = Color.Transparent, Cursor = Cursors.Hand };
            row.ColorBtn.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(1, 1, 24, 24);
                using (GraphicsPath rp = ThemeHelper.CreateRoundedRect(r, 6))
                using (Brush cb = new SolidBrush(row.Color))
                using (Pen bp = new Pen(_p.Text, 1.2f))
                {
                    e.Graphics.FillPath(cb, rp);
                    e.Graphics.DrawPath(bp, rp);
                }
            };
            row.ColorBtn.Click += (s, e) =>
            {
                using (ColorDialog cd = new ColorDialog { Color = row.Color, FullOpen = true })
                {
                    if (cd.ShowDialog(this) == DialogResult.OK)
                    {
                        row.Color = cd.Color;
                        RefreshPreview(row);
                    }
                }
            };
            _rowsPanel.Controls.Add(row.ColorBtn);
            _rows.Add(row);
        }

        private void RefreshPreview(StyleRow row)
        {
            string b = string.IsNullOrWhiteSpace(row.TxtBadge.Text) ? "?" : row.TxtBadge.Text.Trim().ToUpperInvariant();
            Image old = row.Preview.Image;
            row.Preview.Image = PolicyStyleHelper.CreateBadgeBitmap(row.Color, b, 30);
            if (old != null) old.Dispose();
            row.ColorBtn.Invalidate();
        }

        private void OnSave(object sender, EventArgs e)
        {
            List<PolicyStyle> res = new List<PolicyStyle>();
            foreach (StyleRow r in _rows)
            {
                res.Add(new PolicyStyle
                {
                    PolicyId = r.PolicyId,
                    Badge = r.TxtBadge.Text.Trim().ToUpperInvariant(),
                    ColorHex = PolicyStyleHelper.ToHex(r.Color)
                });
            }
            ResultStyles = res;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
