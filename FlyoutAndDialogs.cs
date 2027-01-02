using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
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
        private SpeedTracker _speedTracker;
        private PingTracker _pingTracker;
        private SystemStatsTracker _sysTracker;
        private PolicyEventTracker _policyEvents;
        private string _selectedChartKey = SpeedTracker.AllSeriesKey;
        private Action<string> _onChartKeyChanged;
        private Action _onOpenMonitor;
        private List<HostInfo> _hosts = new List<HostInfo>();
        private Func<string, string, string, Task> _onSwitchHostPolicy;
        private Action<string, string> _onWakeHost;
        private bool _showDevicesView;
        private Timer _fadeTimer;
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

        private class ChartChip
        {
            public string Key;
            public string Label;
            public Rectangle Rect;
        }

        private readonly List<HitRegion> _hits = new List<HitRegion>();
        private readonly List<ChartChip> _chartChips = new List<ChartChip>();
        private readonly List<PolicyInfo> _tilePolicies = new List<PolicyInfo>();
        private Rectangle _sparkBodyRect;
        private Rectangle _sparkExpandRect;
        private bool _acrylicActive;
        private float _s = 1.0f;
        private Color _accentFill;
        private Color _accentFg;
        private string _hoverId = "";
        private string _pressId = "";
        private string _copiedIp = "";
        private Point _mousePt = new Point(-999, -999);

        private const int BaseW = 368;
        private const int BasePad = 14;
        private const int BaseInnerW = BaseW - BasePad * 2;
        private int _formW;
        private int _pad;
        private int _innerW;

        // Cached layout coordinates (in physical pixels)
        private int _headerY;
        private Rectangle _devicesBtnRect;
        private int _devicesCardY;
        private int _devicesCardH;
        private List<HostInfo> _displayHosts = new List<HostInfo>();
        private int _wanCardY;
        private int _wanCardH;
        private int _sparkY;
        private int _sparkH;
        private int _tilesY;
        private int _tileCols;
        private int _tileH;
        private int _tileGap;
        private int _ctrlCardY;
        private int _ctrlCardH;
        private int _ctrlDividerY;
        private int _footerY;
        private int _footerH;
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
            _speedTracker = speedTracker;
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
            _s = FluentNative.GetDpiScale(IntPtr.Zero);
            _accentFill = FluentNative.GetWin11AccentFill(_p.IsDark);
            _accentFg = GlassRender.GetReadableForeground(_accentFill);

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

        public void AttachTelemetry(
            PingTracker pingTracker,
            SystemStatsTracker sysTracker,
            string selectedChartKey,
            Action<string> onChartKeyChanged,
            Action onOpenMonitor,
            PolicyEventTracker policyEvents = null)
        {
            _pingTracker = pingTracker;
            _sysTracker = sysTracker;
            _policyEvents = policyEvents;
            if (!string.IsNullOrEmpty(selectedChartKey))
                _selectedChartKey = selectedChartKey;
            _onChartKeyChanged = onChartKeyChanged;
            _onOpenMonitor = onOpenMonitor;
            ComputeLayout();
            PositionNearTray();
            Invalidate();
        }

        public void AttachDevices(
            List<HostInfo> hosts,
            Func<string, string, string, Task> onSwitchHostPolicy,
            Action<string, string> onWakeHost)
        {
            _hosts = hosts != null ? new List<HostInfo>(hosts) : new List<HostInfo>();
            _onSwitchHostPolicy = onSwitchHostPolicy;
            _onWakeHost = onWakeHost;
            ComputeLayout();
            PositionNearTray();
            Invalidate();
        }

        private List<HostInfo> BuildDisplayHosts()
        {
            List<HostInfo> pinned = new List<HostInfo>();
            List<HostInfo> online = new List<HostInfo>();
            List<HostInfo> offline = new List<HostInfo>();
            string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);

            for (int i = 0; i < _hosts.Count; i++)
            {
                HostInfo h = _hosts[i];
                if (h == null || string.IsNullOrEmpty(h.Mac)) continue;
                if (_cfg.IsPinned(h.Mac)) pinned.Add(h);
                else if (h.Active) online.Add(h);
                else offline.Add(h);
            }

            pinned.Sort((a, b) =>
            {
                bool at = string.Equals(a.Mac, targetMac, StringComparison.OrdinalIgnoreCase);
                bool bt = string.Equals(b.Mac, targetMac, StringComparison.OrdinalIgnoreCase);
                if (at != bt) return at ? -1 : 1;
                if (a.Active != b.Active) return a.Active ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            online.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            offline.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));

            List<HostInfo> result = new List<HostInfo>();
            for (int i = 0; i < pinned.Count && result.Count < 7; i++) result.Add(pinned[i]);
            for (int i = 0; i < online.Count && result.Count < 7; i++) result.Add(online[i]);
            if (result.Count < 4)
            {
                for (int i = 0; i < offline.Count && result.Count < 4; i++) result.Add(offline[i]);
            }
            return result;
        }

        private string GetNextPolicyId(string currentId)
        {
            if (_tilePolicies.Count == 0) return "";
            int idx = -1;
            for (int i = 0; i < _tilePolicies.Count; i++)
            {
                if (string.Equals(_tilePolicies[i].Id ?? "", currentId ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            int nextIdx = (idx + 1) % _tilePolicies.Count;
            return _tilePolicies[nextIdx].Id ?? "";
        }

        private void ToggleDevicesView()
        {
            int oldBottom = Bottom;
            _showDevicesView = !_showDevicesView;
            ComputeLayout();
            Screen scr = Screen.FromPoint(Location);
            Rectangle wa = scr.WorkingArea;
            int newTop = Math.Max(wa.Top + 12, Math.Min(wa.Bottom - Height - 12, oldBottom - Height));
            Top = newTop;
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                Opacity = 0.65;
                _fadeTimer = new Timer { Interval = 16 };
                _fadeTimer.Tick += (s, args) =>
                {
                    if (IsDisposed) { StopFadeTimer(); return; }
                    double next = Opacity + 0.055;
                    if (next >= 1.0)
                    {
                        Opacity = 1.0;
                        StopFadeTimer();
                    }
                    else
                    {
                        Opacity = next;
                    }
                };
                _fadeTimer.Start();
            }
            catch { Opacity = 1.0; }
        }

        private void StopFadeTimer()
        {
            if (_fadeTimer != null)
            {
                try { _fadeTimer.Stop(); } catch { }
                try { _fadeTimer.Dispose(); } catch { }
                _fadeTimer = null;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopFadeTimer();
            base.OnFormClosed(e);
        }

        public void UpdateLiveStats(int pingMs, SpeedTracker speedTracker)
        {
            if (IsDisposed) return;
            _pingMs = pingMs;
            if (speedTracker != null)
            {
                _speedTracker = speedTracker;
                _rxHistory = new List<double>(speedTracker.RxHistory);
                _txHistory = new List<double>(speedTracker.TxHistory);
                _rxRate = speedTracker.RxRate;
                _txRate = speedTracker.TxRate;
                _hasSpeed = speedTracker.HasSpeed;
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
                PositionNearTray();
            }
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
            _formW = S(BaseW);
            _pad = S(BasePad);
            _innerW = _formW - _pad * 2;
            _footerH = S(46);

            int y = S(16);
            _headerY = y;
            bool showPing = _pingMs != int.MinValue && !_awayMode;
            int pingPillW = showPing ? S(66) : 0;
            _devicesBtnRect = Rectangle.Empty;
            if (_hosts.Count > 0 || _showDevicesView)
            {
                int dbSz = S(26);
                int dbX = _formW - _pad - pingPillW - (showPing ? S(6) : 0) - dbSz;
                _devicesBtnRect = new Rectangle(dbX, _headerY + S(6), dbSz, dbSz);
                _hits.Add(new HitRegion
                {
                    Id = "btn_devices",
                    Rect = _devicesBtnRect,
                    OnClick = ToggleDevicesView
                });
            }
            y += S(48);

            _displayHosts = _showDevicesView ? BuildDisplayHosts() : new List<HostInfo>();
            _devicesCardY = 0;
            _devicesCardH = 0;
            if (_showDevicesView)
            {
                _showWanCard = false;
                _showSparkCard = false;
                _devicesCardY = y;
                int devHeaderH = S(30);
                int devRowH = S(36);
                int rowsCount = Math.Max(1, _displayHosts.Count);
                _devicesCardH = devHeaderH + rowsCount * devRowH + S(6);

                // Back button in devices card header
                _hits.Add(new HitRegion
                {
                    Id = "dev_back",
                    Rect = new Rectangle(_pad + _innerW - S(72), _devicesCardY + S(4), S(64), S(22)),
                    OnClick = ToggleDevicesView
                });

                for (int i = 0; i < _displayHosts.Count; i++)
                {
                    HostInfo h = _displayHosts[i];
                    int ry = _devicesCardY + devHeaderH + i * devRowH;
                    bool showWol = !h.Active && _onWakeHost != null;
                    int wolW = showWol ? S(28) : 0;
                    int chipW = S(88);
                    int chipX = _pad + _innerW - S(10) - wolW - (showWol ? S(5) : 0) - chipW;
                    Rectangle chipRect = new Rectangle(chipX, ry + S(7), chipW, S(22));
                    HostInfo hostCopy = h;
                    _hits.Add(new HitRegion
                    {
                        Id = "dev_pol_" + i,
                        Rect = chipRect,
                        OnClick = async () =>
                        {
                            if (_onSwitchHostPolicy == null) return;
                            string nextPol = GetNextPolicyId(hostCopy.Policy);
                            string nextLabel = ResolveShortPolicyLabel(nextPol);
                            await _onSwitchHostPolicy(hostCopy.Mac, nextPol, nextLabel);
                            hostCopy.Policy = nextPol;
                            Invalidate();
                        }
                    });
                    if (showWol)
                    {
                        Rectangle wolRect = new Rectangle(_pad + _innerW - S(10) - wolW, ry + S(7), wolW, S(22));
                        _hits.Add(new HitRegion
                        {
                            Id = "dev_wol_" + i,
                            Rect = wolRect,
                            OnClick = () =>
                            {
                                if (_onWakeHost != null) _onWakeHost(hostCopy.Mac, hostCopy.DisplayName);
                            }
                        });
                    }
                }
                y += _devicesCardH + S(10);
            }
            else
            {
            _showWanCard = _wans.Count > 0;
            if (_showWanCard)
            {
                int rowH = S(29);
                _wanCardY = y;
                _wanCardH = _wans.Count * rowH + S(8);
                for (int i = 0; i < _wans.Count; i++)
                {
                    WanInfo w = _wans[i];
                    if (w.Connected && !string.IsNullOrWhiteSpace(w.Ip))
                    {
                        string ip = w.Ip;
                        int ry = _wanCardY + S(4) + i * rowH;
                        Rectangle cr = new Rectangle(_pad + _innerW - S(32), ry + S(2), S(25), rowH - S(4));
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
                y += _wanCardH + S(10);
            }

            _showSparkCard = !_awayMode && (_hasSpeed || _statusOk);
            _chartChips.Clear();
            _sparkBodyRect = Rectangle.Empty;
            _sparkExpandRect = Rectangle.Empty;
            if (_showSparkCard)
            {
                _sparkY = y;
                _sparkH = S(92);

                Rectangle sparkCard = new Rectangle(_pad, _sparkY, _innerW, _sparkH);
                // Expand icon button (top-right inside sparkline card)
                _sparkExpandRect = new Rectangle(sparkCard.Right - S(28), sparkCard.Top + S(4), S(22), S(20));
                _hits.Add(new HitRegion
                {
                    Id = "spark_expand",
                    Rect = _sparkExpandRect,
                    OnClick = () =>
                    {
                        Close();
                        if (_onOpenMonitor != null) _onOpenMonitor();
                    }
                });

                // Build mini selector chips along the bottom of the sparkline card
                List<ChartChip> rawChips = new List<ChartChip>();
                rawChips.Add(new ChartChip { Key = SpeedTracker.AllSeriesKey, Label = L.T("All", "Все") });
                for (int i = 0; i < _wans.Count && i < 3; i++)
                {
                    WanInfo wi = _wans[i];
                    if (wi == null || string.IsNullOrEmpty(wi.Id)) continue;
                    rawChips.Add(new ChartChip { Key = wi.Id, Label = TelemetryFormat.ShortWanName(wi.DisplayName, 10) });
                }
                if (_pingTracker != null)
                    rawChips.Add(new ChartChip { Key = "__PING__", Label = L.T("Ping", "Пинг") });
                if (_sysTracker != null && _sysTracker.HasData)
                    rawChips.Add(new ChartChip { Key = "__SYS__", Label = "CPU" });

                bool selectedExists = false;
                for (int i = 0; i < rawChips.Count; i++)
                {
                    if (string.Equals(rawChips[i].Key, _selectedChartKey, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedExists = true;
                        break;
                    }
                }
                if (!selectedExists) _selectedChartKey = SpeedTracker.AllSeriesKey;

                int chipY = sparkCard.Bottom - S(23);
                int chipH = S(17);
                int chipX = sparkCard.Left + S(10);
                int chipGap = S(4);
                int maxChipRight = sparkCard.Right - S(10);
                using (Font cf = MakeUiFont(9.7f, FontStyle.Bold))
                {
                    for (int i = 0; i < rawChips.Count; i++)
                    {
                        float textW = GlassRender.MeasureWidth(rawChips[i].Label, cf);
                        int cw = Math.Max(S(32), (int)Math.Ceiling(textW) + S(11));
                        if (chipX + cw > maxChipRight) break;
                        ChartChip chip = rawChips[i];
                        chip.Rect = new Rectangle(chipX, chipY, cw, chipH);
                        _chartChips.Add(chip);
                        string keyCopy = chip.Key;
                        _hits.Add(new HitRegion
                        {
                            Id = "chip_" + i,
                            Rect = chip.Rect,
                            OnClick = () =>
                            {
                                _selectedChartKey = keyCopy;
                                if (_onChartKeyChanged != null) _onChartKeyChanged(keyCopy);
                                Invalidate();
                            }
                        });
                        chipX += cw + chipGap;
                    }
                }

                // Chart body hit region (added AFTER chips and expand icon so they take priority)
                _sparkBodyRect = new Rectangle(sparkCard.Left + S(8), sparkCard.Top + S(24), sparkCard.Width - S(16), Math.Max(S(24), chipY - (sparkCard.Top + S(26))));
                _hits.Add(new HitRegion
                {
                    Id = "spark_body",
                    Rect = _sparkBodyRect,
                    OnClick = () =>
                    {
                        Close();
                        if (_onOpenMonitor != null) _onOpenMonitor();
                    }
                });

                y += _sparkH + S(10);
            }

            // Balanced Windows 11 Quick Settings Policy Tile Grid (zero orphan tiles!)
            _tilesY = y;
            _tileGap = S(8);
            int pCount = _tilePolicies.Count;
            _tileCols = pCount <= 3 ? Math.Max(1, pCount) : (pCount == 4 ? 2 : 3);
            _tileH = _tileCols >= 3 ? S(62) : S(46);
            int colW = (_innerW - _tileGap * (_tileCols - 1)) / _tileCols;
            for (int i = 0; i < pCount; i++)
            {
                PolicyInfo pol = _tilePolicies[i];
                int col = i % _tileCols;
                int row = i / _tileCols;
                int wTile = (col == _tileCols - 1) ? (_innerW - col * (colW + _tileGap)) : colW;
                Rectangle tr = new Rectangle(_pad + col * (colW + _tileGap), _tilesY + row * (_tileH + _tileGap), wTile, _tileH);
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
            int tileRows = (pCount + _tileCols - 1) / _tileCols;
            y += tileRows * _tileH + Math.Max(0, tileRows - 1) * _tileGap + S(10);
            } // end else (!_showDevicesView)

            // Controls card: Auto-switch toggle + symmetric Pause row + explicit Temp switch row
            bool isTempActive = _tempSwitchUntilUtc > DateTime.UtcNow;
            bool isPaused = _pauseUntilUtc > DateTime.UtcNow;
            _showPauseRow = _cfg.AutoSwitchEnabled;
            _showTempRow = isTempActive || !string.IsNullOrEmpty(_tempTargetLabel);

            _ctrlCardY = y;
            int cy = _ctrlCardY;

            int autoRowH = S(38);
            _hits.Add(new HitRegion
            {
                Id = "auto_toggle",
                Rect = new Rectangle(_pad, cy, _innerW, autoRowH),
                OnClick = () => { Close(); if (_onToggleAuto != null) _onToggleAuto(); }
            });
            cy += autoRowH;

            if (_showPauseRow)
            {
                int pauseRowH = S(34);
                if (isPaused)
                {
                    Rectangle rRes = new Rectangle(_pad + _innerW - S(112), cy + S(2), S(100), S(26));
                    _hits.Add(new HitRegion
                    {
                        Id = "pause_resume",
                        Rect = rRes,
                        OnClick = () => { Close(); if (_onPauseMinutes != null) _onPauseMinutes(0); }
                    });
                }
                else
                {
                    int bw = S(62);
                    int bgap = S(6);
                    int xEnd = _pad + _innerW - S(12);
                    Rectangle r60 = new Rectangle(xEnd - bw, cy + S(2), bw, S(26));
                    Rectangle r30 = new Rectangle(r60.Left - bgap - bw, cy + S(2), bw, S(26));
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
                cy += pauseRowH;
            }

            if (_showTempRow)
            {
                _ctrlDividerY = cy + S(2);
                cy += S(7);
                int tempRowH = S(34);
                if (isTempActive)
                {
                    Rectangle rCancel = new Rectangle(_pad + _innerW - S(98), cy + S(2), S(86), S(26));
                    _hits.Add(new HitRegion
                    {
                        Id = "temp_cancel",
                        Rect = rCancel,
                        OnClick = () => { Close(); if (_onTempSwitchMinutes != null) _onTempSwitchMinutes(0); }
                    });
                }
                else
                {
                    int pw = S(46);
                    int gap = S(5);
                    int xEnd = _pad + _innerW - S(12);
                    Rectangle b60 = new Rectangle(xEnd - pw, cy + S(2), pw, S(26));
                    Rectangle b30 = new Rectangle(b60.Left - gap - pw, cy + S(2), pw, S(26));
                    Rectangle b15 = new Rectangle(b30.Left - gap - pw, cy + S(2), pw, S(26));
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
                cy += tempRowH;
            }
            else
            {
                cy += S(4);
            }

            _ctrlCardH = cy - _ctrlCardY;
            y = _ctrlCardY + _ctrlCardH + S(12);

            _footerY = y;
            int fw = (_formW - S(16)) / 4;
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
                Rectangle fr = new Rectangle(S(8) + i * fw + S(2), _footerY + S(6), fw - S(4), _footerH - S(12));
                _hits.Add(new HitRegion { Id = fIds[i], Rect = fr, OnClick = fActs[i] });
            }

            ClientSize = new Size(_formW, _footerY + _footerH);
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
            if (id != _hoverId)
            {
                _hoverId = id;
                Cursor = string.IsNullOrEmpty(id) ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
            else if (_sparkBodyRect.Contains(e.Location) && prevPt != _mousePt)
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
                Color.FromArgb(255, 18, 48, 82),
                Color.FromArgb(255, 42, 22, 64),
                DrawSurface);
        }

        private void DrawSurface(Graphics g, int w, int h, bool acrylic)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            bool dark = _p.IsDark;
            if (acrylic)
            {
                // Transparent client area lets SetWindowCompositionAttribute smoky Acrylic blur shine cleanly
                // without any milky grey overlay wash!
                g.Clear(Color.Transparent);
            }
            else
            {
                g.Clear(_p.Back);
            }

            Color cardFill = dark ? Color.FromArgb(14, 255, 255, 255) : Color.FromArgb(175, 255, 255, 255);
            Color cardBorderTop = dark ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
            Color cardBorder = dark ? Color.FromArgb(16, 255, 255, 255) : Color.FromArgb(16, 0, 0, 0);
            Color dividerCol = dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(16, 0, 0, 0);
            Color tileIdleFill = dark ? Color.FromArgb(16, 255, 255, 255) : Color.FromArgb(180, 255, 255, 255);
            Color tileHoverFill = dark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(225, 255, 255, 255);
            Color tilePressFill = dark ? Color.FromArgb(10, 255, 255, 255) : Color.FromArgb(140, 255, 255, 255);
            Color pillFill = dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(180, 255, 255, 255);
            Color pillHover = dark ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(230, 255, 255, 255);
            Color pillPress = dark ? Color.FromArgb(10, 255, 255, 255) : Color.FromArgb(140, 255, 255, 255);
            Color pillBorder = dark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0);
            Color footerFill = dark ? Color.FromArgb(62, 0, 0, 0) : Color.FromArgb(14, 0, 0, 0);
            Color textPrimary = dark ? Color.FromArgb(250, 250, 250) : Color.FromArgb(24, 24, 24);
            Color textMuted = dark ? Color.FromArgb(196, 198, 204) : Color.FromArgb(88, 92, 98);
            Color accentInk = _accentFill;

            // 1. Header directly on Acrylic glass
            string curLabel = ResolvePolicyLabel(_currentPolicy);
            Color curColor = _statusOk ? PolicyStyleHelper.ResolveColor(_cfg, _currentPolicy) : Color.FromArgb(120, 130, 145);
            string curBadge = _statusOk ? PolicyStyleHelper.ResolveBadge(_cfg, _currentPolicy, curLabel) : "?";
            if (_autoSwitched && _statusOk) { curColor = Color.FromArgb(245, 158, 11); curBadge = "A"; }

            DrawSoftPolicyEmblem(g, new Rectangle(_pad, _headerY + S(1), S(36), S(36)), curColor, curBadge, S(8), dark);

            string devName = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
            if (string.IsNullOrWhiteSpace(devName)) devName = "Netcraze Profiles";
            bool showPing = _pingMs != int.MinValue && !_awayMode;
            int pingPillW = showPing ? S(66) : 0;
            int devReserve = !_devicesBtnRect.IsEmpty ? (_devicesBtnRect.Width + S(6)) : 0;

            using (Font fTitle = MakeDisplayFontPx(14.5f, FontStyle.Bold))
            using (Brush bt = new SolidBrush(textPrimary))
            {
                g.DrawString(devName, fTitle, bt, new RectangleF(_pad + S(46), _headerY, _innerW - S(46) - pingPillW - (showPing ? S(8) : 0) - devReserve, S(21)), MakeTrimFormat(StringAlignment.Near));
            }

            string statusText;
            if (_awayMode) statusText = L.T("Away (paused)", "Вне дома (пауза)");
            else if (!_statusOk) statusText = _authPaused ? L.AuthPaused : L.Disconnected;
            else if (_autoSwitched && !string.IsNullOrEmpty(_matchedProc)) statusText = curLabel + " · " + L.AutoLabel + ": " + _matchedProc;
            else statusText = curLabel;

            using (Font fSub = MakeUiFont(11.5f, FontStyle.Regular))
            using (Brush bm = new SolidBrush(textMuted))
            {
                g.DrawString(statusText, fSub, bm, new RectangleF(_pad + S(46), _headerY + S(20), _innerW - S(46) - devReserve, S(18)), MakeTrimFormat(StringAlignment.Near));
            }

            if (!_devicesBtnRect.IsEmpty)
            {
                bool dhov = _hoverId == "btn_devices";
                bool dprs = _pressId == "btn_devices";
                Color dFill = _showDevicesView
                    ? _accentFill
                    : (dprs ? pillPress : (dhov ? pillHover : pillFill));
                int dRad = _devicesBtnRect.Height / 2;
                if (_showDevicesView)
                {
                    using (GraphicsPath dp = ThemeHelper.CreateRoundedRect(_devicesBtnRect, dRad))
                    using (Brush db = new SolidBrush(dFill))
                        g.FillPath(db, dp);
                }
                else
                {
                    DrawElevatedGlassCard(g, _devicesBtnRect, dRad, dFill, cardBorderTop, cardBorder);
                }
                Color dFg = _showDevicesView ? _accentFg : (dhov ? textPrimary : textMuted);
                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = MakeIconFontPx(12.0f))
                    using (Brush db = new SolidBrush(dFg))
                        g.DrawString(FluentGlyphs.Devices, icf, db, _devicesBtnRect, MakeCenterFormat());
                }
                else
                {
                    using (Font df = MakeUiFont(10.0f, FontStyle.Bold))
                    using (Brush db = new SolidBrush(dFg))
                        g.DrawString("D", df, db, _devicesBtnRect, MakeCenterFormat());
                }
            }

            if (showPing)
            {
                Color pCol = PingMonitor.LatencyColor(_pingMs, textMuted);
                string pTxt = PingMonitor.Format(_pingMs);
                Rectangle pr = new Rectangle(_formW - _pad - pingPillW, _headerY + S(6), pingPillW, S(26));
                DrawElevatedGlassCard(g, pr, pr.Height / 2, pillFill, cardBorderTop, cardBorder);
                int dot = S(6);
                using (Brush db = new SolidBrush(pCol))
                    g.FillEllipse(db, pr.Left + S(9), pr.Top + (pr.Height - dot) / 2, dot, dot);
                using (Font pf = MakeUiFont(11.0f, FontStyle.Regular))
                using (Brush pb = new SolidBrush(textPrimary))
                    g.DrawString(pTxt, pf, pb, new RectangleF(pr.Left + S(17), pr.Top, pr.Width - S(22), pr.Height), MakeTrimFormat(StringAlignment.Center));
            }

            // 2. Devices & WoL drill-in panel OR Multi-WAN + Sparkline + Policy Tiles
            if (_showDevicesView)
            {
                Rectangle dr = new Rectangle(_pad, _devicesCardY, _innerW, _devicesCardH);
                DrawElevatedGlassCard(g, dr, S(8), cardFill, cardBorderTop, cardBorder);
                int devHeaderH = S(30);
                int devRowH = S(36);

                string devTitle = L.T("Devices & Wake-on-LAN", "Устройства и WoL") + " (" + _hosts.Count + ")";
                using (Font fdh = MakeUiFont(11.5f, FontStyle.Bold))
                using (Brush bdh = new SolidBrush(textPrimary))
                    g.DrawString(devTitle, fdh, bdh, new RectangleF(_pad + S(12), _devicesCardY + S(4), _innerW - S(92), devHeaderH - S(4)), MakeTrimFormat(StringAlignment.Near));

                Rectangle backRect = new Rectangle(_pad + _innerW - S(72), _devicesCardY + S(4), S(64), S(22));
                DrawPillButton(g, backRect, L.T("Back", "Назад"), "dev_back", pillFill, pillHover, pillPress, pillBorder, textMuted, false);

                using (Pen dp = new Pen(dividerCol, 1f))
                    g.DrawLine(dp, _pad + S(10), _devicesCardY + devHeaderH, _pad + _innerW - S(10), _devicesCardY + devHeaderH);

                if (_displayHosts.Count == 0)
                {
                    using (Font fEmpty = MakeUiFont(11.3f, FontStyle.Regular))
                    using (Brush bEmpty = new SolidBrush(textMuted))
                        g.DrawString(L.EmptyDevices, fEmpty, bEmpty, new RectangleF(_pad + S(12), _devicesCardY + devHeaderH, _innerW - S(24), devRowH), MakeCenterFormat());
                }
                else
                {
                    string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
                    for (int i = 0; i < _displayHosts.Count; i++)
                    {
                        HostInfo hostItem = _displayHosts[i];
                        int ry = _devicesCardY + devHeaderH + i * devRowH;
                        if (i > 0)
                        {
                            using (Pen dp = new Pen(dividerCol, 1f))
                                g.DrawLine(dp, _pad + S(12), ry, _pad + _innerW - S(12), ry);
                        }

                        Color dotCol = hostItem.Active ? Color.FromArgb(52, 211, 153) : Color.FromArgb(148, 163, 184);
                        int dotSz = S(7);
                        using (Brush db = new SolidBrush(dotCol))
                            g.FillEllipse(db, _pad + S(12), ry + (devRowH - dotSz) / 2, dotSz, dotSz);

                        bool showWol = !hostItem.Active && _onWakeHost != null;
                        int wolW = showWol ? S(28) : 0;
                        int chipW = S(88);
                        int chipX = _pad + _innerW - S(10) - wolW - (showWol ? S(5) : 0) - chipW;

                        bool isTarget = string.Equals(hostItem.Mac, targetMac, StringComparison.OrdinalIgnoreCase);
                        string hName = hostItem.DisplayName;
                        using (Font fn = MakeUiFont(11.6f, isTarget ? FontStyle.Bold : FontStyle.Regular))
                        using (Brush bn = new SolidBrush(hostItem.Active ? textPrimary : textMuted))
                            g.DrawString(hName, fn, bn, new RectangleF(_pad + S(26), ry, chipX - (_pad + S(32)), devRowH), MakeTrimFormat(StringAlignment.Near));

                        string polLabel = ResolveShortPolicyLabel(hostItem.Policy ?? "");
                        Color polCol = PolicyStyleHelper.ResolveColor(_cfg, hostItem.Policy);
                        Rectangle chipRect = new Rectangle(chipX, ry + S(7), chipW, S(22));
                        string chipId = "dev_pol_" + i;
                        bool chov = _hoverId == chipId;
                        bool cprs = _pressId == chipId;
                        Color cBg = cprs
                            ? Color.FromArgb(dark ? 82 : 66, polCol.R, polCol.G, polCol.B)
                            : (chov ? Color.FromArgb(dark ? 62 : 48, polCol.R, polCol.G, polCol.B) : Color.FromArgb(dark ? 40 : 28, polCol.R, polCol.G, polCol.B));
                        using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(chipRect, S(5)))
                        using (Brush cb = new SolidBrush(cBg))
                        using (Pen cpen = new Pen(Color.FromArgb(dark ? 90 : 75, polCol.R, polCol.G, polCol.B), 1f))
                        {
                            g.FillPath(cb, cp);
                            g.DrawPath(cpen, cp);
                        }
                        Color cFg = dark ? ThemeHelper.Blend(polCol, Color.White, 0.35) : ThemeHelper.Blend(polCol, Color.Black, 0.2);
                        using (Font cf = MakeUiFont(10.2f, FontStyle.Bold))
                        using (Brush cfb = new SolidBrush(cFg))
                            g.DrawString(polLabel, cf, cfb, new RectangleF(chipRect.X + S(4), chipRect.Y, chipRect.Width - S(8), chipRect.Height), MakeTrimFormat(StringAlignment.Center));

                        if (showWol)
                        {
                            Rectangle wolRect = new Rectangle(_pad + _innerW - S(10) - wolW, ry + S(7), wolW, S(22));
                            string wId = "dev_wol_" + i;
                            bool whov = _hoverId == wId;
                            bool wprs = _pressId == wId;
                            using (GraphicsPath wp = ThemeHelper.CreateRoundedRect(wolRect, S(5)))
                            using (Brush wb = new SolidBrush(wprs ? pillPress : (whov ? pillHover : pillFill)))
                            using (Pen wpen = new Pen(pillBorder, 1f))
                            {
                                g.FillPath(wb, wp);
                                g.DrawPath(wpen, wp);
                            }
                            if (ThemeHelper.HasIconFont)
                            {
                                using (Font icf = MakeIconFontPx(11.0f))
                                using (Brush ib = new SolidBrush(whov ? Color.FromArgb(52, 211, 153) : textMuted))
                                    g.DrawString(FluentGlyphs.Power, icf, ib, wolRect, MakeCenterFormat());
                            }
                            else
                            {
                                using (Font wf = MakeUiFont(9.5f, FontStyle.Bold))
                                using (Brush ib = new SolidBrush(textMuted))
                                    g.DrawString("W", wf, ib, wolRect, MakeCenterFormat());
                            }
                        }
                    }
                }
            }
            else
            {
            // 2. Multi-WAN providers glass card
            if (_showWanCard)
            {
                int rowH = S(29);
                Rectangle wr = new Rectangle(_pad, _wanCardY, _innerW, _wanCardH);
                DrawElevatedGlassCard(g, wr, S(8), cardFill, cardBorderTop, cardBorder);
                for (int i = 0; i < _wans.Count; i++)
                {
                    WanInfo wi = _wans[i];
                    int ry = _wanCardY + S(4) + i * rowH;
                    if (i > 0)
                    {
                        using (Pen dp = new Pen(dividerCol, 1f))
                            g.DrawLine(dp, _pad + S(12), ry, _pad + _innerW - S(12), ry);
                    }

                    Color dotColor;
                    if (wi.Connected && wi.IsDefaultGw) dotColor = Color.FromArgb(52, 211, 153);
                    else if (wi.Connected) dotColor = Color.FromArgb(96, 165, 250);
                    else if (wi.Link) dotColor = Color.FromArgb(251, 191, 36);
                    else dotColor = Color.FromArgb(248, 113, 113);
                    int dotSz = S(7);
                    using (Brush db = new SolidBrush(dotColor))
                        g.FillEllipse(db, _pad + S(12), ry + (rowH - dotSz) / 2, dotSz, dotSz);

                    string stateText;
                    if (wi.Connected) stateText = string.IsNullOrWhiteSpace(wi.Ip) ? L.T("online", "онлайн") : wi.Ip;
                    else if (wi.Link) stateText = L.T("no IP", "нет IP");
                    else stateText = L.T("offline", "нет связи");

                    bool hasCopy = wi.Connected && !string.IsNullOrWhiteSpace(wi.Ip);
                    int rightPad = hasCopy ? S(36) : S(12);

                    using (Font fName = MakeUiFont(12.0f, wi.IsDefaultGw ? FontStyle.Bold : FontStyle.Regular))
                    using (Brush bn = new SolidBrush(wi.Connected ? textPrimary : textMuted))
                    {
                        float nameX = _pad + S(26);
                        float maxNameW = _innerW - S(26) - rightPad - S(104);
                        SizeF sz = g.MeasureString(wi.DisplayName, fName);
                        g.DrawString(wi.DisplayName, fName, bn, new RectangleF(nameX, ry, maxNameW, rowH), MakeTrimFormat(StringAlignment.Near));
                        if (wi.IsDefaultGw && ThemeHelper.HasIconFont)
                        {
                            float starX = Math.Min(nameX + sz.Width + S(2), nameX + maxNameW - S(14));
                            using (Font sf = MakeIconFontPx(10.5f))
                            using (Brush sb = new SolidBrush(Color.FromArgb(245, 185, 66)))
                                g.DrawString(FluentGlyphs.Star, sf, sb, new RectangleF(starX, ry, S(14), rowH), MakeCenterFormat());
                        }
                    }

                    using (Font fIp = MakeUiFont(11.3f, FontStyle.Regular))
                    using (Brush bip = new SolidBrush(wi.Connected ? textMuted : Color.FromArgb(248, 113, 113)))
                    {
                        g.DrawString(stateText, fIp, bip, new RectangleF(_pad + _innerW - rightPad - S(106), ry, S(100), rowH), MakeTrimFormat(StringAlignment.Far));
                    }

                    if (hasCopy)
                    {
                        string hid = "copy_" + i;
                        Rectangle cr = new Rectangle(_pad + _innerW - S(32), ry + S(2), S(25), rowH - S(4));
                        bool isCopied = !string.IsNullOrEmpty(_copiedIp) && _copiedIp == wi.Ip;
                        if (_hoverId == hid || _pressId == hid)
                        {
                            using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(cr, S(5)))
                            using (Brush hb = new SolidBrush(_pressId == hid ? pillPress : pillHover))
                                g.FillPath(hb, hp);
                        }
                        if (ThemeHelper.HasIconFont)
                        {
                            using (Font icf = MakeIconFontPx(11.5f))
                            using (Brush ib = new SolidBrush(isCopied ? Color.FromArgb(52, 211, 153) : textMuted))
                                g.DrawString(isCopied ? FluentGlyphs.Check : FluentGlyphs.Copy, icf, ib, cr, MakeCenterFormat());
                        }
                    }
                }
            }

            // 3. Live speed sparkline glass card
            if (_showSparkCard)
            {
                Rectangle sr = new Rectangle(_pad, _sparkY, _innerW, _sparkH);
                DrawElevatedGlassCard(g, sr, S(8), cardFill, cardBorderTop, cardBorder);
                DrawSparkline(g, sr, textMuted, dividerCol);
            }

            // 4. Balanced Windows 11 Quick Settings Policy Tiles
            int pCount = _tilePolicies.Count;
            int colW = (_innerW - _tileGap * (_tileCols - 1)) / _tileCols;
            bool compact3 = _tileCols >= 3;
            for (int i = 0; i < pCount; i++)
            {
                PolicyInfo pol = _tilePolicies[i];
                int col = i % _tileCols;
                int row = i / _tileCols;
                int wTile = (col == _tileCols - 1) ? (_innerW - col * (colW + _tileGap)) : colW;
                Rectangle tr = new Rectangle(_pad + col * (colW + _tileGap), _tilesY + row * (_tileH + _tileGap), wTile, _tileH);
                bool active = string.Equals(_currentPolicy, pol.Id ?? "", StringComparison.OrdinalIgnoreCase);
                string shortName = ResolveShortPolicyLabel(pol.Id ?? "");
                Color polColor = PolicyStyleHelper.ResolveColor(_cfg, pol.Id);
                string badge = PolicyStyleHelper.ResolveBadge(_cfg, pol.Id, shortName);
                string hid = "tile_" + i;
                bool hov = _hoverId == hid;
                bool prs = _pressId == hid;

                int rad = S(6);
                if (active)
                {
                    Color fill = prs
                        ? ThemeHelper.Blend(_accentFill, Color.Black, 0.14)
                        : (hov ? ThemeHelper.Blend(_accentFill, Color.White, 0.12) : _accentFill);
                    using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(tr, rad))
                    using (Brush bg = new SolidBrush(fill))
                    using (Pen topEdge = new Pen(Color.FromArgb(dark ? 64 : 38, 255, 255, 255), 1f))
                    {
                        g.FillPath(bg, tp);
                        g.DrawLine(topEdge, tr.Left + rad, tr.Top + 1, tr.Right - rad, tr.Top + 1);
                    }

                    if (compact3)
                    {
                        int sz = S(22);
                        Rectangle cr = new Rectangle(tr.Left + (tr.Width - sz) / 2, tr.Top + S(10), sz, sz);
                        using (Brush cbg = new SolidBrush(Color.FromArgb(30, _accentFg.R, _accentFg.G, _accentFg.B)))
                            g.FillEllipse(cbg, cr);
                        using (Brush btb = new SolidBrush(_accentFg))
                            IconFactory.DrawCenteredGlyph(g, badge, ThemeHelper.DisplayFontName, FontStyle.Bold, Math.Max(8f, (badge.Length > 1 ? 9.5f : 11.5f) * _s), btb, cr.X + cr.Width * 0.5f, cr.Y + cr.Height * 0.5f);

                        using (Font tf = MakeUiFont(11.6f, FontStyle.Bold))
                        using (Brush tb = new SolidBrush(_accentFg))
                            g.DrawString(shortName, tf, tb, new RectangleF(tr.Left + S(4), tr.Top + S(35), tr.Width - S(8), S(20)), MakeTrimFormat(StringAlignment.Center));
                    }
                    else
                    {
                        int sz = S(24);
                        Rectangle cr = new Rectangle(tr.Left + S(11), tr.Top + (tr.Height - sz) / 2, sz, sz);
                        using (Brush cbg = new SolidBrush(Color.FromArgb(30, _accentFg.R, _accentFg.G, _accentFg.B)))
                            g.FillEllipse(cbg, cr);
                        using (Brush btb = new SolidBrush(_accentFg))
                            IconFactory.DrawCenteredGlyph(g, badge, ThemeHelper.DisplayFontName, FontStyle.Bold, Math.Max(8f, (badge.Length > 1 ? 9.5f : 11.5f) * _s), btb, cr.X + cr.Width * 0.5f, cr.Y + cr.Height * 0.5f);
                        using (Font tf = MakeUiFont(12.2f, FontStyle.Bold))
                        using (Brush tb = new SolidBrush(_accentFg))
                            g.DrawString(shortName, tf, tb, new RectangleF(cr.Right + S(9), tr.Top, tr.Width - S(62), tr.Height), MakeTrimFormat(StringAlignment.Near));
                        if (ThemeHelper.HasIconFont)
                        {
                            using (Font cf = MakeIconFontPx(11.5f))
                            using (Brush cb = new SolidBrush(_accentFg))
                                g.DrawString(FluentGlyphs.Check, cf, cb, new RectangleF(tr.Right - S(26), tr.Top, S(18), tr.Height), MakeCenterFormat());
                        }
                    }
                }
                else
                {
                    Color fill = prs ? tilePressFill : (hov ? tileHoverFill : tileIdleFill);
                    DrawElevatedGlassCard(g, tr, rad, fill, cardBorderTop, cardBorder);
                    if (compact3)
                    {
                        int sz = S(22);
                        Rectangle cr = new Rectangle(tr.Left + (tr.Width - sz) / 2, tr.Top + S(10), sz, sz);
                        using (Brush cbg = new SolidBrush(Color.FromArgb(dark ? 42 : 28, polColor.R, polColor.G, polColor.B)))
                            g.FillEllipse(cbg, cr);
                        Color fgLetter = dark ? ThemeHelper.Blend(polColor, Color.White, 0.35) : polColor;
                        using (Brush btb = new SolidBrush(fgLetter))
                            IconFactory.DrawCenteredGlyph(g, badge, ThemeHelper.DisplayFontName, FontStyle.Bold, Math.Max(8f, (badge.Length > 1 ? 9.5f : 11.5f) * _s), btb, cr.X + cr.Width * 0.5f, cr.Y + cr.Height * 0.5f);
                        using (Font tf = MakeUiFont(11.6f, FontStyle.Regular))
                        using (Brush tb = new SolidBrush(textPrimary))
                            g.DrawString(shortName, tf, tb, new RectangleF(tr.Left + S(4), tr.Top + S(35), tr.Width - S(8), S(20)), MakeTrimFormat(StringAlignment.Center));
                    }
                    else
                    {
                        int sz = S(24);
                        Rectangle cr = new Rectangle(tr.Left + S(11), tr.Top + (tr.Height - sz) / 2, sz, sz);
                        using (Brush cbg = new SolidBrush(Color.FromArgb(dark ? 46 : 30, polColor.R, polColor.G, polColor.B)))
                            g.FillEllipse(cbg, cr);
                        Color fgLetter = dark ? ThemeHelper.Blend(polColor, Color.White, 0.35) : polColor;
                        using (Brush btb = new SolidBrush(fgLetter))
                            IconFactory.DrawCenteredGlyph(g, badge, ThemeHelper.DisplayFontName, FontStyle.Bold, Math.Max(8f, (badge.Length > 1 ? 9.5f : 11.5f) * _s), btb, cr.X + cr.Width * 0.5f, cr.Y + cr.Height * 0.5f);
                        using (Font tf = MakeUiFont(12.2f, FontStyle.Regular))
                        using (Brush tb = new SolidBrush(textPrimary))
                            g.DrawString(shortName, tf, tb, new RectangleF(cr.Right + S(9), tr.Top, tr.Width - S(48), tr.Height), MakeTrimFormat(StringAlignment.Near));
                    }
                }
            }
            } // end else (!_showDevicesView)

            // 5. Automation & Timed switch glass card
            Rectangle crAll = new Rectangle(_pad, _ctrlCardY, _innerW, _ctrlCardH);
            DrawElevatedGlassCard(g, crAll, S(8), cardFill, cardBorderTop, cardBorder);

            bool isPaused = _pauseUntilUtc > DateTime.UtcNow;
            bool isTempActive = _tempSwitchUntilUtc > DateTime.UtcNow;

            int cy = _ctrlCardY;
            int autoRowH = S(38);
            if (_hoverId == "auto_toggle")
            {
                Rectangle rowHov = new Rectangle(_pad + S(3), cy + S(3), _innerW - S(6), autoRowH - S(6));
                using (GraphicsPath rhp = ThemeHelper.CreateRoundedRect(rowHov, S(5)))
                using (Brush hb = new SolidBrush(Color.FromArgb(dark ? 14 : 10, dark ? 255 : 0, dark ? 255 : 0, dark ? 255 : 0)))
                    g.FillPath(hb, rhp);
            }
            if (ThemeHelper.HasIconFont)
            {
                using (Font icf = MakeIconFontPx(12.5f))
                using (Brush ib = new SolidBrush(_cfg.AutoSwitchEnabled && !isPaused ? accentInk : textMuted))
                    g.DrawString(FluentGlyphs.Lightning, icf, ib, new RectangleF(_pad + S(10), cy, S(20), autoRowH), MakeCenterFormat());
            }
            string autoLabel = L.T("Auto-switch rules", "Автопереключение");
            using (Font af = MakeUiFont(12.0f, FontStyle.Regular))
            using (Brush ab = new SolidBrush(textPrimary))
                g.DrawString(autoLabel, af, ab, new RectangleF(_pad + S(32), cy, _innerW - S(92), autoRowH), MakeTrimFormat(StringAlignment.Near));

            DrawPillToggle(g, new Rectangle(_pad + _innerW - S(52), cy + (autoRowH - S(20)) / 2, S(40), S(20)), _cfg.AutoSwitchEnabled, dark);
            cy += autoRowH;

            if (_showPauseRow)
            {
                int pauseRowH = S(34);
                Color pauseAmber = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);
                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = MakeIconFontPx(11.0f))
                    using (Brush ib = new SolidBrush(isPaused ? pauseAmber : textMuted))
                        g.DrawString(FluentGlyphs.Pause, icf, ib, new RectangleF(_pad + S(10), cy - S(1), S(20), S(30)), MakeCenterFormat());
                }

                if (isPaused)
                {
                    int minsLeft = Math.Max(1, (int)Math.Ceiling((_pauseUntilUtc - DateTime.UtcNow).TotalMinutes));
                    string pTxt = L.T("Paused · " + minsLeft + " min left", "Пауза · ещё " + minsLeft + " мин");
                    using (Font pf = MakeUiFont(11.4f, FontStyle.Regular))
                    using (Brush pb = new SolidBrush(pauseAmber))
                        g.DrawString(pTxt, pf, pb, new RectangleF(_pad + S(32), cy, _innerW - S(150), S(30)), MakeTrimFormat(StringAlignment.Near));

                    Rectangle rRes = new Rectangle(_pad + _innerW - S(112), cy + S(2), S(100), S(26));
                    DrawPillButton(g, rRes, L.T("Resume", "Возобновить"), "pause_resume", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
                else
                {
                    using (Font pf = MakeUiFont(11.4f, FontStyle.Regular))
                    using (Brush pb = new SolidBrush(textMuted))
                        g.DrawString(L.T("Pause auto:", "Пауза авто:"), pf, pb, new RectangleF(_pad + S(32), cy, S(140), S(30)), MakeTrimFormat(StringAlignment.Near));

                    int bw = S(62);
                    int bgap = S(6);
                    int xEnd = _pad + _innerW - S(12);
                    Rectangle r60 = new Rectangle(xEnd - bw, cy + S(2), bw, S(26));
                    Rectangle r30 = new Rectangle(r60.Left - bgap - bw, cy + S(2), bw, S(26));
                    DrawPillButton(g, r30, L.T("30 min", "30 мин"), "pause_30", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                    DrawPillButton(g, r60, L.T("1 hour", "1 час"), "pause_60", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
                cy += pauseRowH;
            }

            if (_showTempRow)
            {
                using (Pen dp = new Pen(dividerCol, 1f))
                    g.DrawLine(dp, _pad + S(12), _ctrlDividerY, _pad + _innerW - S(12), _ctrlDividerY);
                cy += S(7);

                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = MakeIconFontPx(11.5f))
                    using (Brush ib = new SolidBrush(isTempActive ? accentInk : textMuted))
                        g.DrawString(FluentGlyphs.Timer, icf, ib, new RectangleF(_pad + S(10), cy, S(20), S(30)), MakeCenterFormat());
                }

                if (isTempActive)
                {
                    int minsLeft = Math.Max(1, (int)Math.Ceiling((_tempSwitchUntilUtc - DateTime.UtcNow).TotalMinutes));
                    string tTxt = _tempSwitchLabel + " · " + minsLeft + L.T("m left", " мин");
                    using (Font tf = MakeUiFont(11.5f, FontStyle.Bold))
                    using (Brush tb = new SolidBrush(accentInk))
                        g.DrawString(tTxt, tf, tb, new RectangleF(_pad + S(32), cy, _innerW - S(136), S(30)), MakeTrimFormat(StringAlignment.Near));

                    Rectangle rCancel = new Rectangle(_pad + _innerW - S(98), cy + S(2), S(86), S(26));
                    DrawPillButton(g, rCancel, L.T("Restore", "Вернуть"), "temp_cancel", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
                else
                {
                    string cap = L.T("Temp → ", "На время → ") + _tempTargetLabel;
                    using (Font tf = MakeUiFont(11.4f, FontStyle.Regular))
                    using (Brush tb = new SolidBrush(textMuted))
                        g.DrawString(cap, tf, tb, new RectangleF(_pad + S(32), cy, _innerW - S(196), S(30)), MakeTrimFormat(StringAlignment.Near));

                    int pw = S(46);
                    int gap = S(5);
                    int xEnd = _pad + _innerW - S(12);
                    Rectangle b60 = new Rectangle(xEnd - pw, cy + S(2), pw, S(26));
                    Rectangle b30 = new Rectangle(b60.Left - gap - pw, cy + S(2), pw, S(26));
                    Rectangle b15 = new Rectangle(b30.Left - gap - pw, cy + S(2), pw, S(26));
                    DrawPillButton(g, b15, L.T("15m", "15 м"), "temp_15", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                    DrawPillButton(g, b30, L.T("30m", "30 м"), "temp_30", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                    DrawPillButton(g, b60, L.T("1h", "1 ч"), "temp_60", pillFill, pillHover, pillPress, pillBorder, textPrimary, false);
                }
            }

            // 6. Authentic Windows 11 Quick Settings Footer bar
            Rectangle footerRect = new Rectangle(0, _footerY, w, _footerH);
            using (Brush fb = new SolidBrush(footerFill))
                g.FillRectangle(fb, footerRect);
            using (Pen fp = new Pen(dividerCol, 1f))
                g.DrawLine(fp, 0, _footerY, w, _footerY);

            string[] fIds = new string[] { "ft_router", "ft_log", "ft_refresh", "ft_settings" };
            string[] fGlyphs = new string[] { FluentGlyphs.Globe, FluentGlyphs.History, FluentGlyphs.Refresh, FluentGlyphs.Settings };
            string[] fLabels = new string[] { L.T("Router", "Роутер"), L.T("Log", "Журнал"), L.T("Sync", "Обнов."), L.T("Setup", "Опции") };
            int fw = (w - S(16)) / 4;
            for (int i = 0; i < 4; i++)
            {
                Rectangle fr = new Rectangle(S(8) + i * fw + S(2), _footerY + S(6), fw - S(4), _footerH - S(12));
                bool hov = _hoverId == fIds[i];
                bool prs = _pressId == fIds[i];
                if (hov || prs)
                {
                    using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(fr, S(6)))
                    using (Brush hb = new SolidBrush(prs ? pillPress : pillHover))
                        g.FillPath(hb, hp);
                }
                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = MakeIconFontPx(12.5f))
                    using (Brush ib = new SolidBrush(hov ? textPrimary : textMuted))
                        g.DrawString(fGlyphs[i], icf, ib, new RectangleF(fr.Left + S(4), fr.Top, S(22), fr.Height), MakeCenterFormat());
                    using (Font lf = MakeUiFont(11.3f, FontStyle.Regular))
                    using (Brush lb = new SolidBrush(hov ? textPrimary : textMuted))
                        g.DrawString(fLabels[i], lf, lb, new RectangleF(fr.Left + S(26), fr.Top, fr.Width - S(28), fr.Height), MakeTrimFormat(StringAlignment.Near));
                }
                else
                {
                    using (Font lf = MakeUiFont(11.3f, FontStyle.Regular))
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

        private static void DrawElevatedGlassCard(Graphics g, Rectangle r, int radius, Color fill, Color topBorder, Color border)
        {
            GlassRender.DrawElevatedGlassCard(g, r, radius, fill, topBorder, border);
        }

        private void DrawPillButton(Graphics g, Rectangle r, string text, string hitId, Color fill, Color hover, Color press, Color border, Color textCol, bool bold)
        {
            bool hov = _hoverId == hitId;
            bool prs = _pressId == hitId;
            Color bg = prs ? press : (hov ? hover : fill);
            using (GraphicsPath p = ThemeHelper.CreateRoundedRect(r, S(5)))
            using (Brush b = new SolidBrush(bg))
            using (Pen bp = new Pen(border, 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(bp, p);
            }
            using (Font f = MakeUiFont(11.0f, bold ? FontStyle.Bold : FontStyle.Regular))
            using (Brush tb = new SolidBrush(textCol))
                g.DrawString(text, f, tb, r, MakeCenterFormat());
        }

        private void DrawPillToggle(Graphics g, Rectangle track, bool isOn, bool dark)
        {
            using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(track, track.Height / 2))
            {
                if (isOn)
                {
                    using (Brush fb = new SolidBrush(_accentFill))
                        g.FillPath(fb, tp);
                }
                else
                {
                    using (Pen bp = new Pen(dark ? Color.FromArgb(145, 255, 255, 255) : Color.FromArgb(130, 0, 0, 0), Math.Max(1f, 1.15f * _s)))
                        g.DrawPath(bp, tp);
                }
            }
            int d = S(12);
            int pad = (track.Height - d) / 2;
            int tx = isOn ? (track.Right - d - pad) : (track.Left + pad);
            int ty = track.Top + pad;
            Color thumb = isOn ? _accentFg : (dark ? Color.FromArgb(208, 208, 208) : Color.FromArgb(92, 92, 92));
            using (Brush tb = new SolidBrush(thumb))
                g.FillEllipse(tb, tx, ty, d, d);
        }

        private void DrawSoftPolicyEmblem(Graphics g, Rectangle br, Color policyColor, string badge, int radius, bool dark)
        {
            Color fill = Color.FromArgb(dark ? 54 : 36, policyColor.R, policyColor.G, policyColor.B);
            Color rim = Color.FromArgb(dark ? 96 : 64, policyColor.R, policyColor.G, policyColor.B);
            Color fg = dark ? ThemeHelper.Blend(policyColor, Color.White, 0.42) : policyColor;
            using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, radius))
            using (Brush bg = new SolidBrush(fill))
            using (Pen rp = new Pen(rim, 1f))
            {
                g.FillPath(bg, bp);
                g.DrawPath(rp, bp);
            }
            float bfs = Math.Max(8f, ((badge != null && badge.Length > 1) ? 11.5f : 14.5f) * _s);
            using (Brush btb = new SolidBrush(fg))
                IconFactory.DrawCenteredGlyph(g, string.IsNullOrEmpty(badge) ? "?" : badge.ToUpperInvariant(), ThemeHelper.DisplayFontName, FontStyle.Bold, bfs, btb, br.X + br.Width * 0.5f, br.Y + br.Height * 0.5f);
        }

        private void DrawSparkline(Graphics g, Rectangle card, Color textMuted, Color dividerCol)
        {
            bool dark = _p.IsDark;
            Color rxCol = dark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(5, 150, 105);
            Color txCol = dark ? Color.FromArgb(96, 165, 250) : Color.FromArgb(37, 99, 235);
            Color cpuCol = dark ? Color.FromArgb(167, 139, 250) : Color.FromArgb(124, 58, 237);
            Color ramCol = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);
            Color textPrimary = dark ? Color.FromArgb(250, 250, 250) : Color.FromArgb(24, 24, 24);

            // Subtle hover border highlight when hovering the clickable chart area
            if (_hoverId == "spark_body")
            {
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(card, S(8)))
                using (Brush hb = new SolidBrush(Color.FromArgb(dark ? 10 : 12, dark ? 255 : 0, dark ? 255 : 0, dark ? 255 : 0)))
                    g.FillPath(hb, hp);
            }

            // Expand button (top-right)
            if (!_sparkExpandRect.IsEmpty)
            {
                bool expHov = _hoverId == "spark_expand" || _hoverId == "spark_body";
                if (_hoverId == "spark_expand")
                {
                    using (GraphicsPath ep = ThemeHelper.CreateRoundedRect(_sparkExpandRect, S(4)))
                    using (Brush eb = new SolidBrush(Color.FromArgb(dark ? 32 : 20, dark ? 255 : 0, dark ? 255 : 0, dark ? 255 : 0)))
                        g.FillPath(eb, ep);
                }
                if (ThemeHelper.HasIconFont)
                {
                    using (Font icf = MakeIconFontPx(10.0f))
                    using (Brush ib = new SolidBrush(expHov ? textPrimary : Color.FromArgb(150, textMuted.R, textMuted.G, textMuted.B)))
                        g.DrawString(FluentGlyphs.Expand, icf, ib, _sparkExpandRect, MakeCenterFormat());
                }
            }

            int rightReserve = S(30);
            Rectangle chart = new Rectangle(card.Left + S(12), card.Top + S(27), card.Width - S(24), Math.Max(S(24), card.Height - S(56)));
            using (Pen grid = new Pen(dividerCol, 1f))
            {
                grid.DashStyle = DashStyle.Dot;
                g.DrawLine(grid, chart.Left, chart.Top + chart.Height / 2, chart.Right, chart.Top + chart.Height / 2);
                g.DrawLine(grid, chart.Left, chart.Bottom, chart.Right, chart.Bottom);
            }

            if (string.Equals(_selectedChartKey, "__PING__", StringComparison.OrdinalIgnoreCase))
            {
                DateTime now = DateTime.UtcNow;
                TimeSpan win = TimeSpan.FromMinutes(5);
                List<PingPoint> ppts = _pingTracker != null ? _pingTracker.GetRecent(28) : new List<PingPoint>();
                PingStats pst = _pingTracker != null ? _pingTracker.GetStats(now, win) : new PingStats();
                Color pCol = _pingMs != int.MinValue ? PingMonitor.LatencyColor(_pingMs, rxCol) : ramCol;

                string leftTxt = _pingMs != int.MinValue ? PingMonitor.Format(_pingMs) : "—";
                string rightTxt = pst.HasData && pst.MaxMs > 0
                    ? (pst.AvgMs + "/" + pst.MaxMs + L.T("ms", "мс") + " · " + L.T("j", "д") + pst.JitterMs + (pst.LossPct > 0 ? (" · " + pst.LossPct.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%") : ""))
                    : L.T("latency", "задержка");

                using (Font bold = MakeUiFont(11.1f, FontStyle.Bold))
                using (Brush br = new SolidBrush(pCol))
                    g.DrawString(leftTxt, bold, br, new RectangleF(card.Left + S(12), card.Top + S(6), S(90), S(16)), MakeTrimFormat(StringAlignment.Near));
                using (Font rf = MakeUiFont(10.0f, FontStyle.Regular))
                using (Brush rm = new SolidBrush(pst.LossPct > 0 ? Color.FromArgb(248, 113, 113) : textMuted))
                    g.DrawString(rightTxt, rf, rm, new RectangleF(card.Left + S(88), card.Top + S(6), card.Width - S(88) - rightReserve, S(16)), MakeTrimFormat(StringAlignment.Far));

                if (ppts.Count < 2)
                {
                    using (Font f = MakeUiFont(10.5f, FontStyle.Regular))
                    using (Brush bm = new SolidBrush(textMuted))
                        g.DrawString(L.T("collecting ping...", "сбор пинга..."), f, bm, chart, MakeCenterFormat());
                }
                else
                {
                    double maxMs = 40.0;
                    for (int i = 0; i < ppts.Count; i++) { if (ppts[i].Ms > maxMs) maxMs = ppts[i].Ms; }
                    maxMs *= 1.2;
                    DrawPingSparkSeries(g, chart, ppts, maxMs, pCol, SF(1.6f));
                    if (chart.Contains(_mousePt))
                    {
                        float frac = (_mousePt.X - chart.Left) / (float)Math.Max(1, chart.Width);
                        int idx = Math.Max(0, Math.Min(ppts.Count - 1, (int)Math.Round(frac * (ppts.Count - 1))));
                        float hx = chart.Left + (idx / (float)Math.Max(1, ppts.Count - 1)) * chart.Width;
                        float hy = ppts[idx].Ms < 0 ? chart.Top + S(4) : chart.Bottom - (float)(Math.Max(0, Math.Min(1, ppts[idx].Ms / maxMs)) * (chart.Height - 2));
                        string val = ppts[idx].Ms < 0 ? L.T("timeout", "таймаут") : (ppts[idx].Ms + L.T(" ms", " мс"));
                        GlassRender.DrawChartTooltip(g, chart, hx, hy, val, ppts[idx].Utc.ToLocalTime().ToString("HH:mm:ss"), dark, _s);
                    }
                }
            }
            else if (string.Equals(_selectedChartKey, "__SYS__", StringComparison.OrdinalIgnoreCase))
            {
                bool hasSys = _sysTracker != null && _sysTracker.HasData;
                string cpuTxt = hasSys ? ("CPU " + Math.Round(_sysTracker.CpuPct).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%") : "CPU —";
                string ramTxt = hasSys ? ("RAM " + Math.Round(_sysTracker.RamPct).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%") : "RAM —";
                using (Font bold = MakeUiFont(11.1f, FontStyle.Bold))
                {
                    using (Brush bc = new SolidBrush(cpuCol))
                        g.DrawString(cpuTxt, bold, bc, new RectangleF(card.Left + S(12), card.Top + S(6), S(105), S(16)), MakeTrimFormat(StringAlignment.Near));
                    using (Brush br = new SolidBrush(ramCol))
                        g.DrawString(ramTxt, bold, br, new RectangleF(card.Left + S(115), card.Top + S(6), card.Width - S(115) - rightReserve, S(16)), MakeTrimFormat(StringAlignment.Far));
                }

                List<double> cpuH = _sysTracker != null ? _sysTracker.GetRecentCpu(28) : new List<double>();
                List<double> ramH = _sysTracker != null ? _sysTracker.GetRecentRam(28) : new List<double>();
                if (cpuH.Count < 2)
                {
                    using (Font f = MakeUiFont(10.5f, FontStyle.Regular))
                    using (Brush bm = new SolidBrush(textMuted))
                        g.DrawString(L.T("collecting samples...", "сбор статистики..."), f, bm, chart, MakeCenterFormat());
                }
                else
                {
                    DrawSparkSeries(g, chart, ramH, 100.0, ramCol, 28, SF(1.5f));
                    DrawSparkSeries(g, chart, cpuH, 100.0, cpuCol, 48, SF(1.6f));
                    if (chart.Contains(_mousePt))
                    {
                        float frac = (_mousePt.X - chart.Left) / (float)Math.Max(1, chart.Width);
                        int idx = Math.Max(0, Math.Min(cpuH.Count - 1, (int)Math.Round(frac * (cpuH.Count - 1))));
                        float hx = chart.Left + (idx / (float)Math.Max(1, cpuH.Count - 1)) * chart.Width;
                        float hy = chart.Bottom - (float)(Math.Max(0, Math.Min(1, cpuH[idx] / 100.0)) * (chart.Height - 2));
                        double rv = idx < ramH.Count ? ramH[idx] : 0;
                        GlassRender.DrawChartTooltip(g, chart, hx, hy, "CPU " + Math.Round(cpuH[idx]) + "% · RAM " + Math.Round(rv) + "%", "", dark, _s);
                    }
                }
            }
            else
            {
                List<double> rxH = _rxHistory;
                List<double> txH = _txHistory;
                double rxNow = _rxRate;
                double txNow = _txRate;
                bool hasSpd = _hasSpeed;

                if (_speedTracker != null)
                {
                    WanSeries ws = string.Equals(_selectedChartKey, SpeedTracker.AllSeriesKey, StringComparison.OrdinalIgnoreCase)
                        ? _speedTracker.GetTotalSeries()
                        : _speedTracker.GetSeries(_selectedChartKey);
                    if (ws != null)
                    {
                        rxH = ws.GetRecentRx(24);
                        txH = ws.GetRecentTx(24);
                        rxNow = ws.RxRate;
                        txNow = ws.TxRate;
                        hasSpd = ws.HasSpeed;
                    }
                }

                string rxText = hasSpd ? ("↓ " + SpeedTracker.FormatSpeed(rxNow)) : "↓ —";
                string txText = hasSpd ? ("↑ " + SpeedTracker.FormatSpeed(txNow)) : "↑ —";
                using (Font bold = MakeUiFont(11.1f, FontStyle.Bold))
                {
                    using (Brush br = new SolidBrush(rxCol))
                        g.DrawString(rxText, bold, br, new RectangleF(card.Left + S(12), card.Top + S(6), (card.Width - rightReserve) / 2 - S(12), S(16)), MakeTrimFormat(StringAlignment.Near));
                    using (Brush bt = new SolidBrush(txCol))
                        g.DrawString(txText, bold, bt, new RectangleF(card.Left + (card.Width - rightReserve) / 2, card.Top + S(6), (card.Width - rightReserve) / 2 - S(2), S(16)), MakeTrimFormat(StringAlignment.Far));
                }

                int count = Math.Max(rxH != null ? rxH.Count : 0, txH != null ? txH.Count : 0);
                if (count < 2)
                {
                    using (Font f = MakeUiFont(10.5f, FontStyle.Regular))
                    using (Brush bm = new SolidBrush(textMuted))
                        g.DrawString(L.T("collecting samples...", "сбор статистики..."), f, bm, chart, MakeCenterFormat());
                }
                else
                {
                    double maxVal = 10240.0;
                    if (rxH != null) for (int i = 0; i < rxH.Count; i++) if (rxH[i] > maxVal) maxVal = rxH[i];
                    if (txH != null) for (int i = 0; i < txH.Count; i++) if (txH[i] > maxVal) maxVal = txH[i];
                    maxVal *= 1.15;

                    DrawSparkSeries(g, chart, txH, maxVal, txCol, 30, SF(1.6f));
                    DrawSparkSeries(g, chart, rxH, maxVal, rxCol, 48, SF(1.6f));
                    if (chart.Contains(_mousePt) && rxH != null && rxH.Count >= 2)
                    {
                        float frac = (_mousePt.X - chart.Left) / (float)Math.Max(1, chart.Width);
                        int idx = Math.Max(0, Math.Min(rxH.Count - 1, (int)Math.Round(frac * (rxH.Count - 1))));
                        float hx = chart.Left + (idx / (float)Math.Max(1, rxH.Count - 1)) * chart.Width;
                        float hy = chart.Bottom - (float)(Math.Max(0, Math.Min(1, rxH[idx] / maxVal)) * (chart.Height - 2));
                        double txv = (txH != null && idx < txH.Count) ? txH[idx] : 0;
                        GlassRender.DrawChartTooltip(g, chart, hx, hy, "↓ " + SpeedTracker.FormatSpeed(rxH[idx]) + " · ↑ " + SpeedTracker.FormatSpeed(txv), "", dark, _s);
                    }
                }
            }

            // Bottom mini selector chips
            for (int i = 0; i < _chartChips.Count; i++)
            {
                ChartChip chip = _chartChips[i];
                bool active = string.Equals(chip.Key, _selectedChartKey, StringComparison.OrdinalIgnoreCase);
                string hid = "chip_" + i;
                bool hov = _hoverId == hid;
                if (active)
                {
                    using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(chip.Rect, S(4)))
                    using (Brush cb = new SolidBrush(Color.FromArgb(dark ? 54 : 38, _accentFill.R, _accentFill.G, _accentFill.B)))
                    using (Pen pen = new Pen(Color.FromArgb(dark ? 110 : 88, _accentFill.R, _accentFill.G, _accentFill.B), 1f))
                    {
                        g.FillPath(cb, cp);
                        g.DrawPath(pen, cp);
                    }
                }
                else if (hov)
                {
                    using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(chip.Rect, S(4)))
                    using (Brush cb = new SolidBrush(Color.FromArgb(dark ? 28 : 20, dark ? 255 : 0, dark ? 255 : 0, dark ? 255 : 0)))
                        g.FillPath(cb, cp);
                }
                Color fg = active ? (dark ? _accentFill : ThemeHelper.Blend(_accentFill, Color.Black, 0.25)) : (hov ? textPrimary : textMuted);
                using (Font cf = MakeUiFont(9.7f, active ? FontStyle.Bold : FontStyle.Regular))
                using (Brush tb = new SolidBrush(fg))
                    g.DrawString(chip.Label, cf, tb, chip.Rect, MakeCenterFormat());
            }
        }

        private static void DrawPingSparkSeries(Graphics g, Rectangle chart, List<PingPoint> pts, double maxMs, Color color, float penWidth)
        {
            if (pts == null || pts.Count < 2 || maxMs <= 0) return;
            float dx = (float)chart.Width / (float)(pts.Count - 1);
            List<double> seg = new List<double>();
            List<float> segX = new List<float>();
            Color lossRed = Color.FromArgb(248, 113, 113);

            for (int i = 0; i < pts.Count; i++)
            {
                float x = chart.Left + i * dx;
                if (pts[i].Ms < 0)
                {
                    DrawIndexedSparkSegment(g, chart, segX, seg, maxMs, color, 40, penWidth);
                    seg.Clear();
                    segX.Clear();
                    using (Pen lp = new Pen(Color.FromArgb(165, lossRed.R, lossRed.G, lossRed.B), 1.3f))
                        g.DrawLine(lp, x, chart.Top + 2, x, chart.Bottom);
                }
                else
                {
                    seg.Add(pts[i].Ms);
                    segX.Add(x);
                }
            }
            DrawIndexedSparkSegment(g, chart, segX, seg, maxMs, color, 40, penWidth);
        }

        private static void DrawIndexedSparkSegment(Graphics g, Rectangle chart, List<float> xs, List<double> ys, double maxVal, Color color, int fillAlpha, float penWidth)
        {
            GlassRender.DrawIndexedSparkSegment(g, chart, xs, ys, maxVal, color, fillAlpha, penWidth);
        }

        private static void DrawSparkSeries(Graphics g, Rectangle chart, List<double> values, double maxVal, Color color, int fillAlpha, float penWidth)
        {
            GlassRender.DrawSparkSeries(g, chart, values, maxVal, color, fillAlpha, penWidth);
        }

        private static StringFormat MakeCenterFormat() { return GlassRender.CenterFormat; }
        private static StringFormat MakeTrimFormat(StringAlignment align) { return GlassRender.GetTrimFormat(align); }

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
        private readonly Func<string> _onBuildDiagnosticReport;

        public EventLogForm() : this(null)
        {
        }

        public EventLogForm(Func<string> onBuildDiagnosticReport)
        {
            _p = ThemeHelper.GetPalette(false);
            _onBuildDiagnosticReport = onBuildDiagnosticReport;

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
                Width = 116,
                Height = 32
            };
            btnCopy.Click += (s, e) => CopyAll();

            int clearLeft = 142;
            if (_onBuildDiagnosticReport != null)
            {
                ModernButton btnDiag = new ModernButton(_p, false)
                {
                    IconGlyph = FluentGlyphs.Shield,
                    Text = L.T("Copy report", "Копировать отчёт"),
                    Left = 142,
                    Top = 13,
                    Width = 158,
                    Height = 32
                };
                btnDiag.Click += (s, e) =>
                {
                    try
                    {
                        string rep = _onBuildDiagnosticReport();
                        if (!string.IsNullOrEmpty(rep))
                        {
                            Clipboard.SetText(rep);
                            EventLog.Add(LogLevel.Info, L.T("Sanitized diagnostic report copied.", "Диагностический отчёт (без секретов) скопирован."));
                            FluentMessageBox.Show(
                                this,
                                L.T("Diagnostic report copied to clipboard.\nTokens, passwords and full WAN IPs are excluded.",
                                    "Диагностический отчёт скопирован в буфер.\nТокены, пароли и полные WAN IP исключены."),
                                "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                    catch { }
                };
                footer.Controls.Add(btnDiag);
                clearLeft = 308;
            }

            ModernButton btnClear = new ModernButton(_p, false)
            {
                Text = L.T("Clear", "Очистить"),
                Left = clearLeft,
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
            FluentNative.ScaleFormForDpi(this);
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
            FluentNative.ScaleFormForDpi(this);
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
            FluentNative.ScaleFormForDpi(this);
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
