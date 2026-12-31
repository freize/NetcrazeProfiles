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
            Font = new Font("Segoe UI", 9f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Color fill;
            Color border;
            if (_active)
            {
                fill = _pressed
                    ? ThemeHelper.Blend(_p.Surface, _badgeColor, 0.34)
                    : (_hovered ? ThemeHelper.Blend(_p.Surface, _badgeColor, 0.28) : ThemeHelper.Blend(_p.Surface, _badgeColor, 0.20));
                border = _badgeColor;
            }
            else
            {
                fill = _pressed
                    ? _p.HoverBack
                    : (_hovered ? ThemeHelper.Blend(_p.Surface, _p.Accent, 0.16) : _p.Surface);
                border = _hovered ? ThemeHelper.Blend(_p.Border, _p.Accent, 0.45) : _p.Border;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 7))
            using (Brush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, _active ? 1.5f : 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // Badge squircle
            int bs = 26;
            Rectangle br = new Rectangle(10, (Height - bs) / 2, bs, bs);
            Color bottom = ThemeHelper.Blend(_badgeColor, Color.Black, 0.24);
            using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, 7))
            using (LinearGradientBrush bbg = new LinearGradientBrush(br, _badgeColor, bottom, LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(bbg, bp);
            }
            float bfs = _badge.Length > 1 ? 10.5f : 12.5f;
            using (Font bf = new Font("Segoe UI", bfs, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush btb = new SolidBrush(Color.White))
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(_badge, bf, btb, new RectangleF(br.X, br.Y + 0.5f, br.Width, br.Height), sf);
            }

            int rightPad = _active ? 22 : 8;
            Rectangle tr = new Rectangle(br.Right + 9, 2, Math.Max(10, Width - br.Right - 9 - rightPad), Height - 4);
            TextRenderer.DrawText(
                g,
                _label,
                Font,
                tr,
                _p.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_active)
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

    public class FlyoutForm : Form
    {
        private readonly ThemePalette _p;
        private readonly AppConfig _cfg;
        private readonly List<PolicyInfo> _policies;
        private readonly string _currentPolicy;
        private readonly List<WanInfo> _wans;
        private readonly bool _statusOk;
        private readonly bool _authPaused;
        private readonly bool _autoSwitched;
        private readonly string _matchedProc;
        private readonly DateTime _pauseUntilUtc;
        private readonly DateTime _tempSwitchUntilUtc;
        private readonly string _tempSwitchLabel;
        private readonly int _pingMs;
        private readonly bool _awayMode;
        private readonly List<double> _rxHistory;
        private readonly List<double> _txHistory;
        private readonly double _rxRate;
        private readonly double _txRate;
        private readonly bool _hasSpeed;
        private readonly Func<string, string, Task> _onSelectPolicy;
        private readonly Action<int> _onTempSwitchMinutes;
        private readonly Action _onToggleAuto;
        private readonly Action<int> _onPauseMinutes;
        private readonly Action _onOpenRouter;
        private readonly Action _onOpenLog;
        private readonly Action _onRefresh;
        private readonly Action _onOpenSettings;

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

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            Font = new Font("Segoe UI", 9.25f);
            BackColor = _p.Back;
            ForeColor = _p.Text;

            BuildUi();
            PositionNearTray();

            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            Deactivate += (s, e) => { try { Close(); } catch { } };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_p.Border, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        private void BuildUi()
        {
            const int formW = 368;
            const int pad = 16;
            const int innerW = formW - pad * 2;
            int y = 14;

            // Header: app badge + device name + current status
            string curLabel = ResolvePolicyLabel(_currentPolicy);
            Color curColor = _statusOk ? PolicyStyleHelper.ResolveColor(_cfg, _currentPolicy) : Color.FromArgb(100, 116, 139);
            string curBadge = _statusOk ? PolicyStyleHelper.ResolveBadge(_cfg, _currentPolicy, curLabel) : "?";
            if (_autoSwitched && _statusOk)
            {
                curColor = Color.FromArgb(245, 158, 11);
                curBadge = "P";
            }

            PictureBox pic = new PictureBox
            {
                Left = pad,
                Top = y + 2,
                Width = 34,
                Height = 34,
                SizeMode = PictureBoxSizeMode.CenterImage,
                Image = PolicyStyleHelper.CreateBadgeBitmap(curColor, curBadge, 32),
                BackColor = Color.Transparent
            };
            Controls.Add(pic);

            string devName = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
            if (string.IsNullOrWhiteSpace(devName)) devName = "Netcraze Profiles";

            int pingPillW = 76;
            Label lblTitle = new Label
            {
                Text = devName,
                Left = pad + 44,
                Top = y,
                Width = innerW - 44 - pingPillW - 4,
                Height = 20,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = _p.Text,
                AutoEllipsis = true
            };
            Controls.Add(lblTitle);

            // Ping latency badge
            if (_pingMs != int.MinValue && !_awayMode)
            {
                Color pCol = PingMonitor.LatencyColor(_pingMs, _p.MutedText);
                string pTxt = PingMonitor.Format(_pingMs);
                Panel pingBadge = new Panel
                {
                    Left = formW - pad - pingPillW,
                    Top = y + 1,
                    Width = pingPillW,
                    Height = 20,
                    BackColor = Color.Transparent
                };
                pingBadge.Paint += (s, e) =>
                {
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = new Rectangle(0, 0, pingBadge.Width - 1, pingBadge.Height - 1);
                    using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(r, 9))
                    using (Brush bg = new SolidBrush(ThemeHelper.Blend(_p.Surface, pCol, 0.20)))
                    using (Pen pen = new Pen(Color.FromArgb(130, pCol.R, pCol.G, pCol.B), 1f))
                    {
                        g.FillPath(bg, bp);
                        g.DrawPath(pen, bp);
                    }
                    using (Font pf = new Font("Segoe UI", 7.6f, FontStyle.Bold))
                    {
                        TextRenderer.DrawText(g, pTxt, pf, r, pCol, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                };
                Controls.Add(pingBadge);
            }

            string statusText;
            if (_awayMode) statusText = L.T("Away (paused)", "Вне дома (пауза)");
            else if (!_statusOk) statusText = _authPaused ? L.AuthPaused : L.Disconnected;
            else if (_autoSwitched && !string.IsNullOrEmpty(_matchedProc)) statusText = curLabel + " (" + L.AutoLabel + ": " + _matchedProc + ")";
            else statusText = curLabel;

            Label lblSub = new Label
            {
                Text = statusText,
                Left = pad + 44,
                Top = y + 20,
                Width = innerW - 44,
                Height = 18,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = _p.MutedText,
                AutoEllipsis = true
            };
            Controls.Add(lblSub);
            y += 46;

            // All WAN / ISP providers card
            if (_wans.Count > 0)
            {
                const int wanRowH = 26;
                const int wanPadY = 4;
                int cardH = _wans.Count * wanRowH + wanPadY * 2;
                List<WanInfo> wanList = _wans;

                Panel wanCard = new Panel
                {
                    Left = pad,
                    Top = y,
                    Width = innerW,
                    Height = cardH,
                    BackColor = _p.Surface
                };
                wanCard.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath wp = ThemeHelper.CreateRoundedRect(new Rectangle(0, 0, wanCard.Width - 1, wanCard.Height - 1), 6))
                    using (Pen pen = new Pen(_p.Border, 1f))
                    {
                        e.Graphics.DrawPath(pen, wp);
                    }
                    for (int i = 0; i < wanList.Count; i++)
                    {
                        WanInfo wi = wanList[i];
                        int ry = wanPadY + i * wanRowH;
                        if (i > 0)
                        {
                            using (Pen sp = new Pen(_p.Separator, 1f))
                                e.Graphics.DrawLine(sp, 10, ry, wanCard.Width - 10, ry);
                        }
                        Color dotColor;
                        if (wi.Connected && wi.IsDefaultGw) dotColor = Color.FromArgb(16, 185, 129);
                        else if (wi.Connected) dotColor = Color.FromArgb(59, 130, 246);
                        else if (wi.Link) dotColor = Color.FromArgb(245, 158, 11);
                        else dotColor = Color.FromArgb(239, 68, 68);
                        using (Brush dot = new SolidBrush(dotColor))
                            e.Graphics.FillEllipse(dot, 10, ry + (wanRowH - 8) / 2, 8, 8);
                    }
                };

                for (int i = 0; i < _wans.Count; i++)
                {
                    WanInfo w = _wans[i];
                    int ry = wanPadY + i * wanRowH;
                    string tag = w.IsDefaultGw ? " ★" : "";
                    string stateText;
                    if (w.Connected)
                        stateText = string.IsNullOrWhiteSpace(w.Ip) ? L.T("online", "онлайн") : w.Ip;
                    else if (w.Link)
                        stateText = L.T("no IP", "нет IP");
                    else
                        stateText = L.T("offline", "нет связи");

                    bool hasCopy = w.Connected && !string.IsNullOrWhiteSpace(w.Ip);
                    int textRightPad = hasCopy ? 64 : 10;

                    Label lblName = new Label
                    {
                        Text = w.DisplayName + tag,
                        Left = 24,
                        Top = ry + 4,
                        Width = innerW - 24 - textRightPad - 96,
                        Height = 18,
                        Font = new Font("Segoe UI", 8.3f, w.IsDefaultGw ? FontStyle.Bold : FontStyle.Regular),
                        ForeColor = w.Connected ? _p.Text : _p.MutedText,
                        BackColor = Color.Transparent,
                        AutoEllipsis = true
                    };
                    wanCard.Controls.Add(lblName);

                    Label lblIp = new Label
                    {
                        Text = stateText,
                        Left = innerW - textRightPad - 96,
                        Top = ry + 4,
                        Width = 92,
                        Height = 18,
                        Font = new Font("Segoe UI", 8.2f),
                        ForeColor = w.Connected ? _p.MutedText : Color.FromArgb(239, 68, 68),
                        BackColor = Color.Transparent,
                        TextAlign = ContentAlignment.TopRight
                    };
                    wanCard.Controls.Add(lblIp);

                    if (hasCopy)
                    {
                        string ipToCopy = w.Ip;
                        ModernButton btnCopy = new ModernButton(_p, false)
                        {
                            Text = L.T("Copy", "Коп."),
                            Left = innerW - 58,
                            Top = ry + 2,
                            Width = 52,
                            Height = 22,
                            Font = new Font("Segoe UI", 7.8f)
                        };
                        btnCopy.Click += (s, e) =>
                        {
                            try
                            {
                                Clipboard.SetText(ipToCopy);
                                btnCopy.Text = L.T("OK!", "ОК!");
                                EventLog.Add(LogLevel.Info, L.T("Copied IP: ", "Скопирован IP: ") + ipToCopy);
                            }
                            catch { }
                        };
                        wanCard.Controls.Add(btnCopy);
                    }
                }
                Controls.Add(wanCard);
                y += cardH + 8;
            }

            // Live speed sparkline card
            if (!_awayMode && (_hasSpeed || _statusOk))
            {
                SparklineControl spark = new SparklineControl(_p, _rxHistory, _txHistory, _rxRate, _txRate, _hasSpeed)
                {
                    Left = pad,
                    Top = y,
                    Width = innerW,
                    Height = 62
                };
                Controls.Add(spark);
                y += 70;
            }

            // Policy tiles grid (2 columns)
            List<PolicyInfo> tilesList = new List<PolicyInfo>();
            tilesList.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
            foreach (PolicyInfo p in _policies)
            {
                if (p != null && !string.IsNullOrEmpty(p.Id)) tilesList.Add(p);
            }
            if (tilesList.Count == 1 && !string.IsNullOrWhiteSpace(_cfg.TargetPolicy))
            {
                tilesList.Add(new PolicyInfo
                {
                    Id = _cfg.TargetPolicy,
                    Description = string.IsNullOrWhiteSpace(_cfg.TargetPolicyLabel) ? _cfg.TargetPolicy : _cfg.TargetPolicyLabel
                });
            }

            Label lblSec = new Label
            {
                Text = L.T("Policies (this PC)", "Политики (этот ПК)"),
                Left = pad,
                Top = y,
                Width = innerW,
                Height = 18,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                ForeColor = _p.MutedText
            };
            Controls.Add(lblSec);
            y += 22;

            const int colGap = 8;
            const int tileH = 44;
            int colW = (innerW - colGap) / 2;
            for (int i = 0; i < tilesList.Count; i++)
            {
                PolicyInfo pol = tilesList[i];
                int col = i % 2;
                int row = i / 2;
                bool active = string.Equals(_currentPolicy, pol.Id ?? "", StringComparison.OrdinalIgnoreCase);
                string shortName = string.IsNullOrEmpty(pol.Id)
                    ? "Default"
                    : (string.IsNullOrWhiteSpace(pol.Description) ? pol.Id : pol.Description);
                Color color = PolicyStyleHelper.ResolveColor(_cfg, pol.Id);
                string badge = PolicyStyleHelper.ResolveBadge(_cfg, pol.Id, shortName);

                PolicyTile tile = new PolicyTile(_p, pol.Id, shortName, color, badge, active)
                {
                    Left = pad + col * (colW + colGap),
                    Top = y + row * (tileH + colGap),
                    Width = colW,
                    Height = tileH
                };
                tile.Click += async (s, e) =>
                {
                    Close();
                    if (_onSelectPolicy != null) await _onSelectPolicy(tile.PolicyId, tile.LabelText);
                };
                Controls.Add(tile);
            }
            int rows = (tilesList.Count + 1) / 2;
            y += rows * tileH + Math.Max(0, rows - 1) * colGap + 14;

            // Separator
            Controls.Add(new Panel { Left = pad, Top = y, Width = innerW, Height = 1, BackColor = _p.Separator });
            y += 12;

            // Auto-switch row with pause button
            bool isPaused = _pauseUntilUtc > DateTime.UtcNow;
            string autoBtnText = _cfg.AutoSwitchEnabled
                ? (isPaused ? L.T("Auto: paused", "Авто: пауза") : L.T("Auto: ON", "Авто: ВКЛ"))
                : L.T("Auto: OFF", "Авто: ВЫКЛ");

            ModernButton btnAuto = new ModernButton(_p, _cfg.AutoSwitchEnabled && !isPaused)
            {
                Text = autoBtnText,
                Left = pad,
                Top = y,
                Width = 112,
                Height = 28,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnAuto.Click += (s, e) =>
            {
                Close();
                if (_onToggleAuto != null) _onToggleAuto();
            };
            Controls.Add(btnAuto);

            if (isPaused)
            {
                int minsLeft = Math.Max(1, (int)Math.Ceiling((_pauseUntilUtc - DateTime.UtcNow).TotalMinutes));
                ModernButton btnResume = new ModernButton(_p, false)
                {
                    Text = L.T("Resume (" + minsLeft + "m)", "Возобн. (" + minsLeft + "м)"),
                    Left = pad + 120,
                    Top = y,
                    Width = innerW - 120,
                    Height = 28,
                    Font = new Font("Segoe UI", 8.25f)
                };
                btnResume.Click += (s, e) => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(0); };
                Controls.Add(btnResume);
            }
            else
            {
                ModernButton btnP30 = new ModernButton(_p, false)
                {
                    Text = L.T("Pause 30m", "Пауза 30м"),
                    Left = pad + 120,
                    Top = y,
                    Width = 104,
                    Height = 28,
                    Font = new Font("Segoe UI", 8.25f)
                };
                btnP30.Click += (s, e) => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(30); };
                Controls.Add(btnP30);

                ModernButton btnP60 = new ModernButton(_p, false)
                {
                    Text = L.T("Pause 1h", "Пауза 1ч"),
                    Left = pad + 232,
                    Top = y,
                    Width = innerW - 232,
                    Height = 28,
                    Font = new Font("Segoe UI", 8.25f)
                };
                btnP60.Click += (s, e) => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(60); };
                Controls.Add(btnP60);
            }
            y += 34;

            // Temporary timed switch row
            bool isTempActive = _tempSwitchUntilUtc > DateTime.UtcNow;
            if (isTempActive)
            {
                int minsLeft = Math.Max(1, (int)Math.Ceiling((_tempSwitchUntilUtc - DateTime.UtcNow).TotalMinutes));
                Label lblTemp = new Label
                {
                    Text = L.T("Timer: ", "Таймер: ") + _tempSwitchLabel + " (" + minsLeft + L.T("m", "м") + ")",
                    Left = pad,
                    Top = y + 5,
                    Width = innerW - 102,
                    Height = 18,
                    Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                    ForeColor = _p.Accent,
                    AutoEllipsis = true
                };
                Controls.Add(lblTemp);

                ModernButton btnCancelTemp = new ModernButton(_p, false)
                {
                    Text = L.T("Cancel timer", "Отменить"),
                    Left = formW - pad - 96,
                    Top = y,
                    Width = 96,
                    Height = 26,
                    Font = new Font("Segoe UI", 8.0f)
                };
                btnCancelTemp.Click += (s, e) => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(0); };
                Controls.Add(btnCancelTemp);
            }
            else
            {
                Label lblTempCap = new Label
                {
                    Text = L.T("Temp switch:", "На время:"),
                    Left = pad,
                    Top = y + 5,
                    Width = 86,
                    Height = 18,
                    Font = new Font("Segoe UI", 8.2f),
                    ForeColor = _p.MutedText
                };
                Controls.Add(lblTempCap);

                int tx = pad + 90;
                int tw = (innerW - 90 - 12) / 3;
                int[] durations = new int[] { 15, 30, 60 };
                string[] labels = L.IsRu
                    ? new string[] { "15 мин", "30 мин", "1 час" }
                    : new string[] { "15 min", "30 min", "1 hour" };
                for (int i = 0; i < durations.Length; i++)
                {
                    int mins = durations[i];
                    ModernButton bt = new ModernButton(_p, false)
                    {
                        Text = labels[i],
                        Left = tx + i * (tw + 6),
                        Top = y,
                        Width = tw,
                        Height = 26,
                        Font = new Font("Segoe UI", 8.0f)
                    };
                    bt.Click += (s, e) => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(mins); };
                    Controls.Add(bt);
                }
            }
            y += 36;

            // Footer quick actions bar
            Panel footer = new Panel
            {
                Left = 1,
                Top = y,
                Width = formW - 2,
                Height = 46,
                BackColor = _p.Surface
            };
            footer.Controls.Add(new Panel { Left = 0, Top = 0, Width = formW - 2, Height = 1, BackColor = _p.Separator });

            int bw = (innerW - 18) / 4;
            ModernButton bRouter = MakeFooterBtn(L.T("Router", "Роутер"), pad - 1, 9, bw);
            bRouter.Click += (s, e) => { Close(); if (_onOpenRouter != null) _onOpenRouter(); };
            ModernButton bLog = MakeFooterBtn(L.T("Log", "Журнал"), pad - 1 + (bw + 6), 9, bw);
            bLog.Click += (s, e) => { Close(); if (_onOpenLog != null) _onOpenLog(); };
            ModernButton bRefresh = MakeFooterBtn(L.T("Refresh", "Обновить"), pad - 1 + (bw + 6) * 2, 9, bw);
            bRefresh.Click += (s, e) => { Close(); if (_onRefresh != null) _onRefresh(); };
            ModernButton bSettings = MakeFooterBtn(L.T("Settings", "Настройки"), pad - 1 + (bw + 6) * 3, 9, bw);
            bSettings.Click += (s, e) => { Close(); if (_onOpenSettings != null) _onOpenSettings(); };

            footer.Controls.Add(bRouter);
            footer.Controls.Add(bLog);
            footer.Controls.Add(bRefresh);
            footer.Controls.Add(bSettings);
            Controls.Add(footer);

            ClientSize = new Size(formW, footer.Bottom + 1);
        }

        private ModernButton MakeFooterBtn(string text, int left, int top, int width)
        {
            return new ModernButton(_p, false)
            {
                Text = text,
                Left = left,
                Top = top,
                Width = width,
                Height = 28,
                Font = new Font("Segoe UI", 8.25f)
            };
        }

        private string ResolvePolicyLabel(string id)
        {
            if (string.IsNullOrEmpty(id)) return L.DefaultPolicy;
            foreach (PolicyInfo p in _policies)
            {
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                    return string.IsNullOrWhiteSpace(p.Description) ? p.Id : p.Description;
            }
            if (string.Equals(id, _cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(_cfg.TargetPolicyLabel))
                return _cfg.TargetPolicyLabel;
            return id;
        }

        private void PositionNearTray()
        {
            Point cursor = Cursor.Position;
            Screen scr = Screen.FromPoint(cursor);
            Rectangle wa = scr.WorkingArea;
            int x = Math.Min(wa.Right - Width - 10, Math.Max(wa.Left + 10, cursor.X - Width / 2));
            int y = wa.Bottom - Height - 10;
            if (cursor.Y < scr.Bounds.Top + 100) y = wa.Top + 10;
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
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(460, 320);
            ClientSize = new Size(600, 400);
            Font = new Font("Segoe UI", 9f);
            BackColor = _p.Back;
            ForeColor = _p.Text;

            _list = new ListBox
            {
                Left = 16,
                Top = 14,
                Width = ClientSize.Width - 32,
                Height = ClientSize.Height - 78,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = BorderStyle.None,
                BackColor = _p.Surface,
                ForeColor = _p.Text,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 24,
                IntegralHeight = false
            };
            _list.DrawItem += OnDrawLogItem;
            Controls.Add(_list);

            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                BackColor = _p.Surface
            };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnCopy = new ModernButton(_p, false)
            {
                Text = L.T("Copy all", "Копировать"),
                Left = 16,
                Top = 11,
                Width = 104,
                Height = 30
            };
            btnCopy.Click += (s, e) => CopyAll();

            ModernButton btnClear = new ModernButton(_p, false)
            {
                Text = L.T("Clear", "Очистить"),
                Left = 128,
                Top = 11,
                Width = 96,
                Height = 30
            };
            btnClear.Click += (s, e) => EventLog.Clear();

            ModernButton btnClose = new ModernButton(_p, true)
            {
                Text = L.T("Close", "Закрыть"),
                Left = ClientSize.Width - 112,
                Top = 11,
                Width = 96,
                Height = 30,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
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
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark);
        }

        private void OnLogChanged()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((Action)RefreshItems);
            }
            catch { }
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
                g.FillEllipse(dot, e.Bounds.X + 10, e.Bounds.Y + (e.Bounds.Height - 7) / 2, 7, 7);

            string ts = entry.Timestamp.ToString("HH:mm:ss");
            Rectangle tsRect = new Rectangle(e.Bounds.X + 24, e.Bounds.Y, 58, e.Bounds.Height);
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
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9f);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            ClientSize = new Size(610, 390);

            Label hint = new Label
            {
                Text = L.T(
                    "First matching running process wins. These rules run in addition to the P2P → Default list.",
                    "Срабатывает первое совпавшее правило. Правила дополняют основной список P2P → Default."),
                Left = 18,
                Top = 14,
                Width = 574,
                Height = 20,
                ForeColor = _p.MutedText,
                Font = new Font("Segoe UI", 8.5f)
            };
            Controls.Add(hint);

            Controls.Add(new Label { Text = L.T("Processes (comma-separated)", "Процессы (через запятую)"), Left = 64, Top = 42, Width = 264, Height = 18, ForeColor = _p.MutedText, Font = new Font("Segoe UI", 8.25f) });
            Controls.Add(new Label { Text = L.T("Target policy", "Политика"), Left = 344, Top = 42, Width = 190, Height = 18, ForeColor = _p.MutedText, Font = new Font("Segoe UI", 8.25f) });

            _rowsPanel = new Panel
            {
                Left = 14,
                Top = 62,
                Width = 582,
                Height = 262,
                AutoScroll = true,
                BackColor = _p.Back
            };
            Controls.Add(_rowsPanel);

            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                BackColor = _p.Surface
            };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnAdd = new ModernButton(_p, false)
            {
                Text = L.T("+ Add rule", "+ Добавить"),
                Left = 18,
                Top = 11,
                Width = 118,
                Height = 31
            };
            btnAdd.Click += (s, e) => AddRow(new AutoRule { Processes = "", PolicyId = "", Enabled = true });

            ModernButton btnCancel = new ModernButton(_p, false)
            {
                Text = L.Cancel,
                Left = 496,
                Top = 11,
                Width = 96,
                Height = 31,
                DialogResult = DialogResult.Cancel
            };
            ModernButton btnSave = new ModernButton(_p, true)
            {
                Text = L.Save,
                Left = 388,
                Top = 11,
                Width = 98,
                Height = 31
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
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark);
        }

        private void AddRow(AutoRule rule)
        {
            RuleRow row = new RuleRow();
            row.Toggle = new ModernToggleSwitch(_p) { Checked = rule.Enabled, Width = 40, Height = 28 };
            row.TxtProcs = new TextBox { BorderStyle = BorderStyle.None, Text = rule.Processes ?? "" };
            ModernFieldHost host = new ModernFieldHost(_p, row.TxtProcs, 0, 0, 272, 29, new Padding(8, 6, 8, 5));

            row.CmbPolicy = new ModernSelect(_p, false) { Width = 196, Height = 29, MinDropDownWidth = 196 };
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

            row.BtnRemove = new ModernButton(_p, false) { Text = "×", Width = 30, Height = 29, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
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
                r.Toggle.Left = 4; r.Toggle.Top = y + 1;
                r.All[1].Left = 50; r.All[1].Top = y;
                r.CmbPolicy.Left = 330; r.CmbPolicy.Top = y;
                r.BtnRemove.Left = 534; r.BtnRemove.Top = y;
                y += 37;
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
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9f);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            ClientSize = new Size(560, 390);

            Label hint = new Label
            {
                Text = L.T("Customize tray badge letter (1–2 chars) and color for each policy.", "Настройте букву (1–2 символа) и цвет иконки в трее для каждой политики."),
                Left = 18,
                Top = 14,
                Width = 524,
                Height = 20,
                ForeColor = _p.MutedText,
                Font = new Font("Segoe UI", 8.5f)
            };
            Controls.Add(hint);

            _rowsPanel = new Panel
            {
                Left = 14,
                Top = 44,
                Width = 532,
                Height = 280,
                AutoScroll = true,
                BackColor = _p.Back
            };
            Controls.Add(_rowsPanel);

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
                y += 42;
            }

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = _p.Surface };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnCancel = new ModernButton(_p, false)
            {
                Text = L.Cancel,
                Left = 446,
                Top = 11,
                Width = 96,
                Height = 31,
                DialogResult = DialogResult.Cancel
            };
            ModernButton btnSave = new ModernButton(_p, true)
            {
                Text = L.Save,
                Left = 338,
                Top = 11,
                Width = 98,
                Height = 31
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
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark);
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
                Width = 30,
                Height = 30,
                SizeMode = PictureBoxSizeMode.CenterImage,
                Image = PolicyStyleHelper.CreateBadgeBitmap(row.Color, badge, 28)
            };
            _rowsPanel.Controls.Add(row.Preview);

            Label lbl = new Label
            {
                Text = row.DisplayName,
                Left = 46,
                Top = y + 7,
                Width = 178,
                Height = 20,
                ForeColor = _p.Text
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
            ModernFieldHost badgeHost = new ModernFieldHost(_p, row.TxtBadge, 232, y + 2, 48, 29, new Padding(4, 6, 4, 5));
            _rowsPanel.Controls.Add(badgeHost);

            // Quick color swatches
            int sx = 294;
            for (int i = 0; i < PolicyStyleHelper.Swatches.Length; i++)
            {
                Color sw = PolicyStyleHelper.ParseColor(PolicyStyleHelper.Swatches[i], Color.Gray);
                Panel sp = new Panel { Left = sx, Top = y + 7, Width = 20, Height = 20, BackColor = sw, Cursor = Cursors.Hand };
                sp.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Pen bp = new Pen(_p.Border, 1f))
                        e.Graphics.DrawRectangle(bp, 0, 0, sp.Width - 1, sp.Height - 1);
                };
                sp.Click += (s, e) => { row.Color = sw; RefreshPreview(row); };
                _rowsPanel.Controls.Add(sp);
                sx += 24;
            }

            row.ColorBtn = new Panel { Left = sx + 4, Top = y + 5, Width = 26, Height = 24, BackColor = row.Color, Cursor = Cursors.Hand };
            row.ColorBtn.Paint += (s, e) =>
            {
                using (Pen bp = new Pen(_p.Text, 1f))
                    e.Graphics.DrawRectangle(bp, 0, 0, row.ColorBtn.Width - 1, row.ColorBtn.Height - 1);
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
            row.Preview.Image = PolicyStyleHelper.CreateBadgeBitmap(row.Color, b, 28);
            if (old != null) old.Dispose();
            row.ColorBtn.BackColor = row.Color;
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
