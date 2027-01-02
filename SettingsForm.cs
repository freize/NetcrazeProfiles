using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class SettingsForm : Form
    {
        private TextBox _txtUrl;
        private ModernButton _btnDetect;
        private ModernSelect _cmbAuthMode;
        private Label _lblFwStatus;
        private Label _lblToken;
        private ModernFieldHost _hostToken;
        private TextBox _txtToken;
        private Label _lblLogin;
        private ModernFieldHost _hostLogin;
        private TextBox _txtLogin;
        private Label _lblPassword;
        private ModernFieldHost _hostPassword;
        private TextBox _txtPassword;
        private Label _lblSecurityNote;
        private System.Windows.Forms.Timer _cooldownTimer;
        private string _detectedFirmware = "";
        private string _detectedScheme = "";
        private bool _updatingAuthModeUi = false;
        private ModernSelect _cmbPolicy;
        private ModernSelect _cmbDevice;
        private ModernSelect _cmbLang;
        private TextBox _txtPingHost;
        private ModernButton _btnLoad;
        private Label _lblLoadStatus;
        private ModernToggleSwitch _chkAuto;
        private ModernToggleSwitch _chkSaveRouter;
        private ModernToggleSwitch _chkNotify;
        private ModernToggleSwitch _chkCheckUpdates;
        private ModernToggleSwitch _chkCycleAll;
        private ModernToggleSwitch _chkWanAlerts;
        private ModernToggleSwitch _chkHomeOnly;
        private ModernToggleSwitch _chkFailover;
        private ModernSelect _cmbFailoverPolicy;
        private ModernToggleSwitch _chkMiniWidget;
        private ModernNumberBox _numHighPing;
        private ModernButton _btnCheckNow;
        private Label _lblVersion;
        private TextBox _txtProcesses;
        private TextBox _txtHotkey;
        private ModernButton _btnClearHotkey;
        private ModernButton _btnRules;
        private ModernButton _btnSchedule;
        private ModernButton _btnStyles;
        private ModernNumberBox _numPoll;
        private ModernButton _btnExport;
        private ModernButton _btnImport;
        private ModernButton _btnOk;
        private ModernButton _btnCancel;

        private readonly AppConfig _cfg;
        private readonly ThemePalette _palette;
        private readonly bool _skipAutoLoad;
        private List<PolicyInfo> _policies = new List<PolicyInfo>();
        private List<HostInfo> _hosts = new List<HostInfo>();
        private List<AutoRule> _rules = new List<AutoRule>();
        private List<ScheduleRule> _schedules = new List<ScheduleRule>();
        private List<PolicyStyle> _styles = new List<PolicyStyle>();

        public List<PolicyInfo> LoadedPolicies { get { return _policies; } }
        public List<HostInfo> LoadedHosts { get { return _hosts; } }

        public SettingsForm(AppConfig cfg)
            : this(cfg, null, null, false)
        {
        }

        public SettingsForm(AppConfig cfg, List<PolicyInfo> cachedPolicies, List<HostInfo> cachedHosts, bool skipAutoLoad)
        {
            _cfg = cfg;
            _palette = ThemeHelper.GetPalette(false);
            _skipAutoLoad = skipAutoLoad;
            if (cachedPolicies != null) _policies = new List<PolicyInfo>(cachedPolicies);
            if (cachedHosts != null) _hosts = new List<HostInfo>(cachedHosts);
            CopyListsFromConfig();

            Text = L.SettingsTitle;
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _palette.Back;
            ForeColor = _palette.Text;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            BuildUi();
            LoadFromConfig();
        }

        private void CopyListsFromConfig()
        {
            _rules.Clear();
            if (_cfg.AutoRules != null)
            {
                foreach (AutoRule r in _cfg.AutoRules)
                {
                    if (r != null) _rules.Add(new AutoRule { Processes = r.Processes ?? "", PolicyId = r.PolicyId ?? "", Enabled = r.Enabled });
                }
            }
            _schedules.Clear();
            if (_cfg.ScheduleRules != null)
            {
                foreach (ScheduleRule sr in _cfg.ScheduleRules)
                {
                    if (sr != null) _schedules.Add(new ScheduleRule
                    {
                        Name = sr.Name ?? "",
                        StartTime = sr.StartTime ?? "09:00",
                        EndTime = sr.EndTime ?? "18:00",
                        DaysMask = sr.DaysMask,
                        PolicyId = sr.PolicyId ?? "",
                        Enabled = sr.Enabled
                    });
                }
            }
            _styles.Clear();
            if (_cfg.PolicyStyles != null)
            {
                foreach (PolicyStyle st in _cfg.PolicyStyles)
                {
                    if (st != null) _styles.Add(new PolicyStyle { PolicyId = st.PolicyId ?? "", Badge = st.Badge ?? "", ColorHex = st.ColorHex ?? "" });
                }
            }
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateCooldownUi();
            if (_skipAutoLoad) return;
            string url = _txtUrl.Text.Trim();
            if (AuthGuard.GetRemainingLockout(url) > TimeSpan.Zero) return;
            bool tokenMode = IsTokenModeSelected();
            bool hasAuth = tokenMode
                ? !string.IsNullOrWhiteSpace(_txtToken.Text)
                : (!string.IsNullOrWhiteSpace(_txtLogin.Text) && !string.IsNullOrEmpty(_txtPassword.Text));
            if (tokenMode && !AuthGuard.IsTokenTransportSafe(url))
            {
                UpdateTransportWarningUi();
                return;
            }
            if (hasAuth && !string.IsNullOrWhiteSpace(url) && (_policies.Count == 0 || _hosts.Count == 0))
            {
                await LoadFromRouterAsync(false);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_cooldownTimer != null)
            {
                _cooldownTimer.Stop();
                _cooldownTimer.Dispose();
                _cooldownTimer = null;
            }
            base.OnFormClosed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            FluentNative.ScaleFormForDpi(this);
            ThemeHelper.ApplyWindowChrome(Handle, _palette.IsDark, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen bp = new Pen(_palette.Border, 1f))
                e.Graphics.DrawRectangle(bp, 0, 0, Width - 1, Height - 1);
        }

        private ModernFieldHost WrapTextBox(TextBox tb, int left, int top, int width, int height)
        {
            tb.BorderStyle = BorderStyle.None;
            int padTop = tb.Multiline ? 5 : Math.Max(3, (height - 16) / 2);
            return new ModernFieldHost(_palette, tb, left, top, width, height, new Padding(9, padTop, 9, 4));
        }

        private Label MakeSectionTitle(string text, int x, int y, int width)
        {
            return new Label
            {
                Text = text,
                Left = x,
                Top = y,
                Width = width,
                Height = 16,
                ForeColor = _palette.MutedText,
                BackColor = Color.Transparent,
                UseMnemonic = false,
                Font = ThemeHelper.MakeFont(8.0f, FontStyle.Bold)
            };
        }

        private void BuildUi()
        {
            const int formW = 676;
            const int padX = 16;
            const int cardW = formW - padX * 2;
            const int cPad = 14;
            const int labelW = 152;
            const int inputX = cPad + labelW + 10;
            const int inputW = cardW - inputX - cPad;
            const int rowH = 26;
            const int rowStep = 31;

            Controls.Add(new FluentTitleBar(this, _palette, Text, FluentGlyphs.Settings));

            int y = 40;

            // --- Card 1: Connection ---
            Controls.Add(MakeSectionTitle(L.T("CONNECTION", "ПОДКЛЮЧЕНИЕ"), padX + 4, y, cardW - 8));
            y += 17;

            FluentCard cardConn = new FluentCard(_palette)
            {
                Left = padX,
                Top = y,
                Width = cardW,
                Height = 136,
                CornerRadius = 9
            };
            int cy = 9;
            cardConn.Controls.Add(MakeLabel(L.RouterUrl, cPad, cy + 4, labelW));
            int detectW = 124;
            int urlW = inputW - detectW - 8;
            _txtUrl = new TextBox();
            _txtUrl.TextChanged += (s, e) =>
            {
                UpdateTransportWarningUi();
                UpdateCooldownUi();
            };
            cardConn.Controls.Add(WrapTextBox(_txtUrl, inputX, cy, urlW, rowH));

            _btnDetect = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Router,
                Text = L.T("Detect", "Определить"),
                Left = inputX + urlW + 8,
                Top = cy,
                Width = detectW,
                Height = rowH
            };
            _btnDetect.Click += async (s, e) => await DetectFirmwareAsync(true);
            cardConn.Controls.Add(_btnDetect);
            cy += rowStep;

            cardConn.Controls.Add(MakeLabel(L.T("Firmware / Auth:", "Прошивка / вход:"), cPad, cy + 4, labelW));
            _cmbAuthMode = new ModernSelect(_palette, false)
            {
                Left = inputX,
                Top = cy,
                Width = 246,
                Height = rowH,
                MinDropDownWidth = 260
            };
            _cmbAuthMode.Items.Add(L.T("5.2+ — Access Token", "5.2+ — Токен доступа"));
            _cmbAuthMode.Items.Add(L.T("≤ 5.1 — Login & Password", "до 5.1 — Логин и пароль"));
            _cmbAuthMode.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingAuthModeUi) return;
                ApplyAuthModeVisibility(true);
            };
            cardConn.Controls.Add(_cmbAuthMode);

            _lblFwStatus = new Label
            {
                Left = inputX + 254,
                Top = cy + 5,
                Width = inputW - 254,
                Height = 18,
                ForeColor = _palette.MutedText,
                BackColor = Color.Transparent
            };
            cardConn.Controls.Add(_lblFwStatus);
            cy += rowStep;

            // Mutually exclusive auth row: EITHER Token OR Login + Password (never both)
            _lblToken = MakeLabel(L.TokenLabel, cPad, cy + 4, labelW);
            cardConn.Controls.Add(_lblToken);
            _txtToken = new TextBox { UseSystemPasswordChar = true };
            _hostToken = WrapTextBox(_txtToken, inputX, cy, inputW, rowH);
            cardConn.Controls.Add(_hostToken);

            const int loginW = 160;
            const int passLabelW = 72;
            const int passGap = 12;
            int passInputX = inputX + loginW + passGap + passLabelW;
            int passInputW = inputW - loginW - passGap - passLabelW;

            _lblLogin = MakeLabel(L.T("Login:", "Логин:"), cPad, cy + 4, labelW);
            cardConn.Controls.Add(_lblLogin);
            _txtLogin = new TextBox();
            _hostLogin = WrapTextBox(_txtLogin, inputX, cy, loginW, rowH);
            cardConn.Controls.Add(_hostLogin);

            _lblPassword = new Label
            {
                Text = L.PasswordShort,
                Left = inputX + loginW + passGap,
                Top = cy + 4,
                Width = passLabelW - 6,
                Height = 18,
                ForeColor = _palette.Text,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.TopRight
            };
            cardConn.Controls.Add(_lblPassword);

            _txtPassword = new TextBox { UseSystemPasswordChar = true };
            _hostPassword = WrapTextBox(_txtPassword, passInputX, cy, passInputW, rowH);
            cardConn.Controls.Add(_hostPassword);
            cy += rowStep;

            _btnLoad = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Refresh,
                Text = L.LoadFromRouter,
                Left = inputX,
                Top = cy,
                Width = 196,
                Height = 27
            };
            _btnLoad.Click += async (s, e) => await LoadFromRouterAsync(true);
            cardConn.Controls.Add(_btnLoad);

            _lblLoadStatus = new Label
            {
                Left = inputX + 206,
                Top = cy + 5,
                Width = inputW - 206,
                Height = 18,
                ForeColor = _palette.MutedText,
                BackColor = Color.Transparent
            };
            cardConn.Controls.Add(_lblLoadStatus);
            Controls.Add(cardConn);
            y += cardConn.Height + 9;

            // --- Card 2: Profile & Device ---
            Controls.Add(MakeSectionTitle(L.T("PROFILE & DEVICE", "ПРОФИЛЬ И УСТРОЙСТВО"), padX + 4, y, cardW - 8));
            y += 17;

            FluentCard cardProf = new FluentCard(_palette)
            {
                Left = padX,
                Top = y,
                Width = cardW,
                Height = 105,
                CornerRadius = 9
            };
            cy = 9;
            cardProf.Controls.Add(MakeLabel(L.PrimaryPolicy, cPad, cy + 4, labelW));
            _cmbPolicy = new ModernSelect(_palette, true) { Left = inputX, Top = cy, Width = inputW, Height = rowH, MinDropDownWidth = inputW };
            cardProf.Controls.Add(_cmbPolicy);
            cy += rowStep;

            cardProf.Controls.Add(MakeLabel(L.PrimaryDevice, cPad, cy + 4, labelW));
            _cmbDevice = new ModernSelect(_palette, true) { Left = inputX, Top = cy, Width = inputW, Height = rowH, MinDropDownWidth = Math.Max(inputW, 440) };
            cardProf.Controls.Add(_cmbDevice);
            cy += rowStep;

            cardProf.Controls.Add(MakeLabel(L.LanguageLabel, cPad, cy + 4, labelW));
            _cmbLang = new ModernSelect(_palette, false) { Left = inputX, Top = cy, Width = 176, Height = rowH, MinDropDownWidth = 176 };
            _cmbLang.Items.Add("English");
            _cmbLang.Items.Add("Русский");
            _cmbLang.Items.Add("Auto (Windows)");
            cardProf.Controls.Add(_cmbLang);

            cardProf.Controls.Add(new Label
            {
                Text = L.T("Ping host:", "Пинг-хост:"),
                Left = inputX + 186,
                Top = cy + 4,
                Width = 80,
                Height = 18,
                ForeColor = _palette.Text,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.TopRight
            });

            _txtPingHost = new TextBox();
            cardProf.Controls.Add(WrapTextBox(_txtPingHost, inputX + 272, cy, inputW - 272, rowH));
            Controls.Add(cardProf);
            y += cardProf.Height + 9;

            // --- Card 3: Automation ---
            Controls.Add(MakeSectionTitle(L.T("AUTOMATION", "АВТОМАТИЗАЦИЯ"), padX + 4, y, cardW - 8));
            y += 17;

            FluentCard cardAuto = new FluentCard(_palette)
            {
                Left = padX,
                Top = y,
                Width = cardW,
                Height = 148,
                CornerRadius = 9
            };
            _chkAuto = new ModernToggleSwitch(_palette)
            {
                Text = L.AutoSwitchCheck,
                Left = cPad,
                Top = 7,
                Width = cardW - cPad * 2,
                Height = 23
            };
            cardAuto.Controls.Add(_chkAuto);
            cardAuto.AddDivider(35);

            cy = 42;
            cardAuto.Controls.Add(MakeLabel(L.ProcessesLabel, cPad, cy + 6, labelW));
            _txtProcesses = new TextBox { Multiline = true };
            cardAuto.Controls.Add(WrapTextBox(_txtProcesses, inputX, cy, inputW, 34));
            cy += 40;

            cardAuto.Controls.Add(MakeLabel(L.PollLabel, cPad, cy + 4, labelW));
            _numPoll = new ModernNumberBox(_palette) { Left = inputX, Top = cy, Width = 96, Height = rowH, Minimum = 2, Maximum = 60, Value = 5 };
            cardAuto.Controls.Add(_numPoll);

            cardAuto.Controls.Add(new Label
            {
                Text = L.T("Hotkey:", "Хоткей:"),
                Left = inputX + 106,
                Top = cy + 4,
                Width = 64,
                Height = 18,
                ForeColor = _palette.Text,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.TopRight
            });

            _txtHotkey = new TextBox { ReadOnly = true, Cursor = Cursors.Hand };
            _txtHotkey.KeyDown += OnHotkeyKeyDown;
            cardAuto.Controls.Add(WrapTextBox(_txtHotkey, inputX + 176, cy, inputW - 212, rowH));

            _btnClearHotkey = new ModernButton(_palette, false)
            {
                Text = ThemeHelper.HasIconFont ? "" : "×",
                IconGlyph = ThemeHelper.HasIconFont ? FluentGlyphs.Close : "",
                Left = inputX + inputW - 30,
                Top = cy,
                Width = 30,
                Height = rowH,
                Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular)
            };
            _btnClearHotkey.Click += (s, e) => { _txtHotkey.Text = ""; };
            cardAuto.Controls.Add(_btnClearHotkey);
            cy += rowStep + 1;

            int btnGap = 10;
            int innerFullW = cardW - cPad * 2;
            int btnW = (innerFullW - btnGap * 2) / 3;
            _btnRules = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Lightning,
                Text = GetRulesBtnText(),
                Left = cPad,
                Top = cy,
                Width = btnW,
                Height = 28
            };
            _btnRules.Click += (s, e) =>
            {
                using (AutoRulesForm dlg = new AutoRulesForm(_rules, _policies))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultRules != null)
                    {
                        _rules = dlg.ResultRules;
                        _btnRules.Text = GetRulesBtnText();
                    }
                }
            };
            cardAuto.Controls.Add(_btnRules);

            _btnSchedule = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Calendar,
                Text = GetScheduleBtnText(),
                Left = cPad + btnW + btnGap,
                Top = cy,
                Width = btnW,
                Height = 28
            };
            _btnSchedule.Click += (s, e) =>
            {
                using (ScheduleForm dlg = new ScheduleForm(_schedules, _policies))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultRules != null)
                    {
                        _schedules = dlg.ResultRules;
                        _btnSchedule.Text = GetScheduleBtnText();
                    }
                }
            };
            cardAuto.Controls.Add(_btnSchedule);

            _btnStyles = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Palette,
                Text = L.T("Icons & Colors...", "Иконки и цвета..."),
                Left = cPad + (btnW + btnGap) * 2,
                Top = cy,
                Width = innerFullW - (btnW + btnGap) * 2,
                Height = 28
            };
            _btnStyles.Click += (s, e) =>
            {
                AppConfig tempCfg = new AppConfig { TargetPolicy = _cfg.TargetPolicy, TargetPolicyLabel = _cfg.TargetPolicyLabel, PolicyStyles = _styles };
                using (PolicyStylesForm dlg = new PolicyStylesForm(tempCfg, _policies))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultStyles != null)
                    {
                        _styles = dlg.ResultStyles;
                    }
                }
            };
            cardAuto.Controls.Add(_btnStyles);
            Controls.Add(cardAuto);
            y += cardAuto.Height + 9;

            // --- Card 4: Network & System ---
            Controls.Add(MakeSectionTitle(L.T("NETWORK & SYSTEM", "СЕТЬ И СИСТЕМА"), padX + 4, y, cardW - 8));
            y += 17;

            FluentCard cardSys = new FluentCard(_palette)
            {
                Left = padX,
                Top = y,
                Width = cardW,
                Height = 192,
                CornerRadius = 9
            };
            int col1W = 304;
            int col2X = cPad + col1W + 12;
            int col2W = innerFullW - col1W - 12;

            cy = 7;
            _chkSaveRouter = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Save config on router", "Сохранять конфиг на роутере"),
                Left = cPad,
                Top = cy,
                Width = col1W,
                Height = 22
            };
            cardSys.Controls.Add(_chkSaveRouter);

            _chkCycleAll = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Hotkey cycles all policies", "Хоткей по кругу"),
                Left = col2X,
                Top = cy,
                Width = col2W,
                Height = 22
            };
            cardSys.Controls.Add(_chkCycleAll);
            cy += 24;

            _chkNotify = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Switch notifications", "Уведомления о смене"),
                Left = cPad,
                Top = cy,
                Width = col1W,
                Height = 22
            };
            cardSys.Controls.Add(_chkNotify);

            _chkCheckUpdates = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Check updates daily", "Проверять обновления"),
                Left = col2X,
                Top = cy,
                Width = col2W,
                Height = 22
            };
            cardSys.Controls.Add(_chkCheckUpdates);
            cy += 24;

            _chkWanAlerts = new ModernToggleSwitch(_palette)
            {
                Text = L.T("WAN up/down alerts", "Уведомления о WAN"),
                Left = cPad,
                Top = cy,
                Width = col1W,
                Height = 22
            };
            cardSys.Controls.Add(_chkWanAlerts);

            _chkHomeOnly = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Home network only (laptops)", "Только домашняя сеть"),
                Left = col2X,
                Top = cy,
                Width = col2W,
                Height = 22
            };
            cardSys.Controls.Add(_chkHomeOnly);
            cardSys.AddDivider(81);

            cy = 88;
            _chkFailover = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Failover on WAN drop:", "Резерв при обрыве WAN:"),
                Left = cPad,
                Top = cy + 2,
                Width = 258,
                Height = 22
            };
            _chkFailover.CheckedChanged += (s, e) => { if (_cmbFailoverPolicy != null) _cmbFailoverPolicy.Enabled = _chkFailover.Checked; };
            cardSys.Controls.Add(_chkFailover);

            _cmbFailoverPolicy = new ModernSelect(_palette, false)
            {
                Left = cPad + 266,
                Top = cy,
                Width = innerFullW - 266,
                Height = rowH,
                MinDropDownWidth = 250
            };
            cardSys.Controls.Add(_cmbFailoverPolicy);
            cardSys.AddDivider(120);

            cy = 128;
            Label lblHighPing = MakeLabel(L.T("High ping alert (ms, 0=off):", "Тревога пинга (мс, 0=выкл):"), cPad, cy + 4, 206);
            cardSys.Controls.Add(lblHighPing);
            _numHighPing = new ModernNumberBox(_palette)
            {
                Left = cPad + 210,
                Top = cy,
                Width = 94,
                Height = rowH,
                Minimum = 0,
                Maximum = 2000
            };
            cardSys.Controls.Add(_numHighPing);

            _chkMiniWidget = new ModernToggleSwitch(_palette)
            {
                Text = L.T("Mini PiP widget (always on top)", "Мини-виджет поверх окон"),
                Left = col2X,
                Top = cy + 2,
                Width = col2W,
                Height = 22
            };
            cardSys.Controls.Add(_chkMiniWidget);

            cy = 160;
            _lblVersion = new Label
            {
                Text = L.T("Version: v", "Версия: v") + UpdateChecker.GetCurrentVersionText(),
                Left = cPad,
                Top = cy + 4,
                Width = col1W,
                Height = 18,
                ForeColor = _palette.MutedText,
                BackColor = Color.Transparent
            };
            cardSys.Controls.Add(_lblVersion);

            _btnCheckNow = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Sync,
                Text = L.T("Check updates", "Проверить обновления"),
                Left = col2X,
                Top = cy - 1,
                Width = Math.Min(col2W, 214),
                Height = 26
            };
            _btnCheckNow.Click += async (s, e) => await OnCheckUpdatesClickAsync();
            cardSys.Controls.Add(_btnCheckNow);

            Controls.Add(cardSys);
            y += cardSys.Height + 7;

            Font noteFont = ThemeHelper.MakeFont(7.9f, FontStyle.Regular);
            string noteToken = GetSecurityNoteForMode(true);
            string notePass = GetSecurityNoteForMode(false);
            int h1 = TextRenderer.MeasureText(noteToken, noteFont, new Size(cardW, 120), TextFormatFlags.WordBreak).Height;
            int h2 = TextRenderer.MeasureText(notePass, noteFont, new Size(cardW, 120), TextFormatFlags.WordBreak).Height;
            int noteHeight = Math.Max(h1, h2) + 2;
            _lblSecurityNote = new Label
            {
                Text = noteToken,
                Left = padX + 2,
                Top = y,
                Width = cardW - 4,
                Height = noteHeight,
                ForeColor = _palette.MutedText,
                BackColor = Color.Transparent,
                Font = noteFont
            };
            Controls.Add(_lblSecurityNote);
            y += noteHeight + 8;

            _cooldownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _cooldownTimer.Tick += (s, e) => UpdateCooldownUi();

            // --- Footer action bar ---
            Panel footer = new Panel
            {
                Left = 1,
                Top = y,
                Width = formW - 2,
                Height = 50,
                BackColor = _palette.Surface
            };
            footer.Controls.Add(new Panel { Left = 0, Top = 0, Width = formW - 2, Height = 1, BackColor = _palette.Separator });

            _btnExport = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Export,
                Text = L.T("Export...", "Экспорт..."),
                Left = padX - 1,
                Top = 10,
                Width = 108,
                Height = 30
            };
            _btnExport.Click += OnExportClick;

            _btnImport = new ModernButton(_palette, false)
            {
                IconGlyph = FluentGlyphs.Import,
                Text = L.T("Import...", "Импорт..."),
                Left = padX - 1 + 116,
                Top = 10,
                Width = 108,
                Height = 30
            };
            _btnImport.Click += OnImportClick;

            _btnCancel = new ModernButton(_palette, false)
            {
                Text = L.Cancel,
                Left = footer.Width - (padX - 1) - 96,
                Top = 10,
                Width = 96,
                Height = 30,
                DialogResult = DialogResult.Cancel
            };

            _btnOk = new ModernButton(_palette, true)
            {
                Text = L.Save,
                Left = _btnCancel.Left - 10 - 110,
                Top = 10,
                Width = 110,
                Height = 30,
                DialogResult = DialogResult.None
            };
            _btnOk.Click += OnSaveClick;

            footer.Controls.Add(_btnExport);
            footer.Controls.Add(_btnImport);
            footer.Controls.Add(_btnOk);
            footer.Controls.Add(_btnCancel);
            Controls.Add(footer);

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;

            ClientSize = new Size(formW, footer.Bottom + 1);
        }

        private Label MakeLabel(string text, int x, int y, int width)
        {
            return new Label
            {
                Text = text,
                Left = x,
                Top = y,
                Width = width,
                Height = 18,
                ForeColor = _palette.Text,
                BackColor = Color.Transparent
            };
        }

        private void PopulateSelectors()
        {
            string desiredPolicy = _cfg.TargetPolicy ?? "";
            bool hasSavedPolicy = !string.IsNullOrWhiteSpace(desiredPolicy);

            _cmbPolicy.Items.Clear();
            _cmbPolicy.Items.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });

            int selPol = -1;
            bool foundSaved = !hasSavedPolicy;
            if (!hasSavedPolicy) selPol = 0;

            for (int i = 0; i < _policies.Count; i++)
            {
                PolicyInfo p = _policies[i];
                if (p == null || string.IsNullOrEmpty(p.Id)) continue;
                int idx = _cmbPolicy.Items.Count;
                _cmbPolicy.Items.Add(p);
                if (hasSavedPolicy && string.Equals(p.Id, desiredPolicy, StringComparison.OrdinalIgnoreCase))
                {
                    selPol = idx;
                    foundSaved = true;
                }
                else if (selPol < 0 && p.DisplayName.ToLowerInvariant().Contains("xkeen"))
                {
                    selPol = idx;
                }
            }

            if (hasSavedPolicy && !foundSaved)
            {
                string label = string.IsNullOrWhiteSpace(_cfg.TargetPolicyLabel) ? desiredPolicy : _cfg.TargetPolicyLabel;
                selPol = _cmbPolicy.Items.Count;
                _cmbPolicy.Items.Add(new PolicyInfo { Id = desiredPolicy, Description = label });
            }

            _cmbPolicy.SelectedIndex = selPol >= 0 ? selPol : 0;

            // Failover policy list
            string desiredFailover = _cfg.FailoverPolicy ?? "";
            _cmbFailoverPolicy.Items.Clear();
            _cmbFailoverPolicy.Items.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
            int selFo = 0;
            for (int i = 0; i < _policies.Count; i++)
            {
                PolicyInfo p = _policies[i];
                if (p == null || string.IsNullOrEmpty(p.Id)) continue;
                int idx = _cmbFailoverPolicy.Items.Count;
                _cmbFailoverPolicy.Items.Add(p);
                if (!string.IsNullOrEmpty(desiredFailover) && string.Equals(p.Id, desiredFailover, StringComparison.OrdinalIgnoreCase))
                    selFo = idx;
            }
            _cmbFailoverPolicy.SelectedIndex = selFo;
            _cmbFailoverPolicy.Enabled = _chkFailover.Checked;

            string desiredMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
            if (string.IsNullOrEmpty(desiredMac)) desiredMac = NetworkHelper.DetectLocalMac();

            _cmbDevice.Items.Clear();
            int selHost = -1;
            for (int i = 0; i < _hosts.Count; i++)
            {
                HostInfo h = _hosts[i];
                if (h == null || string.IsNullOrEmpty(h.Mac)) continue;
                int idx = _cmbDevice.Items.Count;
                _cmbDevice.Items.Add(h);
                if (!string.IsNullOrEmpty(desiredMac) && string.Equals(h.Mac, desiredMac, StringComparison.OrdinalIgnoreCase))
                    selHost = idx;
            }

            if (selHost >= 0) _cmbDevice.SelectedIndex = selHost;
            else if (!string.IsNullOrEmpty(desiredMac)) _cmbDevice.Text = desiredMac;
        }

        private string GetRulesBtnText()
        {
            return L.T("Auto-rules (" + _rules.Count + ")...", "Автоправила (" + _rules.Count + ")...");
        }

        private string GetScheduleBtnText()
        {
            return L.T("Schedule (" + _schedules.Count + ")...", "Расписание (" + _schedules.Count + ")...");
        }

        private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
            {
                _txtHotkey.Text = "";
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }
            string formatted = HotkeyWindow.FormatKeyEvent(e);
            if (!string.IsNullOrEmpty(formatted))
            {
                _txtHotkey.Text = formatted;
            }
            e.SuppressKeyPress = true;
            e.Handled = true;
        }

        private bool IsTokenModeSelected()
        {
            return _cmbAuthMode == null || _cmbAuthMode.SelectedIndex != 1;
        }

        private static string GetSecurityNoteForMode(bool tokenMode)
        {
            if (tokenMode)
            {
                return L.T(
                    "KeeneticOS / Netcraze 5.2+: create Access Token over HTTPS (Management -> Users -> Access Tokens). Encrypted with Windows DPAPI.",
                    "KeeneticOS / Netcraze 5.2+: создайте токен по HTTPS (Управление -> Пользователи -> Токены). Шифрование: DPAPI.");
            }
            return L.T(
                "KeeneticOS 4.x / ≤ 5.1: uses MD5+SHA256 challenge-response (no token needed). Anti-ban guard pauses after 3 failures. DPAPI.",
                "KeeneticOS 4.x / до 5.1: вход по логину и паролю (MD5+SHA256). Защита от бана после 3 ошибок. Шифрование: DPAPI.");
        }

        private void ApplyAuthModeVisibility(bool focusInput)
        {
            bool tokenMode = IsTokenModeSelected();
            if (_lblToken != null) _lblToken.Visible = tokenMode;
            if (_hostToken != null) _hostToken.Visible = tokenMode;

            if (_lblLogin != null) _lblLogin.Visible = !tokenMode;
            if (_hostLogin != null) _hostLogin.Visible = !tokenMode;
            if (_lblPassword != null) _lblPassword.Visible = !tokenMode;
            if (_hostPassword != null) _hostPassword.Visible = !tokenMode;

            if (_lblSecurityNote != null)
                _lblSecurityNote.Text = GetSecurityNoteForMode(tokenMode);

            UpdateTransportWarningUi();

            if (focusInput && IsHandleCreated)
            {
                if (tokenMode && _txtToken != null) _txtToken.Focus();
                else if (!tokenMode && _txtLogin != null) _txtLogin.Focus();
            }
        }

        private void SetAuthMode(string mode, bool focusInput)
        {
            int targetIdx = string.Equals(mode, "password", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            _updatingAuthModeUi = true;
            try
            {
                if (_cmbAuthMode != null) _cmbAuthMode.SelectedIndex = targetIdx;
            }
            finally
            {
                _updatingAuthModeUi = false;
            }
            ApplyAuthModeVisibility(focusInput);
        }

        private void UpdateFwStatusLabel()
        {
            if (_lblFwStatus == null) return;
            if (!string.IsNullOrEmpty(_detectedFirmware))
            {
                bool needsToken = AuthGuard.IsVersionTokenRequired(_detectedFirmware);
                _lblFwStatus.ForeColor = needsToken ? Color.FromArgb(16, 185, 129) : Color.FromArgb(96, 165, 250);
                _lblFwStatus.Text = "v" + _detectedFirmware + (needsToken
                    ? L.T(" · token", " · нужен токен")
                    : L.T(" · login/pass", " · логин/пароль"));
            }
            else if (string.Equals(_detectedScheme, "ndw4", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(_detectedScheme, "ndw4+ndw2", StringComparison.OrdinalIgnoreCase))
            {
                _lblFwStatus.ForeColor = Color.FromArgb(16, 185, 129);
                _lblFwStatus.Text = L.T("5.2+ (x-ndw4) · token", "5.2+ (x-ndw4) · токен");
            }
            else if (string.Equals(_detectedScheme, "ndw2", StringComparison.OrdinalIgnoreCase))
            {
                _lblFwStatus.ForeColor = Color.FromArgb(96, 165, 250);
                _lblFwStatus.Text = L.T("≤ 5.1 (x-ndw2) · login", "до 5.1 (x-ndw2) · пароль");
            }
            else
            {
                _lblFwStatus.ForeColor = _palette.MutedText;
                _lblFwStatus.Text = L.T("Click Detect to check", "Нажмите «Определить»");
            }
        }

        private void UpdateTransportWarningUi()
        {
            if (_lblLoadStatus == null || _txtUrl == null) return;
            if (AuthGuard.GetRemainingLockout(_txtUrl.Text.Trim()) > TimeSpan.Zero) return;
            bool tokenMode = IsTokenModeSelected();
            string url = _txtUrl.Text.Trim();
            if (tokenMode && !string.IsNullOrEmpty(url) && !AuthGuard.IsTokenTransportSafe(url))
            {
                _lblLoadStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblLoadStatus.Text = L.T("Use HTTPS for token", "Для токена нужен HTTPS");
            }
            else if (_lblLoadStatus.ForeColor == Color.FromArgb(245, 158, 11))
            {
                _lblLoadStatus.ForeColor = _palette.MutedText;
                _lblLoadStatus.Text = "";
            }
        }

        private void UpdateCooldownUi()
        {
            if (_txtUrl == null || _btnLoad == null || _lblLoadStatus == null) return;
            TimeSpan rem = AuthGuard.GetRemainingLockout(_txtUrl.Text.Trim());
            if (rem > TimeSpan.Zero)
            {
                _btnLoad.Enabled = false;
                _lblLoadStatus.ForeColor = Color.FromArgb(239, 68, 68);
                _lblLoadStatus.Text = L.T(
                    "Anti-ban pause: " + AuthGuard.FormatRemaining(rem),
                    "Пауза (бан): " + AuthGuard.FormatRemaining(rem));
                if (_cooldownTimer != null && !_cooldownTimer.Enabled) _cooldownTimer.Start();
            }
            else
            {
                if (_cooldownTimer != null && _cooldownTimer.Enabled)
                {
                    _cooldownTimer.Stop();
                    _btnLoad.Enabled = true;
                    _lblLoadStatus.ForeColor = _palette.MutedText;
                    _lblLoadStatus.Text = "";
                    UpdateTransportWarningUi();
                }
            }
        }

        private void LoadFromConfig()
        {
            _txtUrl.Text = _cfg.RouterUrl;
            _txtToken.Text = _cfg.GetAccessToken();
            _txtLogin.Text = _cfg.Login;
            _txtPassword.Text = _cfg.GetPassword();
            _detectedFirmware = _cfg.DetectedFirmware ?? "";
            _detectedScheme = _cfg.AuthScheme ?? "";
            _txtPingHost.Text = string.IsNullOrWhiteSpace(_cfg.PingHost) ? "1.1.1.1" : _cfg.PingHost;

            string effMode = _cfg.GetEffectiveAuthMode();
            if (string.IsNullOrEmpty(effMode)) effMode = "token";
            SetAuthMode(effMode, false);
            UpdateFwStatusLabel();

            _chkAuto.Checked = _cfg.AutoSwitchEnabled;
            _chkSaveRouter.Checked = _cfg.SaveConfigOnRouter;
            _chkNotify.Checked = _cfg.NotifyOnSwitch;
            _chkCheckUpdates.Checked = _cfg.CheckUpdates;
            _chkCycleAll.Checked = _cfg.HotkeyCycleAll;
            _chkWanAlerts.Checked = _cfg.NotifyWanChanges;
            _chkHomeOnly.Checked = _cfg.HomeNetworkOnly;
            _chkFailover.Checked = _cfg.FailoverEnabled;
            if (_chkMiniWidget != null) _chkMiniWidget.Checked = _cfg.MiniWidgetEnabled;
            if (_numHighPing != null) _numHighPing.Value = Math.Max(0, Math.Min(2000, _cfg.HighPingAlertMs));

            PopulateSelectors();

            if (_policies.Count > 0 || _hosts.Count > 0)
            {
                _lblLoadStatus.ForeColor = _palette.MutedText;
                _lblLoadStatus.Text = (_policies.Count + 1) + " / " + _hosts.Count;
            }
            UpdateTransportWarningUi();

            string lang = (_cfg.Language ?? "en").ToLowerInvariant();
            if (lang == "ru") _cmbLang.SelectedIndex = 1;
            else if (lang == "auto") _cmbLang.SelectedIndex = 2;
            else _cmbLang.SelectedIndex = 0;

            _txtHotkey.Text = _cfg.Hotkey ?? "";
            _txtProcesses.Text = _cfg.WatchedProcesses;
            _numPoll.Value = Math.Max(2, Math.Min(60, _cfg.PollIntervalSec));
            _btnRules.Text = GetRulesBtnText();
            _btnSchedule.Text = GetScheduleBtnText();
        }

        private void ApplyUiValuesToConfig()
        {
            _cfg.RouterUrl = _txtUrl.Text.Trim().TrimEnd('/');
            bool tokenMode = IsTokenModeSelected();
            _cfg.AuthMode = tokenMode ? "token" : "password";
            _cfg.DetectedFirmware = _detectedFirmware ?? "";
            _cfg.AuthScheme = _detectedScheme ?? "";
            if (tokenMode)
            {
                _cfg.SetAccessToken(_txtToken.Text);
                _cfg.SetPassword("");
            }
            else
            {
                _cfg.SetAccessToken("");
                _cfg.Login = _txtLogin.Text.Trim();
                _cfg.SetPassword(_txtPassword.Text);
            }
            _cfg.PingHost = string.IsNullOrWhiteSpace(_txtPingHost.Text) ? "1.1.1.1" : _txtPingHost.Text.Trim();

            if (_cmbLang.SelectedIndex == 1) _cfg.Language = "ru";
            else if (_cmbLang.SelectedIndex == 2) _cfg.Language = "auto";
            else _cfg.Language = "en";
            L.SetLanguage(_cfg.Language);

            PolicyInfo selPol = _cmbPolicy.SelectedItem as PolicyInfo;
            if (selPol != null)
            {
                _cfg.TargetPolicy = selPol.Id;
                _cfg.TargetPolicyLabel = string.IsNullOrWhiteSpace(selPol.Description) ? selPol.Id : selPol.Description;
            }
            else
            {
                _cfg.TargetPolicy = _cmbPolicy.Text.Trim();
                _cfg.TargetPolicyLabel = _cfg.TargetPolicy;
            }

            PolicyInfo foPol = _cmbFailoverPolicy.SelectedItem as PolicyInfo;
            _cfg.FailoverPolicy = foPol != null ? (foPol.Id ?? "") : "";

            HostInfo selHost = _cmbDevice.SelectedItem as HostInfo;
            if (selHost != null)
            {
                _cfg.TargetMac = selHost.Mac;
                _cfg.TargetName = string.IsNullOrWhiteSpace(selHost.Name) ? selHost.Ip : selHost.Name;
            }
            else
            {
                _cfg.TargetMac = NetworkHelper.NormalizeMac(_cmbDevice.Text);
                _cfg.TargetName = _cfg.TargetMac;
            }

            _cfg.AutoSwitchEnabled = _chkAuto.Checked;
            _cfg.SaveConfigOnRouter = _chkSaveRouter.Checked;
            _cfg.NotifyOnSwitch = _chkNotify.Checked;
            _cfg.CheckUpdates = _chkCheckUpdates.Checked;
            _cfg.HotkeyCycleAll = _chkCycleAll.Checked;
            _cfg.NotifyWanChanges = _chkWanAlerts.Checked;
            _cfg.FailoverEnabled = _chkFailover.Checked;
            if (_chkMiniWidget != null) _cfg.MiniWidgetEnabled = _chkMiniWidget.Checked;
            if (_numHighPing != null) _cfg.HighPingAlertMs = (int)_numHighPing.Value;
            _cfg.HomeNetworkOnly = _chkHomeOnly.Checked;
            if (_cfg.HomeNetworkOnly && string.IsNullOrWhiteSpace(_cfg.HomeGatewayIp))
            {
                _cfg.HomeGatewayIp = HomeNetworkHelper.DetectDefaultGatewayIp();
            }
            else if (!_cfg.HomeNetworkOnly)
            {
                _cfg.HomeGatewayIp = "";
            }
            _cfg.Hotkey = _txtHotkey.Text.Trim();
            _cfg.WatchedProcesses = _txtProcesses.Text.Trim();
            _cfg.PollIntervalSec = (int)_numPoll.Value;
            _cfg.AutoRules = _rules;
            _cfg.ScheduleRules = _schedules;
            _cfg.PolicyStyles = _styles;
        }

        private void OnExportClick(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = L.T("Export Settings (no passwords/tokens)", "Экспорт настроек (без паролей и токенов)");
                sfd.Filter = "JSON (*.json)|*.json";
                sfd.FileName = "netcraze-profiles-settings.json";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ApplyUiValuesToConfig();
                    ProfileIo.ExportToFile(sfd.FileName, _cfg);
                    EventLog.Add(LogLevel.Success, L.T("Settings exported (secrets excluded).", "Настройки экспортированы (без секретов)."));
                    FluentMessageBox.Show(this,
                        L.T("Settings exported successfully.\nTokens and passwords were NOT included.",
                            "Настройки успешно экспортированы.\nТокены и пароли НЕ включены в файл."),
                        "Netcraze Profiles",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    FluentMessageBox.Show(this, ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnImportClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = L.T("Import Settings", "Импорт настроек");
                ofd.Filter = "JSON (*.json)|*.json";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ProfileIo.ImportFromFile(ofd.FileName, _cfg);
                    L.SetLanguage(_cfg.Language);
                    CopyListsFromConfig();
                    LoadFromConfig();
                    EventLog.Add(LogLevel.Success, L.T("Settings imported from file.", "Настройки импортированы из файла."));
                    FluentMessageBox.Show(this,
                        L.T("Settings imported. Click Save to apply changes.",
                            "Настройки импортированы. Нажмите «Сохранить», чтобы применить."),
                        "Netcraze Profiles",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    FluentMessageBox.Show(this, ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private async Task<RouterAuthProbeResult> DetectFirmwareAsync(bool showPromptDialog)
        {
            string url = _txtUrl.Text.Trim();
            _btnDetect.Enabled = false;
            _lblFwStatus.ForeColor = _palette.MutedText;
            _lblFwStatus.Text = L.T("Checking...", "Проверка...");
            try
            {
                RouterAuthProbeResult probe = await KeeneticRciClient.ProbeRouterAuthAsync(url);
                if (probe.InCooldown)
                {
                    UpdateCooldownUi();
                    if (showPromptDialog)
                        FluentMessageBox.Show(this, probe.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return probe;
                }

                if (probe.Ok)
                {
                    _detectedScheme = probe.AuthScheme ?? "";
                    if (!string.IsNullOrEmpty(probe.FirmwareVersion))
                        _detectedFirmware = probe.FirmwareVersion;
                    if (!string.IsNullOrEmpty(probe.RecommendedMode))
                        SetAuthMode(probe.RecommendedMode, true);
                    UpdateFwStatusLabel();

                    _lblLoadStatus.ForeColor = Color.FromArgb(16, 185, 129);
                    _lblLoadStatus.Text = string.Equals(probe.RecommendedMode, "token", StringComparison.OrdinalIgnoreCase)
                        ? L.T("Enter token", "Введите токен")
                        : L.T("Enter login & password", "Введите логин и пароль");

                    if (showPromptDialog)
                    {
                        string prompt = string.Equals(probe.RecommendedMode, "token", StringComparison.OrdinalIgnoreCase)
                            ? L.T("Enter your Access Token (X-NDMA-TKN) and click \"Load from router\".\n(Management → Users and Access → Access Tokens)",
                                  "Введите токен доступа (X-NDMA-TKN) и нажмите «Загрузить с роутера».\n(Управление → Пользователи и доступ → Токены доступа)")
                            : L.T("Enter your router login and password and click \"Load from router\".",
                                  "Введите логин и пароль роутера и нажмите «Загрузить с роутера».");
                        FluentMessageBox.Show(this, probe.Message + "\n\n" + prompt, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return probe;
                }

                _lblFwStatus.ForeColor = probe.SuspectedIpBan || probe.AccessBlocked
                    ? Color.FromArgb(239, 68, 68)
                    : Color.FromArgb(245, 158, 11);
                _lblFwStatus.Text = probe.SuspectedIpBan
                    ? L.T("Possible IP ban!", "Возможен бан IP!")
                    : L.T("Not detected", "Не определена");
                UpdateCooldownUi();
                if (showPromptDialog && !string.IsNullOrEmpty(probe.Message))
                    FluentMessageBox.Show(this, probe.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return probe;
            }
            finally
            {
                _btnDetect.Enabled = true;
            }
        }

        private async Task LoadFromRouterAsync(bool showErrorDialog)
        {
            string url = _txtUrl.Text.Trim();
            string urlErr;
            if (!AuthGuard.IsValidRouterUrl(url, out urlErr))
            {
                if (showErrorDialog)
                    FluentMessageBox.Show(this, urlErr, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (AuthGuard.GetRemainingLockout(url) > TimeSpan.Zero)
            {
                UpdateCooldownUi();
                if (showErrorDialog)
                {
                    TimeSpan rem = AuthGuard.GetRemainingLockout(url);
                    FluentMessageBox.Show(this,
                        L.T("Anti-ban pause active (" + AuthGuard.FormatRemaining(rem) + " left) to avoid router IP ban.",
                            "Активна пауза защиты от бана (осталось " + AuthGuard.FormatRemaining(rem) + "), чтобы роутер не забанил IP."),
                        "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            bool tokenMode = IsTokenModeSelected();
            bool missingCreds = tokenMode
                ? string.IsNullOrWhiteSpace(_txtToken.Text)
                : (string.IsNullOrWhiteSpace(_txtLogin.Text) || string.IsNullOrEmpty(_txtPassword.Text));

            if (missingCreds)
            {
                // First safely probe firmware via read-only GET /auth so we ask for the right credential
                if (string.IsNullOrEmpty(_detectedScheme))
                {
                    RouterAuthProbeResult probe = await DetectFirmwareAsync(showErrorDialog);
                    if (probe != null && probe.Ok) return;
                }
                if (showErrorDialog)
                {
                    string ask = IsTokenModeSelected()
                        ? L.T("Enter your Access Token (X-NDMA-TKN).", "Введите токен доступа (X-NDMA-TKN).")
                        : L.T("Enter your router login and password.", "Введите логин и пароль роутера.");
                    FluentMessageBox.Show(this, ask, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    if (IsTokenModeSelected()) _txtToken.Focus();
                    else if (string.IsNullOrWhiteSpace(_txtLogin.Text)) _txtLogin.Focus();
                    else _txtPassword.Focus();
                }
                return;
            }

            if (tokenMode && !AuthGuard.IsTokenTransportSafe(url))
            {
                UpdateTransportWarningUi();
                if (showErrorDialog)
                {
                    FluentMessageBox.Show(this,
                        L.T("Access Token (X-NDMA-TKN) is allowed ONLY over HTTPS (e.g. https://192.168.1.1:8443) or 127.0.0.1:79.\nRequest was NOT sent.",
                            "Токен доступа (X-NDMA-TKN) разрешён ТОЛЬКО по HTTPS (например, https://192.168.1.1:8443) или 127.0.0.1:79.\nЗапрос НЕ отправлен."),
                        "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            _btnLoad.Enabled = false;
            _btnDetect.Enabled = false;
            _lblLoadStatus.ForeColor = _palette.MutedText;
            _lblLoadStatus.Text = L.Loading;
            try
            {
                string login = tokenMode ? "" : _txtLogin.Text.Trim();
                string pass = tokenMode ? "" : _txtPassword.Text;
                string tok = tokenMode ? _txtToken.Text : "";
                using (KeeneticRciClient client = new KeeneticRciClient(url, login, pass, tok))
                {
                    await client.AuthenticateAsync();
                    string fw = await client.FetchFirmwareVersionSafeAsync();
                    if (!string.IsNullOrEmpty(fw)) _detectedFirmware = fw;
                    if (!string.IsNullOrEmpty(client.DetectedScheme)) _detectedScheme = client.DetectedScheme;
                    UpdateFwStatusLabel();

                    _policies = await client.GetPoliciesAsync();
                    _hosts = await client.GetHostsAsync();

                    PopulateSelectors();

                    _lblLoadStatus.ForeColor = Color.FromArgb(16, 185, 129);
                    _lblLoadStatus.Text = "OK: " + (_policies.Count + 1) + " / " + _hosts.Count;
                }
            }
            catch (AuthGuardException agx)
            {
                if (agx.IsModeMismatch && !string.IsNullOrEmpty(agx.RecommendedMode))
                {
                    _detectedScheme = "ndw4";
                    SetAuthMode(agx.RecommendedMode, true);
                    UpdateFwStatusLabel();
                }
                _lblLoadStatus.ForeColor = Color.FromArgb(239, 68, 68);
                _lblLoadStatus.Text = agx.Remaining > TimeSpan.Zero
                    ? L.T("Pause: " + AuthGuard.FormatRemaining(agx.Remaining), "Пауза: " + AuthGuard.FormatRemaining(agx.Remaining))
                    : L.T("Switch to token", "Нужен токен");
                UpdateCooldownUi();
                if (showErrorDialog)
                {
                    FluentMessageBox.Show(this, agx.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                _lblLoadStatus.ForeColor = Color.FromArgb(239, 68, 68);
                _lblLoadStatus.Text = L.Error;
                UpdateCooldownUi();
                if (showErrorDialog)
                {
                    FluentMessageBox.Show(this, ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _btnDetect.Enabled = true;
                if (AuthGuard.GetRemainingLockout(url) <= TimeSpan.Zero)
                    _btnLoad.Enabled = true;
            }
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            string url = _txtUrl.Text.Trim();
            if (IsTokenModeSelected() && !string.IsNullOrWhiteSpace(_txtToken.Text) && !AuthGuard.IsTokenTransportSafe(url))
            {
                FluentMessageBox.Show(this,
                    L.T("Access Token (X-NDMA-TKN) requires HTTPS (e.g. https://192.168.1.1:8443) or 127.0.0.1:79.\nUpdate Router URL before saving.",
                        "Токен доступа (X-NDMA-TKN) требует HTTPS (например, https://192.168.1.1:8443) или 127.0.0.1:79.\nИсправьте URL роутера перед сохранением."),
                    "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ApplyUiValuesToConfig();
            ConfigStore.Save(_cfg);
            string logMsg = L.T("Settings saved.", "Настройки сохранены.");
            if (_cfg.HomeNetworkOnly && !string.IsNullOrEmpty(_cfg.HomeGatewayIp))
                logMsg += L.T(" (Home gateway: ", " (Домашний шлюз: ") + _cfg.HomeGatewayIp + ")";
            EventLog.Add(LogLevel.Info, logMsg);
            DialogResult = DialogResult.OK;
            Close();
        }
        private async Task OnCheckUpdatesClickAsync()
        {
            if (_btnCheckNow == null) return;
            _btnCheckNow.Enabled = false;
            string origText = _btnCheckNow.Text;
            _btnCheckNow.Text = L.T("Checking...", "Проверка...");
            try
            {
                UpdateCheckResult res = await UpdateChecker.CheckAsync();
                if (!string.IsNullOrEmpty(res.Error))
                {
                    FluentMessageBox.Show(this, res.Error, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (res.HasUpdate)
                {
                    string msg = L.T(
                        "New version available: v" + res.LatestVersion + " (current: v" + res.CurrentVersion + ").\n\nOpen GitHub release page?",
                        "Доступна новая версия: v" + res.LatestVersion + " (текущая: v" + res.CurrentVersion + ").\n\nОткрыть страницу релиза на GitHub?");
                    if (FluentMessageBox.Show(this, msg, "Netcraze Profiles", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    {
                        try { System.Diagnostics.Process.Start(res.ReleaseUrl); } catch { }
                    }
                }
                else
                {
                    FluentMessageBox.Show(this,
                        L.T("You are running the latest version (v" + res.CurrentVersion + ").",
                            "Установлена актуальная версия (v" + res.CurrentVersion + ")."),
                        "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            finally
            {
                if (!IsDisposed && _btnCheckNow != null)
                {
                    _btnCheckNow.Text = origText;
                    _btnCheckNow.Enabled = true;
                }
            }
        }
    }

}
