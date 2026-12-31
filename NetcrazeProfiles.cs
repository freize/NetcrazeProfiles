using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Netcraze Profiles")]
[assembly: AssemblyProduct("Netcraze Profiles")]
[assembly: AssemblyDescription("Netcraze Profiles — Keenetic / Netcraze policy switcher")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace NetcrazeProfiles
{
    public class AppConfig
    {
        public string RouterUrl { get; set; }
        public string Login { get; set; }
        public string PasswordEncrypted { get; set; }
        public string AccessTokenEncrypted { get; set; }
        public string TargetMac { get; set; }
        public string TargetName { get; set; }
        public string TargetPolicy { get; set; }
        public string TargetPolicyLabel { get; set; }
        public bool SaveConfigOnRouter { get; set; }
        public bool AutoSwitchEnabled { get; set; }
        public bool NotifyOnSwitch { get; set; }
        public string WatchedProcesses { get; set; }
        public int PollIntervalSec { get; set; }
        public string Language { get; set; }
        public string Hotkey { get; set; }
        public bool HotkeyCycleAll { get; set; }
        public bool CheckUpdates { get; set; }
        public string LastUpdateCheckUtc { get; set; }
        public List<string> PinnedMacs { get; set; }
        public List<PolicyStyle> PolicyStyles { get; set; }
        public List<AutoRule> AutoRules { get; set; }

        public AppConfig()
        {
            RouterUrl = "https://192.168.1.1:8443";
            Login = "admin";
            PasswordEncrypted = "";
            AccessTokenEncrypted = "";
            TargetMac = "";
            TargetName = "";
            TargetPolicy = "";
            TargetPolicyLabel = "";
            SaveConfigOnRouter = false;
            AutoSwitchEnabled = true;
            NotifyOnSwitch = true;
            WatchedProcesses = "qbittorrent, lgc, wgc, utorrent, bittorrent, transmission-qt, deluge, tixati, mediaget";
            PollIntervalSec = 5;
            Language = "en";
            Hotkey = "Ctrl+Alt+P";
            HotkeyCycleAll = false;
            CheckUpdates = true;
            LastUpdateCheckUtc = "";
            PinnedMacs = new List<string>();
            PolicyStyles = new List<PolicyStyle>();
            AutoRules = new List<AutoRule>();
        }

        public bool IsPinned(string mac)
        {
            if (PinnedMacs == null) return false;
            string n = NetworkHelper.NormalizeMac(mac);
            if (string.IsNullOrEmpty(n)) return false;
            for (int i = 0; i < PinnedMacs.Count; i++)
            {
                if (string.Equals(NetworkHelper.NormalizeMac(PinnedMacs[i]), n, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void TogglePin(string mac)
        {
            if (PinnedMacs == null) PinnedMacs = new List<string>();
            string n = NetworkHelper.NormalizeMac(mac);
            if (string.IsNullOrEmpty(n)) return;
            for (int i = PinnedMacs.Count - 1; i >= 0; i--)
            {
                if (string.Equals(NetworkHelper.NormalizeMac(PinnedMacs[i]), n, StringComparison.OrdinalIgnoreCase))
                {
                    PinnedMacs.RemoveAt(i);
                    return;
                }
            }
            PinnedMacs.Add(n);
        }

        public PolicyStyle GetStyle(string policyId)
        {
            if (PolicyStyles == null) return null;
            string target = policyId ?? "";
            for (int i = 0; i < PolicyStyles.Count; i++)
            {
                PolicyStyle st = PolicyStyles[i];
                if (st != null && string.Equals(st.PolicyId ?? "", target, StringComparison.OrdinalIgnoreCase))
                    return st;
            }
            return null;
        }

        public string GetPassword()
        {
            if (string.IsNullOrEmpty(PasswordEncrypted)) return "";
            try
            {
                byte[] enc = Convert.FromBase64String(PasswordEncrypted);
                byte[] plain = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch
            {
                return "";
            }
        }

        public void SetPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                PasswordEncrypted = "";
                return;
            }
            byte[] plain = Encoding.UTF8.GetBytes(password);
            byte[] enc = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            PasswordEncrypted = Convert.ToBase64String(enc);
        }

        public string GetAccessToken()
        {
            if (string.IsNullOrEmpty(AccessTokenEncrypted)) return "";
            try
            {
                byte[] enc = Convert.FromBase64String(AccessTokenEncrypted);
                byte[] plain = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain).Trim();
            }
            catch
            {
                return "";
            }
        }

        public void SetAccessToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                AccessTokenEncrypted = "";
                return;
            }
            byte[] plain = Encoding.UTF8.GetBytes(token.Trim());
            byte[] enc = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            AccessTokenEncrypted = Convert.ToBase64String(enc);
        }

        public List<string> GetWatchedProcessList()
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(WatchedProcesses)) return result;
            string[] parts = WatchedProcesses.Split(new char[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string name = part.Trim().ToLowerInvariant();
                if (name.EndsWith(".exe")) name = name.Substring(0, name.Length - 4);
                if (name.Length > 0 && !result.Contains(name)) result.Add(name);
            }
            return result;
        }
    }

    public static class L
    {
        private static string _lang = "en";

        public static void SetLanguage(string pref)
        {
            string p = (pref ?? "en").Trim().ToLowerInvariant();
            if (p == "auto")
            {
                string ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
                _lang = (ui == "ru") ? "ru" : "en";
            }
            else if (p == "ru")
            {
                _lang = "ru";
            }
            else
            {
                _lang = "en";
            }
        }

        public static bool IsRu { get { return _lang == "ru"; } }

        public static string T(string en, string ru)
        {
            return IsRu ? ru : en;
        }

        public static string SettingsTitle { get { return T("Netcraze Profiles — Settings", "Netcraze Profiles — Настройки"); } }
        public static string RouterUrl { get { return T("Router URL (RCI):", "URL роутера (RCI):"); } }
        public static string TokenLabel { get { return T("Token (X-NDMA-TKN):", "Токен (X-NDMA-TKN):"); } }
        public static string OrLogin { get { return T("or Login:", "или Логин:"); } }
        public static string AndPassword { get { return T("and Password:", "и Пароль:"); } }
        public static string PasswordShort { get { return T("Password:", "Пароль:"); } }
        public static string LoadFromRouter { get { return T("Load from router", "Загрузить с роутера"); } }
        public static string Loading { get { return T("Loading...", "Загрузка..."); } }
        public static string PrimaryPolicy { get { return T("Primary policy:", "Основная политика:"); } }
        public static string PrimaryDevice { get { return T("Primary device:", "Основное устройство:"); } }
        public static string LanguageLabel { get { return T("Language:", "Язык:"); } }
        public static string AutoSwitchCheck { get { return T("Auto-switch to Default when P2P / torrent apps are running", "Авто-переключение на Default при запуске P2P / торрентов"); } }
        public static string ProcessesLabel { get { return T("Processes (comma):", "Процессы (через ,):"); } }
        public static string PollLabel { get { return T("Poll interval (sec):", "Интервал проверки (с):"); } }
        public static string SaveRouterCheck { get { return T("Save config to router flash (system configuration save)", "Сохранять конфиг на роутере (system configuration save)"); } }
        public static string NotifyCheck { get { return T("Show notifications on switch", "Показывать уведомления при переключении"); } }
        public static string SecurityNote { get { return T("Recommended: Access Token over HTTPS (Management -> Users -> Access Tokens). Credentials are encrypted via Windows DPAPI.", "Рекомендуется токен по HTTPS (Управление -> Пользователи -> Токены). Данные шифруются через Windows DPAPI."); } }
        public static string Save { get { return T("Save", "Сохранить"); } }
        public static string Cancel { get { return T("Cancel", "Отмена"); } }
        public static string Error { get { return T("Error", "Ошибка"); } }
        public static string NotConfigured { get { return T("Not configured — open Settings", "Не настроено — откройте «Настройки»"); } }
        public static string Configure { get { return T("Configure...", "Настроить..."); } }
        public static string SwitchPolicy { get { return T("Switch policy", "Переключить политику"); } }
        public static string SelectPolicy { get { return T("Select policy (this PC)", "Выбрать политику (этот ПК)"); } }
        public static string OtherDevices { get { return T("Other devices", "Другие устройства"); } }
        public static string MenuAutoP2P { get { return T("Auto-switch to Default for P2P", "Авто на Default при P2P / торрентах"); } }
        public static string MenuSaveRouter { get { return T("Save config on router", "Сохранять конфиг на роутере"); } }
        public static string MenuStartup { get { return T("Start with Windows", "Запускать вместе с Windows"); } }
        public static string MenuLanguage { get { return T("Language", "Язык"); } }
        public static string MenuRefresh { get { return T("Refresh status", "Обновить статус"); } }
        public static string MenuSettings { get { return T("Settings...", "Настройки..."); } }
        public static string MenuExit { get { return T("Exit", "Выход"); } }
        public static string DefaultPolicy { get { return T("Default policy", "По умолчанию (Default)"); } }
        public static string EmptyDevices { get { return T("No devices loaded (refresh status)", "Список пуст (обновите статус)"); } }
        public static string ConfigureFirst { get { return T("Configure connection first", "Сначала настройте подключение"); } }
        public static string Disconnected { get { return T("Offline", "Нет связи"); } }
        public static string AuthPaused { get { return T("Paused (auth error)", "Пауза (ошибка входа)"); } }
        public static string RetrySwitch { get { return T("Retry / refresh", "Повторить / обновить"); } }
        public static string SwitchToDefault { get { return T("Switch to Default", "Переключить на Default"); } }
        public static string SwitchToPrefix { get { return T("Switch to ", "Переключить на "); } }
        public static string ReturnToPrefix { get { return T("Return to ", "Вернуть на "); } }
        public static string SwitchedToPrefix { get { return T("Switched to: ", "Переключено на: "); } }
        public static string AuthErrorTitle { get { return T("Netcraze Profiles — connection error", "Netcraze Profiles — ошибка связи"); } }
        public static string ErrTitle { get { return T("Netcraze Profiles — error", "Netcraze Profiles — ошибка"); } }
        public static string AuthPausedHint { get { return T("\n\nBackground polling paused to prevent router IP lockout.", "\n\nАвтоопрос роутера приостановлен, чтобы избежать блокировки IP."); } }
        public static string AlreadyRunning { get { return T("Netcraze Profiles is already running in the system tray.", "Netcraze Profiles уже запущено в системном трее."); } }
        public static string AutoLabel { get { return T("auto", "авто"); } }
    }

    public class ThemePalette
    {
        public bool IsDark { get; set; }
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentText { get; set; }
        public Color Back { get; set; }
        public Color Surface { get; set; }
        public Color InputBack { get; set; }
        public Color HoverBack { get; set; }
        public Color Border { get; set; }
        public Color Separator { get; set; }
        public Color Text { get; set; }
        public Color MutedText { get; set; }
    }

    public static class ThemeHelper
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMUTABLE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        public static bool IsSystemDark()
        {
            return !ReadPersonalizeBool("SystemUsesLightTheme", false);
        }

        public static bool IsAppsDark()
        {
            return !ReadPersonalizeBool("AppsUseLightTheme", false);
        }

        private static bool ReadPersonalizeBool(string valueName, bool fallback)
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (rk != null)
                    {
                        object v = rk.GetValue(valueName);
                        if (v is int) return ((int)v) != 0;
                    }
                }
            }
            catch
            {
            }
            return fallback;
        }

        public static Color GetAccentColor()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM", false))
                {
                    if (rk != null)
                    {
                        object raw = rk.GetValue("AccentColor");
                        if (raw != null)
                        {
                            uint abgr = unchecked((uint)Convert.ToInt32(raw));
                            int r = (int)(abgr & 0xFF);
                            int g = (int)((abgr >> 8) & 0xFF);
                            int b = (int)((abgr >> 16) & 0xFF);
                            return Color.FromArgb(255, r, g, b);
                        }
                    }
                }
            }
            catch
            {
            }
            return Color.FromArgb(255, 0, 120, 212);
        }

        public static Color Blend(Color bg, Color fg, double fgRatio)
        {
            int r = (int)Math.Round(bg.R * (1 - fgRatio) + fg.R * fgRatio);
            int g = (int)Math.Round(bg.G * (1 - fgRatio) + fg.G * fgRatio);
            int b = (int)Math.Round(bg.B * (1 - fgRatio) + fg.B * fgRatio);
            return Color.FromArgb(255, Clamp(r), Clamp(g), Clamp(b));
        }

        private static int Clamp(int v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return v;
        }

        public static ThemePalette GetPalette(bool forSystemMenu)
        {
            bool dark = forSystemMenu ? IsSystemDark() : IsAppsDark();
            Color accent = GetAccentColor();
            double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
            Color accentText = lum > 0.62 ? Color.FromArgb(20, 20, 20) : Color.White;

            if (dark)
            {
                Color back = Color.FromArgb(32, 32, 32);
                Color surface = Color.FromArgb(43, 43, 43);
                return new ThemePalette
                {
                    IsDark = true,
                    Accent = accent,
                    AccentHover = Blend(accent, Color.White, 0.14),
                    AccentText = accentText,
                    Back = back,
                    Surface = surface,
                    InputBack = Color.FromArgb(50, 50, 50),
                    HoverBack = Blend(surface, accent, 0.28),
                    Border = Color.FromArgb(66, 66, 66),
                    Separator = Color.FromArgb(64, 64, 64),
                    Text = Color.FromArgb(243, 243, 243),
                    MutedText = Color.FromArgb(168, 168, 168)
                };
            }
            else
            {
                Color back = Color.FromArgb(243, 243, 243);
                Color surface = Color.FromArgb(250, 250, 250);
                return new ThemePalette
                {
                    IsDark = false,
                    Accent = accent,
                    AccentHover = Blend(accent, Color.Black, 0.10),
                    AccentText = accentText,
                    Back = back,
                    Surface = surface,
                    InputBack = Color.White,
                    HoverBack = Blend(surface, accent, 0.18),
                    Border = Color.FromArgb(214, 214, 214),
                    Separator = Color.FromArgb(222, 222, 222),
                    Text = Color.FromArgb(26, 26, 26),
                    MutedText = Color.FromArgb(102, 102, 102)
                };
            }
        }

        public static void ApplyWindowChrome(IntPtr handle, bool isDark)
        {
            try
            {
                int darkVal = isDark ? 1 : 0;
                DwmSetWindowAttribute(handle, DWMWA_USE_IMMUTABLE_DARK_MODE, ref darkVal, sizeof(int));
            }
            catch
            {
            }
            try
            {
                int roundVal = DWMWCP_ROUND;
                DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundVal, sizeof(int));
            }
            catch
            {
            }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class ModernColorTable : ProfessionalColorTable
    {
        private readonly ThemePalette _p;
        public ModernColorTable(ThemePalette p) { _p = p; UseSystemColors = false; }
        public override Color ToolStripDropDownBackground { get { return _p.Surface; } }
        public override Color MenuBorder { get { return _p.Border; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return _p.HoverBack; } }
        public override Color ImageMarginGradientBegin { get { return _p.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return _p.Surface; } }
        public override Color ImageMarginGradientEnd { get { return _p.Surface; } }
        public override Color SeparatorDark { get { return _p.Separator; } }
        public override Color SeparatorLight { get { return Color.Transparent; } }
    }

    public class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette _p;

        public ModernMenuRenderer(ThemePalette palette) : base(new ModernColorTable(palette))
        {
            _p = palette;
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (Brush b = new SolidBrush(_p.Surface))
            {
                e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen pen = new Pen(_p.Border, 1f))
            {
                e.Graphics.DrawRectangle(pen, r);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush b = new SolidBrush(_p.HoverBack))
            {
                g.FillPath(b, path);
            }
            // Subtle accent left pill matching Windows 11
            Rectangle pill = new Rectangle(6, (e.Item.Height / 2) - 6, 3, 12);
            using (GraphicsPath pp = ThemeHelper.CreateRoundedRect(pill, 1))
            using (Brush pb = new SolidBrush(_p.Accent))
            {
                g.FillPath(pb, pp);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = _p.MutedText;
            }
            else if (e.Item.Selected)
            {
                e.TextColor = _p.Text;
            }
            else
            {
                e.TextColor = _p.Text;
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            Rectangle box = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(box, 4))
            using (Brush b = new SolidBrush(_p.Accent))
            {
                g.FillPath(b, path);
            }
            using (Pen pen = new Pen(_p.AccentText, 2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                PointF p1 = new PointF(box.X + box.Width * 0.24f, box.Y + box.Height * 0.54f);
                PointF p2 = new PointF(box.X + box.Width * 0.44f, box.Y + box.Height * 0.74f);
                PointF p3 = new PointF(box.X + box.Width * 0.78f, box.Y + box.Height * 0.30f);
                g.DrawLines(pen, new PointF[] { p1, p2, p3 });
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(_p.Separator, 1f))
            {
                e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? _p.MutedText : _p.Separator;
            base.OnRenderArrow(e);
        }
    }

    public class ModernFieldHost : Panel
    {
        private readonly ThemePalette _p;
        private readonly Control _child;
        private bool _focused;
        private bool _hovered;

        public ModernFieldHost(ThemePalette palette, Control child, int left, int top, int width, int height, Padding innerPad)
        {
            _p = palette;
            _child = child;
            Left = left;
            Top = top;
            Width = width;
            Height = height;
            BackColor = palette.Back;
            DoubleBuffered = true;

            child.BackColor = palette.InputBack;
            child.ForeColor = palette.Text;
            child.Left = innerPad.Left;
            child.Top = innerPad.Top;
            child.Width = Math.Max(10, width - innerPad.Left - innerPad.Right);
            if (child is TextBox && ((TextBox)child).Multiline)
            {
                child.Height = Math.Max(16, height - innerPad.Top - innerPad.Bottom);
            }

            Controls.Add(child);

            child.Enter += OnChildEnter;
            child.Leave += OnChildLeave;
            child.MouseEnter += OnAnyMouseEnter;
            child.MouseLeave += OnAnyMouseLeave;
            MouseEnter += OnAnyMouseEnter;
            MouseLeave += OnAnyMouseLeave;
            Click += (s, e) => { if (!_child.Focused) _child.Focus(); };
        }

        private void OnChildEnter(object sender, EventArgs e) { _focused = true; Invalidate(); }
        private void OnChildLeave(object sender, EventArgs e) { _focused = false; Invalidate(); }
        private void OnAnyMouseEnter(object sender, EventArgs e) { _hovered = true; Invalidate(); }
        private void OnAnyMouseLeave(object sender, EventArgs e)
        {
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
            {
                _hovered = false;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color borderColor = _focused
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush bg = new SolidBrush(_p.InputBack))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (_focused)
            {
                using (Pen accentLine = new Pen(_p.Accent, 2f))
                {
                    accentLine.StartCap = LineCap.Round;
                    accentLine.EndCap = LineCap.Round;
                    g.DrawLine(accentLine, 6, Height - 2, Width - 7, Height - 2);
                }
            }
        }
    }

    public class ModernButton : Button
    {
        private readonly ThemePalette _p;
        private readonly bool _primary;
        private bool _hovered;
        private bool _pressed;

        public ModernButton(ThemePalette palette, bool primary)
        {
            _p = palette;
            _primary = primary;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Color fill;
            Color border;
            Color textColor;

            if (!Enabled)
            {
                fill = ThemeHelper.Blend(_p.Surface, _p.Back, 0.5);
                border = _p.Separator;
                textColor = _p.MutedText;
            }
            else if (_primary)
            {
                fill = _pressed
                    ? ThemeHelper.Blend(_p.Accent, Color.Black, 0.14)
                    : (_hovered ? _p.AccentHover : _p.Accent);
                border = fill;
                textColor = _p.AccentText;
            }
            else
            {
                fill = _pressed
                    ? _p.HoverBack
                    : (_hovered ? ThemeHelper.Blend(_p.Surface, _p.Accent, 0.16) : _p.Surface);
                border = _hovered ? ThemeHelper.Blend(_p.Border, _p.Accent, 0.45) : _p.Border;
                textColor = _p.Text;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(bg, path);
                if (!_primary || !Enabled) g.DrawPath(pen, path);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                Rectangle fr = new Rectangle(2, 2, Width - 5, Height - 5);
                using (GraphicsPath fp = ThemeHelper.CreateRoundedRect(fr, 4))
                using (Pen fpen = new Pen(_primary ? _p.AccentText : _p.Accent, 1f))
                {
                    fpen.DashStyle = DashStyle.Dot;
                    g.DrawPath(fpen, fp);
                }
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    public class ModernSelect : Control
    {
        private const int ChevronWidth = 30;

        private readonly ThemePalette _p;
        private readonly bool _editable;
        private readonly TextBox _edit;
        private readonly List<object> _items = new List<object>();
        private readonly ContextMenuStrip _popup;

        private int _selectedIndex = -1;
        private bool _hovered;
        private bool _chevHovered;
        private bool _dropped;
        private bool _suppressTextChange;

        public int MinDropDownWidth { get; set; }
        public List<object> Items { get { return _items; } }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value >= 0 && value < _items.Count)
                {
                    _selectedIndex = value;
                    string s = Convert.ToString(_items[value]) ?? "";
                    if (_editable && _edit != null)
                    {
                        _suppressTextChange = true;
                        _edit.Text = s;
                        _suppressTextChange = false;
                    }
                    base.Text = s;
                }
                else
                {
                    _selectedIndex = -1;
                }
                Invalidate();
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : null; }
            set
            {
                if (value == null)
                {
                    _selectedIndex = -1;
                    Invalidate();
                    return;
                }
                int idx = _items.IndexOf(value);
                if (idx >= 0) SelectedIndex = idx;
                else
                {
                    _selectedIndex = -1;
                    Text = Convert.ToString(value) ?? "";
                }
            }
        }

        public override string Text
        {
            get { return (_editable && _edit != null) ? _edit.Text : base.Text; }
            set
            {
                string val = value ?? "";
                base.Text = val;
                if (_editable && _edit != null)
                {
                    _suppressTextChange = true;
                    _edit.Text = val;
                    _suppressTextChange = false;
                }
                int match = -1;
                for (int i = 0; i < _items.Count; i++)
                {
                    if (string.Equals(Convert.ToString(_items[i]), val, StringComparison.Ordinal))
                    {
                        match = i;
                        break;
                    }
                }
                _selectedIndex = match;
                Invalidate();
            }
        }

        public ModernSelect(ThemePalette palette, bool editable)
        {
            _p = palette;
            _editable = editable;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = palette.Back;
            ForeColor = palette.Text;
            Cursor = editable ? Cursors.Default : Cursors.Hand;

            _popup = new ContextMenuStrip();
            _popup.Renderer = new ModernMenuRenderer(palette);
            _popup.ShowImageMargin = false;
            _popup.ShowCheckMargin = true;
            _popup.Padding = new Padding(2, 4, 2, 4);
            _popup.MaximumSize = new Size(560, 280);
            _popup.Opening += (s, e) => ThemeHelper.ApplyWindowChrome(_popup.Handle, _p.IsDark);
            _popup.Closed += (s, e) => { _dropped = false; Invalidate(); };

            if (_editable)
            {
                _edit = new TextBox
                {
                    BorderStyle = BorderStyle.None,
                    BackColor = palette.InputBack,
                    ForeColor = palette.Text,
                    Font = Font
                };
                _edit.TextChanged += OnEditTextChanged;
                _edit.Enter += (s, e) => Invalidate();
                _edit.Leave += (s, e) => Invalidate();
                _edit.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Down && e.Alt)
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        OpenPopup();
                    }
                };
                _edit.MouseEnter += (s, e) => { _hovered = true; Invalidate(); };
                _edit.MouseLeave += (s, e) => UpdateHover();
                Controls.Add(_edit);
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_edit != null) _edit.Font = Font;
            _popup.Font = Font;
            LayoutEdit();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutEdit();
        }

        private void LayoutEdit()
        {
            if (_edit == null) return;
            _edit.Left = 9;
            _edit.Width = Math.Max(20, Width - ChevronWidth - 12);
            _edit.Top = Math.Max(2, (Height - _edit.PreferredHeight) / 2);
        }

        private void OnEditTextChanged(object sender, EventArgs e)
        {
            if (_suppressTextChange) return;
            base.Text = _edit.Text;
            int match = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(Convert.ToString(_items[i]), _edit.Text, StringComparison.Ordinal))
                {
                    match = i;
                    break;
                }
            }
            _selectedIndex = match;
        }

        private Rectangle ChevronRect
        {
            get { return new Rectangle(Width - ChevronWidth, 1, ChevronWidth - 1, Height - 2); }
        }

        private void UpdateHover()
        {
            Point pt = PointToClient(Cursor.Position);
            bool inside = ClientRectangle.Contains(pt);
            bool chev = inside && ChevronRect.Contains(pt);
            if (_hovered != inside || _chevHovered != chev)
            {
                _hovered = inside;
                _chevHovered = chev;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { UpdateHover(); base.OnMouseEnter(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            UpdateHover();
            if (_editable) Cursor = ChevronRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            UpdateHover();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (!_editable || ChevronRect.Contains(e.Location))
            {
                Focus();
                if (_dropped) _popup.Close();
                else OpenPopup();
            }
            else if (_edit != null)
            {
                _edit.Focus();
            }
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Down || keyData == Keys.Up || keyData == Keys.Enter || keyData == Keys.Space)
                return !_editable;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!_editable)
            {
                if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.KeyCode == Keys.Down && e.Alt))
                {
                    e.Handled = true;
                    OpenPopup();
                }
                else if (e.KeyCode == Keys.Down && _selectedIndex < _items.Count - 1)
                {
                    SelectedIndex = _selectedIndex + 1;
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Up && _selectedIndex > 0)
                {
                    SelectedIndex = _selectedIndex - 1;
                    e.Handled = true;
                }
            }
        }

        private void OpenPopup()
        {
            _popup.Items.Clear();
            _popup.Renderer = new ModernMenuRenderer(_p);
            _popup.Font = Font;

            if (_items.Count == 0)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem(L.EmptyDevices) { Enabled = false };
                empty.Padding = new Padding(4, 3, 12, 3);
                _popup.Items.Add(empty);
                _popup.MinimumSize = new Size(Math.Max(Width, MinDropDownWidth), 0);
                _dropped = true;
                Invalidate();
                _popup.Show(this, new Point(0, Height + 2));
                return;
            }

            int minW = Math.Max(Width, MinDropDownWidth);
            for (int i = 0; i < _items.Count; i++)
            {
                int idx = i;
                string label = Convert.ToString(_items[i]) ?? "";
                ToolStripMenuItem mi = new ToolStripMenuItem(label);
                mi.Checked = (i == _selectedIndex);
                mi.Font = (i == _selectedIndex) ? new Font(Font, FontStyle.Bold) : Font;
                mi.Padding = new Padding(4, 3, 12, 3);
                mi.Click += (s, e) => SelectedIndex = idx;
                _popup.Items.Add(mi);

                int w = TextRenderer.MeasureText(label, mi.Font).Width + 54;
                if (w > minW) minW = w;
            }
            _popup.MinimumSize = new Size(Math.Min(minW, 540), 0);
            _dropped = true;
            Invalidate();
            _popup.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            bool hasFocus = Focused || (_edit != null && _edit.Focused) || _dropped;
            Color borderColor = hasFocus
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush bg = new SolidBrush(_p.InputBack))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // Subtle hover highlight on chevron area
            if (_chevHovered || _dropped || (!_editable && _hovered))
            {
                Rectangle cr = new Rectangle(Width - ChevronWidth + 1, 2, ChevronWidth - 3, Height - 4);
                using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(cr, 4))
                using (Brush hb = new SolidBrush(_p.HoverBack))
                {
                    g.FillPath(hb, cp);
                }
            }

            if (_editable)
            {
                using (Pen div = new Pen(_p.Separator, 1f))
                {
                    g.DrawLine(div, Width - ChevronWidth, 6, Width - ChevronWidth, Height - 7);
                }
            }

            // Crisp chevron arrow
            float cx = Width - (ChevronWidth * 0.5f);
            float cy = Height * 0.5f;
            Color chevColor = (_chevHovered || _dropped || hasFocus) ? _p.Text : _p.MutedText;
            using (Pen cpen = new Pen(chevColor, 1.5f))
            {
                cpen.StartCap = LineCap.Round;
                cpen.EndCap = LineCap.Round;
                cpen.LineJoin = LineJoin.Round;
                PointF[] pts = _dropped
                    ? new PointF[] { new PointF(cx - 4f, cy + 1.8f), new PointF(cx, cy - 2.2f), new PointF(cx + 4f, cy + 1.8f) }
                    : new PointF[] { new PointF(cx - 4f, cy - 1.5f), new PointF(cx, cy + 2.5f), new PointF(cx + 4f, cy - 1.5f) };
                g.DrawLines(cpen, pts);
            }

            // Read-only selected text
            if (!_editable)
            {
                string display = SelectedItem != null ? (Convert.ToString(SelectedItem) ?? "") : base.Text;
                Rectangle tr = new Rectangle(10, 0, Math.Max(0, Width - ChevronWidth - 12), Height);
                TextRenderer.DrawText(
                    g,
                    display,
                    Font,
                    tr,
                    string.IsNullOrEmpty(display) ? _p.MutedText : _p.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Windows 11 bottom accent line on focus / open
            if (hasFocus)
            {
                using (Pen accentLine = new Pen(_p.Accent, 2f))
                {
                    accentLine.StartCap = LineCap.Round;
                    accentLine.EndCap = LineCap.Round;
                    g.DrawLine(accentLine, 6, Height - 2, Width - 7, Height - 2);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _popup.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public class ModernNumberBox : Control
    {
        private const int BtnW = 24;

        private readonly ThemePalette _p;
        private readonly TextBox _edit;
        private int _min = 2;
        private int _max = 60;
        private int _value = 5;
        private bool _hovered;
        private int _hoverPart; // 0 none, 1 minus, 2 plus

        public int Minimum { get { return _min; } set { _min = value; Value = _value; } }
        public int Maximum { get { return _max; } set { _max = value; Value = _value; } }

        public int Value
        {
            get
            {
                int parsed;
                if (int.TryParse(_edit.Text.Trim(), out parsed)) _value = Clamp(parsed);
                return _value;
            }
            set
            {
                _value = Clamp(value);
                _edit.Text = _value.ToString(CultureInfo.InvariantCulture);
                Invalidate();
            }
        }

        public ModernNumberBox(ThemePalette palette)
        {
            _p = palette;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = palette.Back;
            ForeColor = palette.Text;

            _edit = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = palette.InputBack,
                ForeColor = palette.Text,
                TextAlign = HorizontalAlignment.Center,
                Text = _value.ToString(CultureInfo.InvariantCulture)
            };
            _edit.Enter += (s, e) => Invalidate();
            _edit.Leave += (s, e) => { Value = Value; Invalidate(); };
            _edit.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Up) { Value = Value + 1; e.Handled = true; }
                else if (e.KeyCode == Keys.Down) { Value = Value - 1; e.Handled = true; }
            };
            _edit.MouseEnter += (s, e) => { _hovered = true; Invalidate(); };
            _edit.MouseLeave += (s, e) => UpdateHover();
            Controls.Add(_edit);
        }

        private int Clamp(int v)
        {
            if (v < _min) return _min;
            if (v > _max) return _max;
            return v;
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            _edit.Font = Font;
            LayoutEdit();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutEdit();
        }

        private void LayoutEdit()
        {
            _edit.Left = BtnW + 2;
            _edit.Width = Math.Max(20, Width - BtnW * 2 - 4);
            _edit.Top = Math.Max(2, (Height - _edit.PreferredHeight) / 2);
        }

        private Rectangle MinusRect { get { return new Rectangle(1, 1, BtnW, Height - 2); } }
        private Rectangle PlusRect { get { return new Rectangle(Width - BtnW - 1, 1, BtnW, Height - 2); } }

        private void UpdateHover()
        {
            Point pt = PointToClient(Cursor.Position);
            bool inside = ClientRectangle.Contains(pt);
            int part = 0;
            if (inside)
            {
                if (MinusRect.Contains(pt)) part = 1;
                else if (PlusRect.Contains(pt)) part = 2;
            }
            if (_hovered != inside || _hoverPart != part)
            {
                _hovered = inside;
                _hoverPart = part;
                Cursor = part != 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { UpdateHover(); base.OnMouseEnter(e); }
        protected override void OnMouseMove(MouseEventArgs e) { UpdateHover(); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { UpdateHover(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (MinusRect.Contains(e.Location)) Value = Value - 1;
            else if (PlusRect.Contains(e.Location)) Value = Value + 1;
            else _edit.Focus();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Value = Value + (e.Delta > 0 ? 1 : -1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            bool hasFocus = _edit.Focused;
            Color borderColor = hasFocus
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush bg = new SolidBrush(_p.InputBack))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (_hoverPart == 1)
            {
                Rectangle r = new Rectangle(2, 2, BtnW - 2, Height - 4);
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(r, 4))
                using (Brush hb = new SolidBrush(_p.HoverBack)) g.FillPath(hb, hp);
            }
            else if (_hoverPart == 2)
            {
                Rectangle r = new Rectangle(Width - BtnW, 2, BtnW - 2, Height - 4);
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(r, 4))
                using (Brush hb = new SolidBrush(_p.HoverBack)) g.FillPath(hb, hp);
            }

            using (Pen div = new Pen(_p.Separator, 1f))
            {
                g.DrawLine(div, BtnW + 1, 6, BtnW + 1, Height - 7);
                g.DrawLine(div, Width - BtnW - 1, 6, Width - BtnW - 1, Height - 7);
            }

            // Crisp minus and plus glyphs
            float cy = Height * 0.5f;
            float mcx = MinusRect.X + MinusRect.Width * 0.5f;
            float pcx = PlusRect.X + PlusRect.Width * 0.5f;
            using (Pen mpen = new Pen(_hoverPart == 1 ? _p.Text : _p.MutedText, 1.5f))
            using (Pen ppen = new Pen(_hoverPart == 2 ? _p.Text : _p.MutedText, 1.5f))
            {
                mpen.StartCap = LineCap.Round; mpen.EndCap = LineCap.Round;
                ppen.StartCap = LineCap.Round; ppen.EndCap = LineCap.Round;
                g.DrawLine(mpen, mcx - 4f, cy, mcx + 4f, cy);
                g.DrawLine(ppen, pcx - 4f, cy, pcx + 4f, cy);
                g.DrawLine(ppen, pcx, cy - 4f, pcx, cy + 4f);
            }

            if (hasFocus)
            {
                using (Pen accentLine = new Pen(_p.Accent, 2f))
                {
                    accentLine.StartCap = LineCap.Round;
                    accentLine.EndCap = LineCap.Round;
                    g.DrawLine(accentLine, 6, Height - 2, Width - 7, Height - 2);
                }
            }
        }
    }

    public static class ConfigStore
    {
        public static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NetcrazeProfiles");
        public static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string text = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    AppConfig cfg = Json.Deserialize<AppConfig>(text);
                    if (cfg != null)
                    {
                        if (string.IsNullOrWhiteSpace(cfg.RouterUrl)) cfg.RouterUrl = "https://192.168.1.1:8443";
                        if (string.IsNullOrWhiteSpace(cfg.Language)) cfg.Language = "en";
                        if (cfg.PollIntervalSec < 2) cfg.PollIntervalSec = 5;
                        if (cfg.Hotkey == null) cfg.Hotkey = "Ctrl+Alt+P";
                        if (cfg.LastUpdateCheckUtc == null) cfg.LastUpdateCheckUtc = "";
                        if (cfg.PinnedMacs == null) cfg.PinnedMacs = new List<string>();
                        if (cfg.PolicyStyles == null) cfg.PolicyStyles = new List<PolicyStyle>();
                        if (cfg.AutoRules == null) cfg.AutoRules = new List<AutoRule>();
                        return cfg;
                    }
                }
            }
            catch
            {
            }
            AppConfig def = new AppConfig();
            def.TargetMac = NetworkHelper.DetectLocalMac();
            return def;
        }

        public static void Save(AppConfig cfg)
        {
            if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir);
            string text = Json.Serialize(cfg);
            File.WriteAllText(ConfigPath, text, Encoding.UTF8);
        }
    }

    public static class NetworkHelper
    {
        public static string NormalizeMac(string mac)
        {
            if (string.IsNullOrWhiteSpace(mac)) return "";
            return mac.Trim().Replace('-', ':').ToLowerInvariant();
        }

        public static string DetectLocalMac()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                string fallback = "";
                foreach (NetworkInterface nic in nics)
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string desc = ((nic.Name ?? "") + " " + (nic.Description ?? "")).ToLowerInvariant();
                    if (desc.Contains("hyper-v") || desc.Contains("vethernet") || desc.Contains("virtual") ||
                        desc.Contains("wsl") || desc.Contains("vmware") || desc.Contains("tap") || desc.Contains("vpn"))
                        continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    bool hasLanIp = false;
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        string ip = addr.Address.ToString();
                        if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                        {
                            hasLanIp = true;
                            break;
                        }
                    }
                    if (!hasLanIp) continue;
                    byte[] bytes = nic.GetPhysicalAddress().GetAddressBytes();
                    if (bytes.Length != 6) continue;
                    string mac = string.Join(":", bytes.Select(b => b.ToString("x2")).ToArray());
                    if (mac.StartsWith("00:15:5d:")) continue;

                    if (props.GatewayAddresses != null && props.GatewayAddresses.Count > 0)
                        return mac;
                    if (fallback == "") fallback = mac;
                }
                return fallback;
            }
            catch
            {
            }
            return "";
        }
    }

    public class PolicyInfo
    {
        public string Id { get; set; }
        public string Description { get; set; }

        public string DisplayName
        {
            get
            {
                if (string.IsNullOrEmpty(Id))
                    return string.IsNullOrWhiteSpace(Description) ? L.DefaultPolicy : Description;
                if (!string.IsNullOrWhiteSpace(Description) && !string.Equals(Description, Id, StringComparison.OrdinalIgnoreCase))
                    return Description + " (" + Id + ")";
                return Id;
            }
        }

        public override string ToString() { return DisplayName; }
    }

    public class HostInfo
    {
        public string Mac { get; set; }
        public string Ip { get; set; }
        public string Name { get; set; }
        public string Policy { get; set; }
        public bool Active { get; set; }
        public bool Registered { get; set; }

        public string DisplayName
        {
            get
            {
                string label = !string.IsNullOrWhiteSpace(Name) ? Name : Mac;
                if (!string.IsNullOrWhiteSpace(Ip)) return label + " (" + Ip + ")";
                return label + " (" + Mac + ")";
            }
        }

        public override string ToString() { return DisplayName; }
    }

    public class KeeneticRciClient : IDisposable
    {
        private readonly string _baseUrl;
        private readonly string _login;
        private readonly string _password;
        private readonly string _accessToken;
        private readonly HttpClient _http;
        private readonly JavaScriptSerializer _json;
        private readonly SemaphoreSlim _authLock = new SemaphoreSlim(1, 1);

        static KeeneticRciClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.ServerCertificateValidationCallback = (sender, cert, chain, errors) =>
            {
                if (errors == System.Net.Security.SslPolicyErrors.None) return true;
                HttpWebRequest req = sender as HttpWebRequest;
                if (req != null && req.RequestUri != null)
                {
                    string host = (req.RequestUri.Host ?? "").ToLowerInvariant();
                    if (host.StartsWith("192.168.") || host.StartsWith("10.") || host.StartsWith("127.") ||
                        host.EndsWith(".local") || host == "localhost")
                        return true;
                }
                return false;
            };
        }

        public KeeneticRciClient(string baseUrl, string login, string password, string accessToken)
        {
            _baseUrl = (baseUrl ?? "").Trim().TrimEnd('/');
            _login = login ?? "";
            _password = password ?? "";
            _accessToken = (accessToken ?? "").Trim();
            var handler = new HttpClientHandler();
            handler.CookieContainer = new CookieContainer();
            handler.UseCookies = true;
            _http = new HttpClient(handler);
            _http.Timeout = TimeSpan.FromSeconds(8);
            if (!string.IsNullOrEmpty(_accessToken))
            {
                _http.DefaultRequestHeaders.TryAddWithoutValidation("X-NDMA-TKN", _accessToken);
            }
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = 8 * 1024 * 1024;
        }

        public void Dispose()
        {
            _http.Dispose();
            _authLock.Dispose();
        }

        private static string HexMd5(string input)
        {
            using (MD5 md5 = MD5.Create())
            {
                return ToLowerHex(md5.ComputeHash(Encoding.UTF8.GetBytes(input)));
            }
        }

        private static string HexSha256(string input)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return ToLowerHex(sha.ComputeHash(Encoding.UTF8.GetBytes(input)));
            }
        }

        private static string ToLowerHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        private static string GetHeaderValue(HttpResponseMessage resp, string name)
        {
            IEnumerable<string> values;
            if (resp.Headers.TryGetValues(name, out values))
            {
                foreach (string v in values) return v;
            }
            return "";
        }

        public async Task AuthenticateAsync()
        {
            await _authLock.WaitAsync();
            try
            {
                if (string.IsNullOrEmpty(_baseUrl)) throw new InvalidOperationException(L.T("Router URL is empty.", "URL роутера не задан."));
                if (!string.IsNullOrEmpty(_accessToken))
                {
                    HttpResponseMessage checkResp = await _http.GetAsync(_baseUrl + "/rci/show/version");
                    if (checkResp.StatusCode == HttpStatusCode.OK) return;
                    if (checkResp.StatusCode == HttpStatusCode.Unauthorized || checkResp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        string detail = GetHeaderValue(checkResp, "X-Detail");
                        string extra = _baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                                       _baseUrl.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) < 0
                            ? L.T(
                                "\n\nIMPORTANT: KeeneticOS / Netcraze allows X-NDMA-TKN only over HTTPS (e.g. https://192.168.1.1:8443) or plain HTTP on 127.0.0.1:79.",
                                "\n\nВАЖНО: KeeneticOS / Netcraze разрешает X-NDMA-TKN ТОЛЬКО по HTTPS (например, https://192.168.1.1:8443) или по HTTP на 127.0.0.1:79.")
                            : "";
                        if (!string.IsNullOrEmpty(detail)) extra = "\nX-Detail: " + detail + extra;
                        throw new InvalidOperationException(L.T(
                            "Access token (X-NDMA-TKN) rejected by router (HTTP " + (int)checkResp.StatusCode + ").",
                            "Токен доступа (X-NDMA-TKN) отклонён роутером (HTTP " + (int)checkResp.StatusCode + ").") + extra);
                    }
                    throw new InvalidOperationException(L.T(
                        "Token check failed (HTTP " + (int)checkResp.StatusCode + ").",
                        "Ошибка проверки токена (HTTP " + (int)checkResp.StatusCode + ")."));
                }

                HttpResponseMessage getResp = await _http.GetAsync(_baseUrl + "/auth");
                if (getResp.StatusCode == HttpStatusCode.OK) return;

                string realm = GetHeaderValue(getResp, "X-NDM-Realm");
                string challenge = GetHeaderValue(getResp, "X-NDM-Challenge");
                string wwwAuth = "";
                IEnumerable<string> authHeaders;
                if (getResp.Headers.TryGetValues("WWW-Authenticate", out authHeaders))
                {
                    wwwAuth = string.Join(" | ", authHeaders.ToArray());
                }
                if (string.IsNullOrEmpty(realm) || string.IsNullOrEmpty(challenge))
                {
                    throw new InvalidOperationException(L.T(
                        "Router did not return RCI auth headers (HTTP " + (int)getResp.StatusCode + ").",
                        "Роутер не вернул заголовки авторизации RCI (HTTP " + (int)getResp.StatusCode + ")."));
                }

                string md5 = HexMd5(_login + ":" + realm + ":" + _password);
                string hashed = HexSha256(challenge + md5);

                var payload = new Dictionary<string, string>();
                payload["login"] = _login;
                payload["password"] = hashed;
                string body = _json.Serialize(payload);
                HttpResponseMessage postResp = await _http.PostAsync(_baseUrl + "/auth", new StringContent(body, Encoding.UTF8, "application/json"));
                if (postResp.StatusCode != HttpStatusCode.OK)
                {
                    if (wwwAuth.IndexOf("x-ndw4-interactive", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new InvalidOperationException(L.T(
                            "Router (Netcraze / KeeneticOS 5.2+) requires an Access Token (X-NDMA-TKN) over HTTPS or x-ndw4-interactive (HTTP " + (int)postResp.StatusCode + ").",
                            "Роутер (Netcraze / KeeneticOS 5.2+) требует токен доступа (X-NDMA-TKN) по HTTPS или x-ndw4-interactive (HTTP " + (int)postResp.StatusCode + ")."));
                    }
                    throw new InvalidOperationException(L.T(
                        "Router authentication failed (HTTP " + (int)postResp.StatusCode + "). Check login and password.",
                        "Ошибка авторизации на роутере (HTTP " + (int)postResp.StatusCode + "). Проверьте логин и пароль."));
                }
            }
            finally
            {
                _authLock.Release();
            }
        }

        private async Task<string> GetJsonAsync(string path)
        {
            HttpResponseMessage resp = await _http.GetAsync(_baseUrl + path);
            if (resp.StatusCode == HttpStatusCode.Unauthorized && string.IsNullOrEmpty(_accessToken))
            {
                await AuthenticateAsync();
                resp = await _http.GetAsync(_baseUrl + path);
            }
            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("RCI GET " + path + " -> HTTP " + (int)resp.StatusCode);
            }
            return await resp.Content.ReadAsStringAsync();
        }

        private async Task<string> PostJsonAsync(string path, object payload)
        {
            string body = _json.Serialize(payload);
            HttpResponseMessage resp = await _http.PostAsync(_baseUrl + path, new StringContent(body, Encoding.UTF8, "application/json"));
            if (resp.StatusCode == HttpStatusCode.Unauthorized && string.IsNullOrEmpty(_accessToken))
            {
                await AuthenticateAsync();
                resp = await _http.PostAsync(_baseUrl + path, new StringContent(body, Encoding.UTF8, "application/json"));
            }
            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("RCI POST " + path + " -> HTTP " + (int)resp.StatusCode);
            }
            return await resp.Content.ReadAsStringAsync();
        }

        private static string ExtractPolicyString(object val)
        {
            if (val == null) return "";
            string s = val as string;
            if (s != null) return s.Trim();
            Dictionary<string, object> dict = val as Dictionary<string, object>;
            if (dict != null)
            {
                if (dict.ContainsKey("no")) return "";
                if (dict.ContainsKey("id") && dict["id"] != null) return dict["id"].ToString().Trim();
                if (dict.ContainsKey("policy") && dict["policy"] != null) return dict["policy"].ToString().Trim();
            }
            return "";
        }

        private static string GetString(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return d[key].ToString().Trim();
        }

        private static bool GetBool(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return false;
            bool b;
            if (d[key] is bool) return (bool)d[key];
            if (bool.TryParse(d[key].ToString(), out b)) return b;
            return false;
        }

        public async Task<List<PolicyInfo>> GetPoliciesAsync()
        {
            string raw = await GetJsonAsync("/rci/show/ip/policy");
            var list = new List<PolicyInfo>();
            var dict = _json.Deserialize<Dictionary<string, object>>(raw);
            if (dict == null) return list;

            foreach (KeyValuePair<string, object> kv in dict)
            {
                string id = kv.Key;
                if (string.IsNullOrWhiteSpace(id) || id.Equals("status", StringComparison.OrdinalIgnoreCase)) continue;
                string desc = "";
                Dictionary<string, object> pdict = kv.Value as Dictionary<string, object>;
                if (pdict != null) desc = GetString(pdict, "description");
                list.Add(new PolicyInfo { Id = id, Description = desc });
            }
            list.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public async Task<List<HostInfo>> GetHostsAsync()
        {
            string raw = await GetJsonAsync("/rci/show/ip/hotspot");
            var map = new Dictionary<string, HostInfo>();
            var root = _json.Deserialize<Dictionary<string, object>>(raw);
            if (root != null && root.ContainsKey("host"))
            {
                System.Collections.ArrayList arr = root["host"] as System.Collections.ArrayList;
                if (arr != null)
                {
                    foreach (object item in arr)
                    {
                        Dictionary<string, object> h = item as Dictionary<string, object>;
                        if (h == null) continue;
                        string mac = NetworkHelper.NormalizeMac(GetString(h, "mac"));
                        if (string.IsNullOrEmpty(mac)) continue;
                        string name = GetString(h, "name");
                        if (string.IsNullOrEmpty(name)) name = GetString(h, "hostname");
                        map[mac] = new HostInfo
                        {
                            Mac = mac,
                            Ip = GetString(h, "ip"),
                            Name = name,
                            Policy = ExtractPolicyString(h.ContainsKey("policy") ? h["policy"] : null),
                            Active = GetBool(h, "active"),
                            Registered = GetBool(h, "registered")
                        };
                    }
                }
            }

            try
            {
                string cfgRaw = await GetJsonAsync("/rci/ip/hotspot/host");
                object parsed = _json.DeserializeObject(cfgRaw);
                object[] items = parsed as object[];
                if (items != null)
                {
                    foreach (object item in items)
                    {
                        Dictionary<string, object> h = item as Dictionary<string, object>;
                        if (h == null) continue;
                        string mac = NetworkHelper.NormalizeMac(GetString(h, "mac"));
                        if (string.IsNullOrEmpty(mac)) continue;
                        string policy = ExtractPolicyString(h.ContainsKey("policy") ? h["policy"] : null);
                        HostInfo existing;
                        if (map.TryGetValue(mac, out existing))
                        {
                            existing.Policy = policy;
                            if (string.IsNullOrEmpty(existing.Name)) existing.Name = GetString(h, "name");
                        }
                        else
                        {
                            map[mac] = new HostInfo
                            {
                                Mac = mac,
                                Name = GetString(h, "name"),
                                Policy = policy,
                                Registered = true
                            };
                        }
                    }
                }
            }
            catch
            {
            }

            List<HostInfo> list = map.Values.ToList();
            list.Sort((a, b) =>
            {
                if (a.Active != b.Active) return a.Active ? -1 : 1;
                if (a.Registered != b.Registered) return a.Registered ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public async Task<string> SetHostPolicyAsync(string mac, string policyIdOrEmpty, bool saveConfig)
        {
            string normMac = NetworkHelper.NormalizeMac(mac);
            if (string.IsNullOrEmpty(normMac)) throw new InvalidOperationException(L.T("Device MAC address is empty.", "MAC-адрес устройства не задан."));

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["mac"] = normMac;
            body["permit"] = true;
            if (string.IsNullOrWhiteSpace(policyIdOrEmpty))
            {
                Dictionary<string, object> noObj = new Dictionary<string, object>();
                noObj["no"] = true;
                body["policy"] = noObj;
            }
            else
            {
                body["policy"] = policyIdOrEmpty.Trim();
            }

            string respText = await PostJsonAsync("/rci/ip/hotspot/host", body);
            CheckRciStatus(respText);

            if (saveConfig)
            {
                await SaveConfigurationAsync();
            }

            List<HostInfo> hosts = await GetHostsAsync();
            foreach (HostInfo h in hosts)
            {
                if (string.Equals(h.Mac, normMac, StringComparison.OrdinalIgnoreCase))
                    return h.Policy ?? "";
            }
            return policyIdOrEmpty ?? "";
        }

        public async Task SaveConfigurationAsync()
        {
            string resp = await PostJsonAsync("/rci/system/configuration/save", new Dictionary<string, object>());
            CheckRciStatus(resp);
        }

        public async Task<List<WanInfo>> GetWanInterfacesAsync()
        {
            var list = new List<WanInfo>();
            string raw = await GetJsonAsync("/rci/show/interface");
            Dictionary<string, object> dict = _json.Deserialize<Dictionary<string, object>>(raw);
            if (dict == null) return list;

            foreach (KeyValuePair<string, object> kv in dict)
            {
                string id = kv.Key;
                if (string.IsNullOrWhiteSpace(id) || id.Equals("status", StringComparison.OrdinalIgnoreCase)) continue;
                Dictionary<string, object> d = kv.Value as Dictionary<string, object>;
                if (d == null) continue;

                string type = GetString(d, "type");
                bool isGlobal = GetBool(d, "global");
                bool isDefaultGw = GetBool(d, "defaultgw");
                string desc = GetString(d, "description");
                string ip = GetString(d, "address");
                bool connected = string.Equals(GetString(d, "connected"), "yes", StringComparison.OrdinalIgnoreCase) || GetBool(d, "connected");
                bool link = string.Equals(GetString(d, "link"), "up", StringComparison.OrdinalIgnoreCase) || GetBool(d, "link");

                bool isWanType =
                    type.IndexOf("PPPoE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("PPTP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("L2TP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("Wireguard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("OpenVPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("Usb", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("Vpn", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!isGlobal && !isDefaultGw && !isWanType) continue;
                bool hasProviderIdentity = isGlobal || isDefaultGw || !string.IsNullOrWhiteSpace(desc);
                if (string.IsNullOrEmpty(ip) && !connected && !hasProviderIdentity) continue;

                list.Add(new WanInfo
                {
                    Id = id,
                    Description = desc,
                    Type = type,
                    Ip = ip,
                    Connected = connected,
                    Link = link,
                    IsDefaultGw = isDefaultGw
                });
            }

            list.Sort((a, b) =>
            {
                if (a.IsDefaultGw != b.IsDefaultGw) return a.IsDefaultGw ? -1 : 1;
                if (a.Connected != b.Connected) return a.Connected ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private void CheckRciStatus(string respText)
        {
            if (string.IsNullOrWhiteSpace(respText)) return;
            try
            {
                Dictionary<string, object> d = _json.Deserialize<Dictionary<string, object>>(respText);
                if (d != null && d.ContainsKey("status"))
                {
                    System.Collections.ArrayList statuses = d["status"] as System.Collections.ArrayList;
                    if (statuses != null)
                    {
                        foreach (object item in statuses)
                        {
                            Dictionary<string, object> st = item as Dictionary<string, object>;
                            if (st != null && string.Equals(GetString(st, "status"), "error", StringComparison.OrdinalIgnoreCase))
                            {
                                throw new InvalidOperationException("RCI error: " + GetString(st, "message"));
                            }
                        }
                    }
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch
            {
            }
        }
    }

    public static class IconFactory
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon LoadAppIcon()
        {
            try
            {
                Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ico != null) return ico;
            }
            catch
            {
            }
            return CreateStatusIcon(Color.FromArgb(79, 70, 229), Color.FromArgb(16, 185, 129), "N");
        }

        public static Icon CreateStatusIcon(Color topColor, Color bottomColor, string letter)
        {
            using (Bitmap bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                Rectangle rect = new Rectangle(2, 2, 27, 27);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 8))
                using (LinearGradientBrush bg = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.ForwardDiagonal))
                using (Pen border = new Pen(Color.FromArgb(90, 255, 255, 255), 1.4f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                }

                using (Font f = new Font("Segoe UI", 14.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                using (Brush tb = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(letter, f, shadow, new RectangleF(1.5f, 3f, 29f, 28f), sf);
                    g.DrawString(letter, f, tb, new RectangleF(1.5f, 2f, 29f, 28f), sf);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }

    public static class StartupHelper
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "NetcrazeProfiles";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (rk == null) return false;
                    object v = rk.GetValue(ValueName);
                    return v != null && v.ToString().IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetEnabled(bool enable)
        {
            using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (rk == null) return;
                if (enable)
                    rk.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                else
                    rk.DeleteValue(ValueName, false);
            }
        }
    }

    public class SettingsForm : Form
    {
        private TextBox _txtUrl;
        private TextBox _txtToken;
        private TextBox _txtLogin;
        private TextBox _txtPassword;
        private ModernSelect _cmbPolicy;
        private ModernSelect _cmbDevice;
        private ModernSelect _cmbLang;
        private ModernButton _btnLoad;
        private Label _lblLoadStatus;
        private CheckBox _chkAuto;
        private CheckBox _chkSaveRouter;
        private CheckBox _chkNotify;
        private CheckBox _chkCheckUpdates;
        private CheckBox _chkCycleAll;
        private TextBox _txtProcesses;
        private TextBox _txtHotkey;
        private ModernButton _btnClearHotkey;
        private ModernButton _btnRules;
        private ModernButton _btnStyles;
        private ModernNumberBox _numPoll;
        private ModernButton _btnOk;
        private ModernButton _btnCancel;

        private readonly AppConfig _cfg;
        private readonly ThemePalette _palette;
        private readonly bool _skipAutoLoad;
        private List<PolicyInfo> _policies = new List<PolicyInfo>();
        private List<HostInfo> _hosts = new List<HostInfo>();
        private List<AutoRule> _rules = new List<AutoRule>();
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
            if (cfg.AutoRules != null)
            {
                foreach (AutoRule r in cfg.AutoRules)
                {
                    if (r != null) _rules.Add(new AutoRule { Processes = r.Processes ?? "", PolicyId = r.PolicyId ?? "", Enabled = r.Enabled });
                }
            }
            if (cfg.PolicyStyles != null)
            {
                foreach (PolicyStyle st in cfg.PolicyStyles)
                {
                    if (st != null) _styles.Add(new PolicyStyle { PolicyId = st.PolicyId ?? "", Badge = st.Badge ?? "", ColorHex = st.ColorHex ?? "" });
                }
            }

            Text = L.SettingsTitle;
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9.25f);
            BackColor = _palette.Back;
            ForeColor = _palette.Text;

            BuildUi();
            LoadFromConfig();
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_skipAutoLoad) return;
            bool hasAuth = !string.IsNullOrWhiteSpace(_txtToken.Text) ||
                           (!string.IsNullOrWhiteSpace(_txtLogin.Text) && !string.IsNullOrEmpty(_txtPassword.Text));
            if (hasAuth && !string.IsNullOrWhiteSpace(_txtUrl.Text) && (_policies.Count == 0 || _hosts.Count == 0))
            {
                await LoadFromRouterAsync(false);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(Handle, _palette.IsDark);
        }

        private ModernFieldHost WrapTextBox(TextBox tb, int left, int top, int width, int height)
        {
            tb.BorderStyle = BorderStyle.None;
            return new ModernFieldHost(_palette, tb, left, top, width, height, new Padding(9, 6, 9, 5));
        }

        private Panel MakeSeparator(int x, int y, int width)
        {
            return new Panel { Left = x, Top = y, Width = width, Height = 1, BackColor = _palette.Separator };
        }

        private void BuildUi()
        {
            const int padX = 20;
            const int labelW = 158;
            const int inputX = padX + labelW + 10;
            const int inputW = 372;
            const int fullW = (inputX + inputW) - padX;
            const int formW = fullW + padX * 2;
            const int rowH = 30;
            const int rowStep = 37;

            int y = 16;

            // --- Connection section ---
            Controls.Add(MakeLabel(L.RouterUrl, padX, y + 5, labelW));
            _txtUrl = new TextBox();
            Controls.Add(WrapTextBox(_txtUrl, inputX, y, inputW, rowH));
            y += rowStep;

            Controls.Add(MakeLabel(L.TokenLabel, padX, y + 5, labelW));
            _txtToken = new TextBox { UseSystemPasswordChar = true };
            Controls.Add(WrapTextBox(_txtToken, inputX, y, inputW, rowH));
            y += rowStep;

            // Login + Password side-by-side for a compact window that fits all screens
            const int loginW = 140;
            const int passLabelW = 70;
            const int passGap = 12;
            const int passInputX = inputX + loginW + passGap + passLabelW;
            const int passInputW = inputW - loginW - passGap - passLabelW;

            Controls.Add(MakeLabel(L.OrLogin, padX, y + 5, labelW));
            _txtLogin = new TextBox();
            Controls.Add(WrapTextBox(_txtLogin, inputX, y, loginW, rowH));

            Label lblPass = new Label
            {
                Text = L.PasswordShort,
                Left = inputX + loginW + passGap,
                Top = y + 5,
                Width = passLabelW,
                Height = 20,
                ForeColor = _palette.Text,
                TextAlign = ContentAlignment.TopRight
            };
            lblPass.Width = passLabelW - 6;
            Controls.Add(lblPass);

            _txtPassword = new TextBox { UseSystemPasswordChar = true };
            Controls.Add(WrapTextBox(_txtPassword, passInputX, y, passInputW, rowH));
            y += rowStep + 2;

            _btnLoad = new ModernButton(_palette, false)
            {
                Text = L.LoadFromRouter,
                Left = inputX,
                Top = y,
                Width = 176,
                Height = 30
            };
            _btnLoad.Click += async (s, e) => await LoadFromRouterAsync(true);
            Controls.Add(_btnLoad);

            _lblLoadStatus = new Label
            {
                Left = inputX + 188,
                Top = y + 6,
                Width = inputW - 188,
                Height = 20,
                ForeColor = _palette.MutedText
            };
            Controls.Add(_lblLoadStatus);
            y += 42;

            Controls.Add(MakeSeparator(padX, y, fullW));
            y += 14;

            // --- Policy, device & language ---
            Controls.Add(MakeLabel(L.PrimaryPolicy, padX, y + 6, labelW));
            _cmbPolicy = new ModernSelect(_palette, true) { Left = inputX, Top = y, Width = inputW, Height = rowH, MinDropDownWidth = inputW };
            Controls.Add(_cmbPolicy);
            y += rowStep;

            Controls.Add(MakeLabel(L.PrimaryDevice, padX, y + 6, labelW));
            _cmbDevice = new ModernSelect(_palette, true) { Left = inputX, Top = y, Width = inputW, Height = rowH, MinDropDownWidth = Math.Max(inputW, 420) };
            Controls.Add(_cmbDevice);
            y += rowStep;

            Controls.Add(MakeLabel(L.LanguageLabel, padX, y + 6, labelW));
            _cmbLang = new ModernSelect(_palette, false) { Left = inputX, Top = y, Width = inputW, Height = rowH, MinDropDownWidth = inputW };
            _cmbLang.Items.Add("English");
            _cmbLang.Items.Add("Русский");
            _cmbLang.Items.Add("Auto (Windows)");
            Controls.Add(_cmbLang);
            y += rowStep + 4;

            Controls.Add(MakeSeparator(padX, y, fullW));
            y += 14;

            // --- Automation & options ---
            _chkAuto = new CheckBox
            {
                Text = L.AutoSwitchCheck,
                Left = padX,
                Top = y,
                Width = fullW,
                Height = 22,
                ForeColor = _palette.Text
            };
            Controls.Add(_chkAuto);
            y += 28;

            Controls.Add(MakeLabel(L.ProcessesLabel, padX, y + 6, labelW));
            _txtProcesses = new TextBox { Multiline = true };
            Controls.Add(WrapTextBox(_txtProcesses, inputX, y, inputW, 46));
            y += 54;

            // Poll interval + Global hotkey side-by-side
            Controls.Add(MakeLabel(L.PollLabel, padX, y + 6, labelW));
            _numPoll = new ModernNumberBox(_palette) { Left = inputX, Top = y, Width = 96, Height = rowH, Minimum = 2, Maximum = 60, Value = 5 };
            Controls.Add(_numPoll);

            Label lblHk = new Label
            {
                Text = L.T("Hotkey:", "Хоткей:"),
                Left = inputX + 106,
                Top = y + 6,
                Width = 60,
                Height = 20,
                ForeColor = _palette.Text,
                TextAlign = ContentAlignment.TopRight
            };
            Controls.Add(lblHk);

            _txtHotkey = new TextBox { ReadOnly = true, Cursor = Cursors.Hand };
            _txtHotkey.KeyDown += OnHotkeyKeyDown;
            Controls.Add(WrapTextBox(_txtHotkey, inputX + 172, y, inputW - 208, rowH));

            _btnClearHotkey = new ModernButton(_palette, false)
            {
                Text = "×",
                Left = inputX + inputW - 30,
                Top = y,
                Width = 30,
                Height = rowH,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
            };
            _btnClearHotkey.Click += (s, e) => { _txtHotkey.Text = ""; };
            Controls.Add(_btnClearHotkey);
            y += rowStep;

            // Advanced editors row + cycle-all hotkey option
            _btnRules = new ModernButton(_palette, false)
            {
                Text = GetRulesBtnText(),
                Left = padX,
                Top = y,
                Width = 172,
                Height = 29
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
            Controls.Add(_btnRules);

            _btnStyles = new ModernButton(_palette, false)
            {
                Text = L.T("Icons & Colors...", "Иконки и цвета..."),
                Left = padX + 182,
                Top = y,
                Width = 162,
                Height = 29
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
            Controls.Add(_btnStyles);

            _chkCycleAll = new CheckBox
            {
                Text = L.T("Hotkey cycles all", "Хоткей по кругу"),
                Left = padX + 358,
                Top = y + 4,
                Width = fullW - 358,
                Height = 22,
                ForeColor = _palette.Text
            };
            Controls.Add(_chkCycleAll);
            y += 38;

            _chkSaveRouter = new CheckBox
            {
                Text = L.SaveRouterCheck,
                Left = padX,
                Top = y,
                Width = fullW,
                Height = 22,
                ForeColor = _palette.Text
            };
            Controls.Add(_chkSaveRouter);
            y += 24;

            _chkNotify = new CheckBox
            {
                Text = L.NotifyCheck,
                Left = padX,
                Top = y,
                Width = 322,
                Height = 22,
                ForeColor = _palette.Text
            };
            Controls.Add(_chkNotify);

            _chkCheckUpdates = new CheckBox
            {
                Text = L.T("Check for updates daily", "Проверять обновления"),
                Left = padX + 332,
                Top = y,
                Width = fullW - 332,
                Height = 22,
                ForeColor = _palette.Text
            };
            Controls.Add(_chkCheckUpdates);
            y += 28;

            Font noteFont = new Font("Segoe UI", 8.25f);
            int noteHeight = TextRenderer.MeasureText(
                L.SecurityNote,
                noteFont,
                new Size(fullW, 200),
                TextFormatFlags.WordBreak).Height + 4;
            Label note = new Label
            {
                Text = L.SecurityNote,
                Left = padX,
                Top = y,
                Width = fullW,
                Height = noteHeight,
                ForeColor = _palette.MutedText,
                Font = noteFont
            };
            Controls.Add(note);
            y += noteHeight + 12;

            // --- Footer action bar ---
            Panel footer = new Panel
            {
                Left = 0,
                Top = y,
                Width = formW,
                Height = 56,
                BackColor = _palette.Surface
            };
            footer.Controls.Add(new Panel { Left = 0, Top = 0, Width = formW, Height = 1, BackColor = _palette.Separator });

            _btnCancel = new ModernButton(_palette, false)
            {
                Text = L.Cancel,
                Left = formW - padX - 96,
                Top = 12,
                Width = 96,
                Height = 32,
                DialogResult = DialogResult.Cancel
            };

            _btnOk = new ModernButton(_palette, true)
            {
                Text = L.Save,
                Left = _btnCancel.Left - 10 - 104,
                Top = 12,
                Width = 104,
                Height = 32,
                DialogResult = DialogResult.None
            };
            _btnOk.Click += OnSaveClick;

            footer.Controls.Add(_btnOk);
            footer.Controls.Add(_btnCancel);
            Controls.Add(footer);

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;

            // Compute exact client size after laying out all controls so nothing ever clips
            ClientSize = new Size(formW, footer.Bottom);
        }

        private Label MakeLabel(string text, int x, int y, int width)
        {
            return new Label { Text = text, Left = x, Top = y, Width = width, Height = 20, ForeColor = _palette.Text };
        }

        private void PopulateSelectors()
        {
            string desiredPolicy = _cfg.TargetPolicy ?? "";
            bool hasSavedPolicy = !string.IsNullOrWhiteSpace(desiredPolicy);

            _cmbPolicy.Items.Clear();
            // Always include the built-in Default policy first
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

            if (selPol >= 0) _cmbPolicy.SelectedIndex = selPol;
            else _cmbPolicy.SelectedIndex = 0;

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

            if (selHost >= 0)
            {
                _cmbDevice.SelectedIndex = selHost;
            }
            else if (!string.IsNullOrEmpty(desiredMac))
            {
                _cmbDevice.Text = desiredMac;
            }
        }

        private string GetRulesBtnText()
        {
            return L.T("Auto-rules (" + _rules.Count + ")...", "Автоправила (" + _rules.Count + ")...");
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

        private void LoadFromConfig()
        {
            _txtUrl.Text = _cfg.RouterUrl;
            _txtToken.Text = _cfg.GetAccessToken();
            _txtLogin.Text = _cfg.Login;
            _txtPassword.Text = _cfg.GetPassword();

            PopulateSelectors();

            if (_policies.Count > 0 || _hosts.Count > 0)
            {
                _lblLoadStatus.ForeColor = _palette.MutedText;
                _lblLoadStatus.Text = (_policies.Count + 1) + " / " + _hosts.Count;
            }

            string lang = (_cfg.Language ?? "en").ToLowerInvariant();
            if (lang == "ru") _cmbLang.SelectedIndex = 1;
            else if (lang == "auto") _cmbLang.SelectedIndex = 2;
            else _cmbLang.SelectedIndex = 0;

            _chkAuto.Checked = _cfg.AutoSwitchEnabled;
            _chkSaveRouter.Checked = _cfg.SaveConfigOnRouter;
            _chkNotify.Checked = _cfg.NotifyOnSwitch;
            _chkCheckUpdates.Checked = _cfg.CheckUpdates;
            _chkCycleAll.Checked = _cfg.HotkeyCycleAll;
            _txtHotkey.Text = _cfg.Hotkey ?? "";
            _txtProcesses.Text = _cfg.WatchedProcesses;
            _numPoll.Value = Math.Max(2, Math.Min(60, _cfg.PollIntervalSec));
            _btnRules.Text = GetRulesBtnText();
        }

        private async Task LoadFromRouterAsync(bool showErrorDialog)
        {
            _btnLoad.Enabled = false;
            _lblLoadStatus.ForeColor = _palette.MutedText;
            _lblLoadStatus.Text = L.Loading;
            try
            {
                using (KeeneticRciClient client = new KeeneticRciClient(_txtUrl.Text.Trim(), _txtLogin.Text.Trim(), _txtPassword.Text, _txtToken.Text))
                {
                    await client.AuthenticateAsync();
                    _policies = await client.GetPoliciesAsync();
                    _hosts = await client.GetHostsAsync();

                    PopulateSelectors();

                    _lblLoadStatus.ForeColor = Color.FromArgb(16, 185, 129);
                    _lblLoadStatus.Text = "OK: " + (_policies.Count + 1) + " / " + _hosts.Count;
                }
            }
            catch (Exception ex)
            {
                _lblLoadStatus.ForeColor = Color.FromArgb(239, 68, 68);
                _lblLoadStatus.Text = L.Error;
                if (showErrorDialog)
                {
                    MessageBox.Show(ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _btnLoad.Enabled = true;
            }
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            _cfg.RouterUrl = _txtUrl.Text.Trim().TrimEnd('/');
            _cfg.SetAccessToken(_txtToken.Text);
            _cfg.Login = _txtLogin.Text.Trim();
            _cfg.SetPassword(_txtPassword.Text);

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
            _cfg.Hotkey = _txtHotkey.Text.Trim();
            _cfg.WatchedProcesses = _txtProcesses.Text.Trim();
            _cfg.PollIntervalSec = (int)_numPoll.Value;
            _cfg.AutoRules = _rules;
            _cfg.PolicyStyles = _styles;

            ConfigStore.Save(_cfg);
            EventLog.Add(LogLevel.Info, L.T("Settings saved.", "Настройки сохранены."));
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class TrayAppContext : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _miHeader;
        private readonly ToolStripMenuItem _miWanInfo;
        private readonly ToolStripMenuItem _miToggle;
        private readonly ToolStripMenuItem _miPolicies;
        private readonly ToolStripMenuItem _miPinnedHeader;
        private readonly ToolStripMenuItem _miDevices;
        private readonly ToolStripMenuItem _miAuto;
        private readonly ToolStripMenuItem _miPauseAuto;
        private readonly ToolStripMenuItem _miPause30;
        private readonly ToolStripMenuItem _miPause60;
        private readonly ToolStripMenuItem _miResumeAuto;
        private readonly ToolStripMenuItem _miRouterActions;
        private readonly ToolStripMenuItem _miOpenRouter;
        private readonly ToolStripMenuItem _miCopyIp;
        private readonly ToolStripMenuItem _miSaveRouterNow;
        private readonly ToolStripMenuItem _miSaveRouter;
        private readonly ToolStripMenuItem _miStartup;
        private readonly ToolStripMenuItem _miLanguage;
        private readonly ToolStripMenuItem _miLangEn;
        private readonly ToolStripMenuItem _miLangRu;
        private readonly ToolStripMenuItem _miLangAuto;
        private readonly ToolStripMenuItem _miLog;
        private readonly ToolStripMenuItem _miCheckUpdate;
        private readonly ToolStripMenuItem _miRefresh;
        private readonly ToolStripMenuItem _miSettings;
        private readonly ToolStripMenuItem _miExit;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly HotkeyWindow _hotkey;

        private readonly Icon _iconAuto;
        private readonly Icon _iconUnknown;

        private AppConfig _cfg;
        private KeeneticRciClient _client;
        private List<PolicyInfo> _cachedPolicies = new List<PolicyInfo>();
        private List<HostInfo> _cachedHosts = new List<HostInfo>();
        private List<WanInfo> _cachedWans = new List<WanInfo>();
        private List<ToolStripMenuItem> _pinnedMenuItems = new List<ToolStripMenuItem>();
        private List<ToolStripMenuItem> _wanMenuItems = new List<ToolStripMenuItem>();
        private string _currentPolicy = "";
        private string _lastWanIp = "";
        private bool _statusOk = false;
        private bool _busy = false;
        private bool _authPaused = false;
        private bool _autoSwitched = false;
        private string _lastMatchedProc = "";
        private string _lastAutoPolicy = "";
        private string _preAutoPolicy = "";
        private DateTime _autoPauseUntilUtc = DateTime.MinValue;
        private DateTime _lastRouterRefresh = DateTime.MinValue;
        private DateTime _lastUpdateCheckAttempt = DateTime.MinValue;
        private FlyoutForm _flyout;
        private EventLogForm _logForm;
        private DateTime _lastFlyoutClosedUtc = DateTime.MinValue;

        public TrayAppContext()
        {
            _cfg = ConfigStore.Load();
            L.SetLanguage(_cfg.Language);
            RebuildClient();

            _iconAuto = IconFactory.CreateStatusIcon(Color.FromArgb(245, 158, 11), Color.FromArgb(217, 119, 6), "P");
            _iconUnknown = IconFactory.CreateStatusIcon(Color.FromArgb(100, 116, 139), Color.FromArgb(71, 85, 105), "?");

            _hotkey = new HotkeyWindow();
            _hotkey.Pressed += async () => await OnHotkeyPressedAsync();
            RegisterConfiguredHotkey(false);

            _menu = new ContextMenuStrip();
            _menu.Font = new Font("Segoe UI", 9.25f);
            _menu.Padding = new Padding(2, 4, 2, 4);
            _menu.Opening += (s, e) =>
            {
                ApplyMenuTheme();
                RebuildPinnedItems();
                UpdatePauseMenuState();
                UpdateWanMenuLine();
            };

            _miHeader = new ToolStripMenuItem("") { Enabled = false };
            _miHeader.Font = new Font(_menu.Font, FontStyle.Bold);

            _miWanInfo = new ToolStripMenuItem("") { Enabled = false, Visible = false };
            _miWanInfo.Font = new Font("Segoe UI", 8.5f);

            _miToggle = new ToolStripMenuItem("");
            _miToggle.Click += async (s, e) => await ManualToggleTargetAsync();

            _miPolicies = new ToolStripMenuItem("");
            _miPolicies.DropDownOpening += (s, e) =>
            {
                ApplySubmenuTheme(_miPolicies);
                PopulateTargetPoliciesMenu();
            };

            _miPinnedHeader = new ToolStripMenuItem("") { Enabled = false, Visible = false };
            _miPinnedHeader.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);

            _miDevices = new ToolStripMenuItem("");
            _miDevices.DropDownOpening += (s, e) =>
            {
                ApplySubmenuTheme(_miDevices);
                PopulateDevicesMenu();
            };

            _miAuto = new ToolStripMenuItem("") { CheckOnClick = false, Checked = _cfg.AutoSwitchEnabled };
            _miAuto.Click += (s, e) => ToggleAutoEnabled();

            _miPauseAuto = new ToolStripMenuItem("");
            _miPause30 = new ToolStripMenuItem("");
            _miPause30.Click += (s, e) => SetAutoPauseMinutes(30);
            _miPause60 = new ToolStripMenuItem("");
            _miPause60.Click += (s, e) => SetAutoPauseMinutes(60);
            _miResumeAuto = new ToolStripMenuItem("");
            _miResumeAuto.Click += (s, e) => SetAutoPauseMinutes(0);
            _miPauseAuto.DropDownItems.Add(_miPause30);
            _miPauseAuto.DropDownItems.Add(_miPause60);
            _miPauseAuto.DropDownItems.Add(_miResumeAuto);
            _miPauseAuto.DropDownOpening += (s, e) =>
            {
                ApplySubmenuTheme(_miPauseAuto);
                UpdatePauseMenuState();
            };

            _miRouterActions = new ToolStripMenuItem("");
            _miOpenRouter = new ToolStripMenuItem("");
            _miOpenRouter.Click += (s, e) => OpenRouterWebUi();
            _miCopyIp = new ToolStripMenuItem("");
            _miCopyIp.Click += (s, e) => CopyActiveWanIp();
            _miSaveRouterNow = new ToolStripMenuItem("");
            _miSaveRouterNow.Click += async (s, e) => await SaveRouterConfigNowAsync();
            _miRouterActions.DropDownItems.Add(_miOpenRouter);
            _miRouterActions.DropDownItems.Add(_miCopyIp);
            _miRouterActions.DropDownItems.Add(_miSaveRouterNow);
            _miRouterActions.DropDownOpening += (s, e) =>
            {
                ApplySubmenuTheme(_miRouterActions);
                _miCopyIp.Enabled = !string.IsNullOrEmpty(GetActiveWanIp());
            };

            _miSaveRouter = new ToolStripMenuItem("") { CheckOnClick = false, Checked = _cfg.SaveConfigOnRouter };
            _miSaveRouter.Click += (s, e) =>
            {
                _cfg.SaveConfigOnRouter = !_cfg.SaveConfigOnRouter;
                _miSaveRouter.Checked = _cfg.SaveConfigOnRouter;
                ConfigStore.Save(_cfg);
            };

            _miStartup = new ToolStripMenuItem("") { CheckOnClick = false, Checked = StartupHelper.IsEnabled() };
            _miStartup.Click += (s, e) =>
            {
                bool next = !StartupHelper.IsEnabled();
                StartupHelper.SetEnabled(next);
                _miStartup.Checked = next;
            };

            _miLanguage = new ToolStripMenuItem("");
            _miLangEn = new ToolStripMenuItem("English");
            _miLangEn.Click += (s, e) => SwitchLanguage("en");
            _miLangRu = new ToolStripMenuItem("Русский");
            _miLangRu.Click += (s, e) => SwitchLanguage("ru");
            _miLangAuto = new ToolStripMenuItem("Auto (Windows)");
            _miLangAuto.Click += (s, e) => SwitchLanguage("auto");
            _miLanguage.DropDownItems.Add(_miLangEn);
            _miLanguage.DropDownItems.Add(_miLangRu);
            _miLanguage.DropDownItems.Add(_miLangAuto);
            _miLanguage.DropDownOpening += (s, e) =>
            {
                ApplySubmenuTheme(_miLanguage);
                UpdateLanguageChecks();
            };

            _miLog = new ToolStripMenuItem("");
            _miLog.Click += (s, e) => OpenEventLog();

            _miCheckUpdate = new ToolStripMenuItem("");
            _miCheckUpdate.Click += async (s, e) => await CheckUpdatesAsync(true);

            _miRefresh = new ToolStripMenuItem("");
            _miRefresh.Click += async (s, e) => await RefreshStatusAsync(true);

            _miSettings = new ToolStripMenuItem("");
            _miSettings.Click += async (s, e) => await OpenSettingsAsync();

            _miExit = new ToolStripMenuItem("");
            _miExit.Click += (s, e) => ExitThread();

            _menu.Items.Add(_miHeader);
            _menu.Items.Add(_miWanInfo);
            _menu.Items.Add(_miToggle);
            _menu.Items.Add(_miPolicies);
            _menu.Items.Add(_miPinnedHeader);
            _menu.Items.Add(_miDevices);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_miAuto);
            _menu.Items.Add(_miPauseAuto);
            _menu.Items.Add(_miRouterActions);
            _menu.Items.Add(_miSaveRouter);
            _menu.Items.Add(_miStartup);
            _menu.Items.Add(_miLanguage);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_miLog);
            _menu.Items.Add(_miCheckUpdate);
            _menu.Items.Add(_miRefresh);
            _menu.Items.Add(_miSettings);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_miExit);

            ApplyMenuTheme();
            ApplyLocalization();

            _tray = new NotifyIcon();
            _tray.Icon = _iconUnknown;
            _tray.Text = "Netcraze Profiles";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = true;
            _tray.MouseClick += OnTrayMouseClick;

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = Math.Max(2, _cfg.PollIntervalSec) * 1000;
            _timer.Tick += async (s, e) => await OnTickAsync();
            _timer.Start();

            EventLog.Add(LogLevel.Info, L.T("Netcraze Profiles started (v1.2.0).", "Netcraze Profiles запущено (v1.2.0)."));

            if (!IsConfigured())
            {
                UpdateTrayVisuals();
                System.Windows.Forms.Timer init = new System.Windows.Forms.Timer { Interval = 250 };
                init.Tick += async (s, e) =>
                {
                    init.Stop();
                    init.Dispose();
                    await OpenSettingsAsync();
                };
                init.Start();
            }
            else
            {
                Task unused = RefreshStatusAsync(false);
            }
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_flyout != null && !_flyout.IsDisposed)
            {
                _flyout.Close();
                return;
            }
            if ((DateTime.UtcNow - _lastFlyoutClosedUtc).TotalMilliseconds < 220) return;
            ShowFlyout();
        }

        private void ShowFlyout()
        {
            _flyout = new FlyoutForm(
                _cfg,
                _cachedPolicies,
                _currentPolicy,
                _cachedWans,
                _statusOk,
                _authPaused,
                _autoSwitched,
                _lastMatchedProc,
                _autoPauseUntilUtc,
                async (polId, label) =>
                {
                    if (_busy) return;
                    _autoSwitched = false;
                    await SetTargetPolicyInternalAsync(polId, L.SwitchedToPrefix + label);
                },
                ToggleAutoEnabled,
                SetAutoPauseMinutes,
                OpenRouterWebUi,
                OpenEventLog,
                async () => await RefreshStatusAsync(true),
                async () => await OpenSettingsAsync());
            _flyout.FormClosed += (s, e) =>
            {
                _lastFlyoutClosedUtc = DateTime.UtcNow;
                _flyout = null;
            };
            _flyout.Show();
            _flyout.Activate();
        }

        private void RegisterConfiguredHotkey(bool logWarning)
        {
            bool ok = _hotkey.Register(_cfg.Hotkey);
            if (!ok && logWarning && !string.IsNullOrWhiteSpace(_cfg.Hotkey))
            {
                EventLog.Add(LogLevel.Warning, L.T("Could not register hotkey: ", "Не удалось зарегистрировать хоткей: ") + _cfg.Hotkey);
                ShowTip("Netcraze Profiles", L.T("Hotkey is busy: ", "Хоткей занят другой программой: ") + _cfg.Hotkey, ToolTipIcon.Warning);
            }
            else if (ok && !string.IsNullOrWhiteSpace(_cfg.Hotkey))
            {
                EventLog.Add(LogLevel.Info, L.T("Hotkey active: ", "Хоткей активен: ") + _cfg.Hotkey);
            }
        }

        private async Task OnHotkeyPressedAsync()
        {
            if (!IsConfigured() || _busy) return;
            if (_cfg.HotkeyCycleAll)
            {
                List<PolicyInfo> all = new List<PolicyInfo>();
                all.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
                foreach (PolicyInfo p in _cachedPolicies)
                {
                    if (p != null && !string.IsNullOrEmpty(p.Id)) all.Add(p);
                }
                if (all.Count < 2)
                {
                    await ManualToggleTargetAsync();
                    return;
                }
                int curIdx = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    if (string.Equals(all[i].Id, _currentPolicy ?? "", StringComparison.OrdinalIgnoreCase))
                    {
                        curIdx = i;
                        break;
                    }
                }
                PolicyInfo next = all[(curIdx + 1) % all.Count];
                string label = string.IsNullOrEmpty(next.Id) ? L.DefaultPolicy : (string.IsNullOrWhiteSpace(next.Description) ? next.Id : next.Description);
                _autoSwitched = false;
                EventLog.Add(LogLevel.Info, L.T("Hotkey cycle → ", "Хоткей → ") + label);
                await SetTargetPolicyInternalAsync(next.Id, L.SwitchedToPrefix + label);
            }
            else
            {
                EventLog.Add(LogLevel.Info, L.T("Hotkey toggle pressed.", "Нажат хоткей переключения."));
                await ManualToggleTargetAsync();
            }
        }

        private void ToggleAutoEnabled()
        {
            _cfg.AutoSwitchEnabled = !_cfg.AutoSwitchEnabled;
            _miAuto.Checked = _cfg.AutoSwitchEnabled;
            if (!_cfg.AutoSwitchEnabled)
            {
                _autoSwitched = false;
                _autoPauseUntilUtc = DateTime.MinValue;
            }
            ConfigStore.Save(_cfg);
            EventLog.Add(LogLevel.Info, _cfg.AutoSwitchEnabled
                ? L.T("Auto-switch enabled.", "Автопереключение включено.")
                : L.T("Auto-switch disabled.", "Автопереключение выключено."));
            UpdateTrayVisuals();
        }

        private void SetAutoPauseMinutes(int minutes)
        {
            if (minutes <= 0)
            {
                _autoPauseUntilUtc = DateTime.MinValue;
                EventLog.Add(LogLevel.Info, L.T("Auto-switch resumed.", "Автопереключение возобновлено."));
            }
            else
            {
                _autoPauseUntilUtc = DateTime.UtcNow.AddMinutes(minutes);
                _autoSwitched = false;
                EventLog.Add(LogLevel.Info, L.T("Auto-switch paused for " + minutes + " min.", "Автопереключение на паузе (" + minutes + " мин)."));
            }
            UpdatePauseMenuState();
            UpdateTrayVisuals();
        }

        private void UpdatePauseMenuState()
        {
            bool paused = _autoPauseUntilUtc > DateTime.UtcNow;
            if (paused)
            {
                int mins = Math.Max(1, (int)Math.Ceiling((_autoPauseUntilUtc - DateTime.UtcNow).TotalMinutes));
                _miPauseAuto.Text = L.T("Auto paused (" + mins + "m left)", "Пауза авто (осталось " + mins + "м)");
                _miResumeAuto.Enabled = true;
            }
            else
            {
                _miPauseAuto.Text = L.T("Pause auto-switch", "Пауза автопереключения");
                _miResumeAuto.Enabled = false;
            }
        }

        private string GetActiveWanIp()
        {
            foreach (WanInfo w in _cachedWans)
            {
                if (w.IsDefaultGw && w.Connected && !string.IsNullOrWhiteSpace(w.Ip)) return w.Ip;
            }
            foreach (WanInfo w in _cachedWans)
            {
                if (w.Connected && !string.IsNullOrWhiteSpace(w.Ip)) return w.Ip;
            }
            return "";
        }

        private void UpdateWanMenuLine()
        {
            foreach (ToolStripMenuItem old in _wanMenuItems)
            {
                _menu.Items.Remove(old);
                old.Dispose();
            }
            _wanMenuItems.Clear();
            _miWanInfo.Visible = false;

            if (_cachedWans.Count == 0) return;

            int insertIdx = _menu.Items.IndexOf(_miWanInfo) + 1;

            if (_cachedWans.Count <= 3)
            {
                foreach (WanInfo w in _cachedWans)
                {
                    ToolStripMenuItem mi = CreateWanMenuItem(w);
                    _menu.Items.Insert(insertIdx++, mi);
                    _wanMenuItems.Add(mi);
                }
            }
            else
            {
                int online = 0;
                foreach (WanInfo w in _cachedWans) { if (w.Connected) online++; }
                ToolStripMenuItem group = new ToolStripMenuItem(
                    L.T("Providers (" + online + "/" + _cachedWans.Count + " online)",
                        "Провайдеры (" + online + "/" + _cachedWans.Count + " онлайн)"));
                group.DropDownOpening += (s, e) => ApplySubmenuTheme(group);
                foreach (WanInfo w in _cachedWans)
                {
                    group.DropDownItems.Add(CreateWanMenuItem(w));
                }
                _menu.Items.Insert(insertIdx++, group);
                _wanMenuItems.Add(group);
            }
        }

        private ToolStripMenuItem CreateWanMenuItem(WanInfo wan)
        {
            WanInfo w = wan;
            string dot = w.Connected ? "● " : "○ ";
            string tag = w.IsDefaultGw ? " ★" : "";
            string state;
            if (w.Connected)
                state = string.IsNullOrWhiteSpace(w.Ip) ? L.T("online", "онлайн") : w.Ip;
            else if (w.Link)
                state = L.T("no IP", "нет IP");
            else
                state = L.T("offline", "нет связи");

            bool canCopy = w.Connected && !string.IsNullOrWhiteSpace(w.Ip);
            ToolStripMenuItem mi = new ToolStripMenuItem(dot + w.DisplayName + tag + " — " + state)
            {
                Font = new Font("Segoe UI", 8.5f, w.IsDefaultGw ? FontStyle.Bold : FontStyle.Regular),
                Enabled = canCopy
            };
            if (canCopy)
            {
                string ip = w.Ip;
                mi.Click += (s, e) =>
                {
                    try
                    {
                        Clipboard.SetText(ip);
                        EventLog.Add(LogLevel.Info, L.T("Copied IP (" + w.DisplayName + "): ", "Скопирован IP (" + w.DisplayName + "): ") + ip);
                        ShowTip("Netcraze Profiles", w.DisplayName + " • " + ip, ToolTipIcon.Info);
                    }
                    catch { }
                };
            }
            return mi;
        }

        private void OpenRouterWebUi()
        {
            if (string.IsNullOrWhiteSpace(_cfg.RouterUrl)) return;
            try
            {
                Process.Start(_cfg.RouterUrl);
                EventLog.Add(LogLevel.Info, L.T("Opened router web UI.", "Открыт веб-интерфейс роутера."));
            }
            catch (Exception ex)
            {
                EventLog.Add(LogLevel.Error, ex.Message);
            }
        }

        private void CopyActiveWanIp()
        {
            string ip = GetActiveWanIp();
            if (string.IsNullOrEmpty(ip)) return;
            try
            {
                Clipboard.SetText(ip);
                EventLog.Add(LogLevel.Info, L.T("Copied WAN IP: ", "Скопирован WAN IP: ") + ip);
                ShowTip("Netcraze Profiles", L.T("Copied IP: ", "Скопирован IP: ") + ip, ToolTipIcon.Info);
            }
            catch
            {
            }
        }

        private async Task SaveRouterConfigNowAsync()
        {
            if (!IsConfigured() || _busy) return;
            _busy = true;
            try
            {
                await _client.SaveConfigurationAsync();
                EventLog.Add(LogLevel.Success, L.T("Router configuration saved.", "Конфигурация роутера сохранена."));
                ShowTip("Netcraze Profiles", L.T("Router config saved.", "Конфиг на роутере сохранён."), ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                EventLog.Add(LogLevel.Error, ex.Message);
                ShowTip(L.ErrTitle, ex.Message, ToolTipIcon.Error);
            }
            finally
            {
                _busy = false;
            }
        }

        private void OpenEventLog()
        {
            if (_logForm != null && !_logForm.IsDisposed)
            {
                _logForm.BringToFront();
                _logForm.Activate();
                return;
            }
            _logForm = new EventLogForm();
            _logForm.FormClosed += (s, e) => { _logForm = null; };
            _logForm.Show();
        }

        private async Task CheckUpdatesAsync(bool manual)
        {
            _lastUpdateCheckAttempt = DateTime.UtcNow;
            UpdateCheckResult res = await UpdateChecker.CheckAsync();
            _cfg.LastUpdateCheckUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            try { ConfigStore.Save(_cfg); } catch { }

            if (!string.IsNullOrEmpty(res.Error))
            {
                EventLog.Add(LogLevel.Warning, L.T("Update check failed: ", "Ошибка проверки обновлений: ") + res.Error);
                if (manual) MessageBox.Show(res.Error, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (res.HasUpdate)
            {
                string msg = L.T(
                    "New version available: v" + res.LatestVersion + " (current: v" + res.CurrentVersion + ")",
                    "Доступна новая версия: v" + res.LatestVersion + " (текущая: v" + res.CurrentVersion + ")");
                EventLog.Add(LogLevel.Success, msg);
                if (manual)
                {
                    DialogResult dr = MessageBox.Show(
                        msg + L.T("\n\nOpen download page on GitHub?", "\n\nОткрыть страницу скачивания на GitHub?"),
                        "Netcraze Profiles",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);
                    if (dr == DialogResult.Yes)
                    {
                        try { Process.Start(res.ReleaseUrl); } catch { }
                    }
                }
                else
                {
                    ShowTip("Netcraze Profiles", msg, ToolTipIcon.Info);
                }
            }
            else if (manual)
            {
                string msg = L.T(
                    "You are running the latest version (v" + res.CurrentVersion + ").",
                    "Установлена актуальная версия (v" + res.CurrentVersion + ").");
                EventLog.Add(LogLevel.Info, msg);
                MessageBox.Show(msg, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            ApplyMenuTheme();
        }

        private void ApplyMenuTheme()
        {
            ThemePalette p = ThemeHelper.GetPalette(true);
            _menu.Renderer = new ModernMenuRenderer(p);
            _menu.BackColor = p.Surface;
            _menu.ForeColor = p.Text;
            if (_menu.IsHandleCreated) ThemeHelper.ApplyWindowChrome(_menu.Handle, p.IsDark);
        }

        private void ApplySubmenuTheme(ToolStripMenuItem parent)
        {
            ThemePalette p = ThemeHelper.GetPalette(true);
            parent.DropDown.Renderer = new ModernMenuRenderer(p);
            parent.DropDown.BackColor = p.Surface;
            parent.DropDown.ForeColor = p.Text;
            parent.DropDown.Font = _menu.Font;
            if (parent.DropDown.IsHandleCreated) ThemeHelper.ApplyWindowChrome(parent.DropDown.Handle, p.IsDark);
        }

        private void UpdateLanguageChecks()
        {
            string pref = (_cfg.Language ?? "en").ToLowerInvariant();
            _miLangEn.Checked = (pref == "en");
            _miLangRu.Checked = (pref == "ru");
            _miLangAuto.Checked = (pref == "auto");
        }

        private void SwitchLanguage(string lang)
        {
            _cfg.Language = lang;
            L.SetLanguage(lang);
            ConfigStore.Save(_cfg);
            ApplyLocalization();
            UpdateTrayVisuals();
        }

        private void ApplyLocalization()
        {
            _miPolicies.Text = L.SelectPolicy;
            _miPinnedHeader.Text = L.T("Pinned devices", "Закреплённые устройства");
            _miDevices.Text = L.OtherDevices;
            _miAuto.Text = L.MenuAutoP2P;
            _miPause30.Text = L.T("For 30 minutes", "На 30 минут");
            _miPause60.Text = L.T("For 1 hour", "На 1 час");
            _miResumeAuto.Text = L.T("Resume now", "Возобновить сейчас");
            _miRouterActions.Text = L.T("Router", "Роутер");
            _miOpenRouter.Text = L.T("Open web interface", "Открыть веб-панель");
            _miCopyIp.Text = L.T("Copy active WAN IP", "Скопировать WAN IP");
            _miSaveRouterNow.Text = L.T("Save config now", "Сохранить конфиг сейчас");
            _miSaveRouter.Text = L.MenuSaveRouter;
            _miStartup.Text = L.MenuStartup;
            _miLanguage.Text = L.MenuLanguage;
            _miLog.Text = L.T("Event log...", "Журнал событий...");
            _miCheckUpdate.Text = L.T("Check for updates", "Проверить обновления");
            _miRefresh.Text = L.MenuRefresh;
            _miSettings.Text = L.MenuSettings;
            _miExit.Text = L.MenuExit;
            UpdatePauseMenuState();
            UpdateLanguageChecks();
        }

        private bool IsConfigured()
        {
            bool hasToken = !string.IsNullOrEmpty(_cfg.GetAccessToken());
            bool hasCreds = !string.IsNullOrWhiteSpace(_cfg.Login) && !string.IsNullOrEmpty(_cfg.GetPassword());
            return !string.IsNullOrWhiteSpace(_cfg.RouterUrl) &&
                   (hasToken || hasCreds) &&
                   !string.IsNullOrWhiteSpace(_cfg.TargetMac);
        }

        private bool HasCustomTargetPolicy()
        {
            return !string.IsNullOrWhiteSpace(_cfg.TargetPolicy);
        }

        private void RebuildClient()
        {
            if (_client != null)
            {
                _client.Dispose();
                _client = null;
            }
            _client = new KeeneticRciClient(_cfg.RouterUrl, _cfg.Login, _cfg.GetPassword(), _cfg.GetAccessToken());
        }

        private string GetTargetPolicyDisplay()
        {
            return string.IsNullOrWhiteSpace(_cfg.TargetPolicyLabel) ? _cfg.TargetPolicy : _cfg.TargetPolicyLabel;
        }

        private bool IsOnTargetPolicy(string policy)
        {
            return !string.IsNullOrEmpty(_cfg.TargetPolicy) &&
                   string.Equals(policy ?? "", _cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase);
        }

        private bool FindAutoMatch(out string procName, out string targetPolicyId)
        {
            procName = "";
            targetPolicyId = "";

            HashSet<string> running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> originalCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Process[] procs = Process.GetProcesses();
                foreach (Process p in procs)
                {
                    try
                    {
                        string pname = p.ProcessName;
                        if (!string.IsNullOrEmpty(pname))
                        {
                            string low = pname.ToLowerInvariant();
                            running.Add(low);
                            if (!originalCase.ContainsKey(low)) originalCase[low] = pname;
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch
            {
                return false;
            }

            // 1. Custom process -> policy rules take priority
            if (_cfg.AutoRules != null)
            {
                foreach (AutoRule rule in _cfg.AutoRules)
                {
                    if (rule == null || !rule.Enabled) continue;
                    foreach (string name in rule.GetProcessList())
                    {
                        if (running.Contains(name))
                        {
                            procName = originalCase.ContainsKey(name) ? originalCase[name] : name;
                            targetPolicyId = rule.PolicyId ?? "";
                            return true;
                        }
                    }
                }
            }

            // 2. Fallback P2P watched list -> Default policy
            if (HasCustomTargetPolicy())
            {
                foreach (string name in _cfg.GetWatchedProcessList())
                {
                    if (running.Contains(name))
                    {
                        procName = originalCase.ContainsKey(name) ? originalCase[name] : name;
                        targetPolicyId = "";
                        return true;
                    }
                }
            }

            return false;
        }

        private async Task OnTickAsync()
        {
            // Silent 24h update check
            if (_cfg.CheckUpdates && (DateTime.UtcNow - _lastUpdateCheckAttempt).TotalHours >= 1)
            {
                DateTime lastUtc = DateTime.MinValue;
                if (!string.IsNullOrEmpty(_cfg.LastUpdateCheckUtc))
                    DateTime.TryParse(_cfg.LastUpdateCheckUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out lastUtc);
                if ((DateTime.UtcNow - lastUtc).TotalHours >= 24)
                {
                    Task unused = CheckUpdatesAsync(false);
                }
            }

            if (!IsConfigured() || _busy || _authPaused) return;

            if ((DateTime.UtcNow - _lastRouterRefresh).TotalSeconds >= 10)
            {
                await RefreshStatusAsync(false);
            }

            if (!_cfg.AutoSwitchEnabled || !_statusOk || _authPaused) return;
            if (_autoPauseUntilUtc > DateTime.UtcNow) return;

            string proc;
            string rulePolicy;
            bool matched = FindAutoMatch(out proc, out rulePolicy);
            if (matched)
            {
                bool needSwitch = !_autoSwitched ||
                                  !string.Equals(_lastAutoPolicy ?? "", rulePolicy ?? "", StringComparison.OrdinalIgnoreCase);
                if (needSwitch && !string.Equals(_currentPolicy ?? "", rulePolicy ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    if (!_autoSwitched) _preAutoPolicy = _currentPolicy ?? "";
                    _lastMatchedProc = proc;
                    _lastAutoPolicy = rulePolicy ?? "";
                    string polName = GetPolicyDisplayName(rulePolicy);
                    bool ok = await SetTargetPolicyInternalAsync(rulePolicy, L.T(
                        "Detected \"" + proc + "\" — switched to " + polName,
                        "Обнаружен процесс «" + proc + "» — переключено на " + polName));
                    if (ok) _autoSwitched = true;
                }
                else
                {
                    _lastMatchedProc = proc;
                }
            }
            else
            {
                _lastMatchedProc = "";
                if (_autoSwitched)
                {
                    string restorePolicy = HasCustomTargetPolicy() ? _cfg.TargetPolicy : _preAutoPolicy;
                    _autoSwitched = false;
                    _lastAutoPolicy = "";
                    if (!string.Equals(_currentPolicy ?? "", restorePolicy ?? "", StringComparison.OrdinalIgnoreCase))
                    {
                        string restoreName = GetPolicyDisplayName(restorePolicy);
                        await SetTargetPolicyInternalAsync(restorePolicy, L.T(
                            "Apps closed — restored to " + restoreName,
                            "Процессы закрыты — возвращено на " + restoreName));
                    }
                }
            }
            UpdateTrayVisuals();
        }

        private static bool IsAuthError(Exception ex)
        {
            string m = (ex != null && ex.Message != null) ? ex.Message.ToLowerInvariant() : "";
            return m.Contains("401") || m.Contains("403") || m.Contains("auth") || m.Contains("token") ||
                   m.Contains("авторизац") || m.Contains("токен") || m.Contains("x-ndw4");
        }

        private async Task RefreshStatusAsync(bool notifyOnError)
        {
            if (!IsConfigured() || _busy) return;
            if (notifyOnError) _authPaused = false;
            if (_authPaused) return;
            _busy = true;
            try
            {
                _cachedHosts = await _client.GetHostsAsync();
                try { _cachedPolicies = await _client.GetPoliciesAsync(); } catch { }
                try
                {
                    _cachedWans = await _client.GetWanInterfacesAsync();
                    string newIp = GetActiveWanIp();
                    if (!string.IsNullOrEmpty(newIp) && !string.Equals(newIp, _lastWanIp, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(_lastWanIp))
                            EventLog.Add(LogLevel.Info, L.T("WAN IP changed: ", "WAN IP изменился: ") + _lastWanIp + " → " + newIp);
                        _lastWanIp = newIp;
                    }
                }
                catch { }

                string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
                _currentPolicy = "";
                foreach (HostInfo h in _cachedHosts)
                {
                    if (string.Equals(h.Mac, targetMac, StringComparison.OrdinalIgnoreCase))
                    {
                        _currentPolicy = h.Policy ?? "";
                        if (!string.IsNullOrWhiteSpace(h.Name)) _cfg.TargetName = h.Name;
                        break;
                    }
                }
                _statusOk = true;
                _authPaused = false;
                _lastRouterRefresh = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                _statusOk = false;
                if (IsAuthError(ex)) _authPaused = true;
                EventLog.Add(_authPaused ? LogLevel.Warning : LogLevel.Error, ex.Message);
                if (notifyOnError || _authPaused)
                {
                    string extra = _authPaused ? L.AuthPausedHint : "";
                    ShowTip(L.AuthErrorTitle, ex.Message + extra, ToolTipIcon.Warning);
                }
            }
            finally
            {
                _busy = false;
                UpdateTrayVisuals();
            }
        }

        private async Task ManualToggleTargetAsync()
        {
            if (!IsConfigured())
            {
                await OpenSettingsAsync();
                return;
            }
            if (_busy) return;

            _autoSwitched = false;
            if (!HasCustomTargetPolicy())
            {
                if (!string.IsNullOrEmpty(_currentPolicy))
                    await SetTargetPolicyInternalAsync("", L.SwitchedToPrefix + L.DefaultPolicy);
                else
                    await OpenSettingsAsync();
                return;
            }
            string nextPolicy = IsOnTargetPolicy(_currentPolicy) ? "" : _cfg.TargetPolicy;
            string label = string.IsNullOrEmpty(nextPolicy) ? L.DefaultPolicy : GetTargetPolicyDisplay();
            await SetTargetPolicyInternalAsync(nextPolicy, L.SwitchedToPrefix + label);
        }

        private async Task<bool> SetTargetPolicyInternalAsync(string policyIdOrEmpty, string message)
        {
            _busy = true;
            try
            {
                string effective = await _client.SetHostPolicyAsync(_cfg.TargetMac, policyIdOrEmpty, _cfg.SaveConfigOnRouter);
                _currentPolicy = effective;
                _statusOk = true;
                _lastRouterRefresh = DateTime.UtcNow;
                EventLog.Add(LogLevel.Success, message);
                if (_cfg.NotifyOnSwitch)
                {
                    ShowTip("Netcraze Profiles", message, ToolTipIcon.Info);
                }
                return true;
            }
            catch (Exception ex)
            {
                _statusOk = false;
                if (IsAuthError(ex)) _authPaused = true;
                EventLog.Add(LogLevel.Error, ex.Message);
                ShowTip(L.ErrTitle, ex.Message, ToolTipIcon.Error);
                return false;
            }
            finally
            {
                _busy = false;
                UpdateTrayVisuals();
            }
        }

        private string GetPolicyDisplayName(string policyId)
        {
            if (string.IsNullOrEmpty(policyId)) return "Default";
            foreach (PolicyInfo p in _cachedPolicies)
            {
                if (string.Equals(p.Id, policyId, StringComparison.OrdinalIgnoreCase))
                    return string.IsNullOrWhiteSpace(p.Description) ? p.Id : p.Description;
            }
            if (IsOnTargetPolicy(policyId)) return GetTargetPolicyDisplay();
            return policyId;
        }

        private List<ToolStripMenuItem> BuildPolicyItems(string currentPolicyId, Func<string, string, Task> onPick)
        {
            var items = new List<ToolStripMenuItem>();
            bool isDefault = string.IsNullOrEmpty(currentPolicyId);
            ToolStripMenuItem miDefault = new ToolStripMenuItem(L.DefaultPolicy) { Checked = isDefault };
            miDefault.Click += async (s, e) => await onPick("", L.DefaultPolicy);
            items.Add(miDefault);

            if (_cachedPolicies.Count > 0)
            {
                foreach (PolicyInfo p in _cachedPolicies)
                {
                    PolicyInfo pol = p;
                    bool isCur = string.Equals(currentPolicyId ?? "", pol.Id, StringComparison.OrdinalIgnoreCase);
                    ToolStripMenuItem mi = new ToolStripMenuItem(pol.DisplayName) { Checked = isCur };
                    string label = string.IsNullOrWhiteSpace(pol.Description) ? pol.Id : pol.Description;
                    mi.Click += async (s, e) => await onPick(pol.Id, label);
                    items.Add(mi);
                }
            }
            else if (!string.IsNullOrWhiteSpace(_cfg.TargetPolicy))
            {
                bool isCur = IsOnTargetPolicy(currentPolicyId);
                string label = GetTargetPolicyDisplay();
                ToolStripMenuItem mi = new ToolStripMenuItem(label) { Checked = isCur };
                mi.Click += async (s, e) => await onPick(_cfg.TargetPolicy, label);
                items.Add(mi);
            }
            return items;
        }

        private ToolStripMenuItem BuildDeviceMenuItem(HostInfo host, bool isPinnedSection)
        {
            HostInfo h = host;
            string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
            string suffix = " — " + GetPolicyDisplayName(h.Policy);
            string prefix = isPinnedSection ? "★ " : (h.Active ? "● " : "○ ");
            ToolStripMenuItem devMenu = new ToolStripMenuItem(prefix + h.DisplayName + suffix)
            {
                Checked = !isPinnedSection && string.Equals(h.Mac, targetMac, StringComparison.OrdinalIgnoreCase)
            };
            devMenu.DropDownOpening += (s, e) => ApplySubmenuTheme(devMenu);

            foreach (ToolStripMenuItem pi in BuildPolicyItems(h.Policy, async (polId, label) =>
            {
                if (_busy) return;
                _busy = true;
                try
                {
                    string eff = await _client.SetHostPolicyAsync(h.Mac, polId, _cfg.SaveConfigOnRouter);
                    h.Policy = eff;
                    if (string.Equals(h.Mac, targetMac, StringComparison.OrdinalIgnoreCase))
                    {
                        _currentPolicy = eff;
                        _autoSwitched = false;
                    }
                    string devName = string.IsNullOrWhiteSpace(h.Name) ? h.Mac : h.Name;
                    string msg = devName + " → " + GetPolicyDisplayName(eff);
                    EventLog.Add(LogLevel.Success, msg);
                    if (_cfg.NotifyOnSwitch)
                        ShowTip("Netcraze Profiles", msg, ToolTipIcon.Info);
                }
                catch (Exception ex)
                {
                    if (IsAuthError(ex)) _authPaused = true;
                    EventLog.Add(LogLevel.Error, ex.Message);
                    ShowTip(L.ErrTitle, ex.Message, ToolTipIcon.Error);
                }
                finally
                {
                    _busy = false;
                    UpdateTrayVisuals();
                }
            }))
            {
                devMenu.DropDownItems.Add(pi);
            }

            devMenu.DropDownItems.Add(new ToolStripSeparator());
            bool pinned = _cfg.IsPinned(h.Mac);
            ToolStripMenuItem miPin = new ToolStripMenuItem(
                pinned ? L.T("Unpin device", "Открепить устройство") : L.T("Pin device to top", "Закрепить вверху меню"));
            miPin.Click += (s, e) =>
            {
                _cfg.TogglePin(h.Mac);
                ConfigStore.Save(_cfg);
                EventLog.Add(LogLevel.Info, (pinned ? L.T("Unpinned: ", "Откреплено: ") : L.T("Pinned: ", "Закреплено: ")) + h.DisplayName);
            };
            devMenu.DropDownItems.Add(miPin);
            return devMenu;
        }

        private void RebuildPinnedItems()
        {
            foreach (ToolStripMenuItem old in _pinnedMenuItems)
            {
                _menu.Items.Remove(old);
                old.Dispose();
            }
            _pinnedMenuItems.Clear();

            List<HostInfo> pinned = new List<HostInfo>();
            foreach (HostInfo h in _cachedHosts)
            {
                if (_cfg.IsPinned(h.Mac)) pinned.Add(h);
            }

            if (pinned.Count == 0)
            {
                _miPinnedHeader.Visible = false;
                return;
            }

            _miPinnedHeader.Visible = true;
            int insertIdx = _menu.Items.IndexOf(_miPinnedHeader) + 1;
            foreach (HostInfo h in pinned)
            {
                ToolStripMenuItem item = BuildDeviceMenuItem(h, true);
                _menu.Items.Insert(insertIdx++, item);
                _pinnedMenuItems.Add(item);
            }
        }

        private void PopulateTargetPoliciesMenu()
        {
            _miPolicies.DropDownItems.Clear();
            if (!IsConfigured())
            {
                _miPolicies.DropDownItems.Add(new ToolStripMenuItem(L.ConfigureFirst) { Enabled = false });
                return;
            }
            foreach (ToolStripMenuItem mi in BuildPolicyItems(_currentPolicy, async (polId, label) =>
            {
                if (_busy) return;
                _autoSwitched = false;
                await SetTargetPolicyInternalAsync(polId, L.SwitchedToPrefix + label);
            }))
            {
                _miPolicies.DropDownItems.Add(mi);
            }
        }

        private void PopulateDevicesMenu()
        {
            _miDevices.DropDownItems.Clear();
            if (_cachedHosts.Count == 0)
            {
                _miDevices.DropDownItems.Add(new ToolStripMenuItem(L.EmptyDevices) { Enabled = false });
                return;
            }
            foreach (HostInfo host in _cachedHosts)
            {
                _miDevices.DropDownItems.Add(BuildDeviceMenuItem(host, false));
            }
        }

        private void UpdateTrayVisuals()
        {
            if (!IsConfigured())
            {
                _tray.Icon = _iconUnknown;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + L.Configure);
                _miHeader.Text = L.NotConfigured;
                _miToggle.Text = L.Configure;
                return;
            }

            string dev = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
            if (!_statusOk)
            {
                _tray.Icon = _iconUnknown;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + L.Disconnected + " (" + dev + ")");
                _miHeader.Text = dev + " • " + (_authPaused ? L.AuthPaused : L.Disconnected);
                _miToggle.Text = L.RetrySwitch;
                return;
            }

            bool onTarget = IsOnTargetPolicy(_currentPolicy);
            bool onDefault = string.IsNullOrEmpty(_currentPolicy);
            string polLabel = GetPolicyDisplayName(_currentPolicy);

            if (_autoSwitched)
            {
                _tray.Icon = _iconAuto;
                string procInfo = string.IsNullOrEmpty(_lastMatchedProc) ? "Auto" : _lastMatchedProc;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + " (" + procInfo + ")");
                _miHeader.Text = dev + " • " + polLabel + " (" + L.AutoLabel + ": " + procInfo + ")";
                _miToggle.Text = HasCustomTargetPolicy()
                    ? (onTarget ? L.SwitchToDefault : (L.ReturnToPrefix + GetTargetPolicyDisplay()))
                    : L.SwitchToDefault;
            }
            else
            {
                Color color = PolicyStyleHelper.ResolveColor(_cfg, _currentPolicy);
                string badge = PolicyStyleHelper.ResolveBadge(_cfg, _currentPolicy, polLabel);
                _tray.Icon = PolicyStyleHelper.GetOrCreateIcon(color, badge);
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + " (" + dev + ")");
                _miHeader.Text = dev + " • " + polLabel;
                if (onTarget)
                    _miToggle.Text = L.SwitchToDefault;
                else if (onDefault)
                    _miToggle.Text = HasCustomTargetPolicy() ? (L.SwitchToPrefix + GetTargetPolicyDisplay()) : L.Configure;
                else
                    _miToggle.Text = HasCustomTargetPolicy() ? (L.SwitchToPrefix + GetTargetPolicyDisplay()) : L.SwitchToDefault;
            }
        }

        private static string TrimTooltip(string s)
        {
            if (s.Length <= 63) return s;
            return s.Substring(0, 60) + "...";
        }

        private void ShowTip(string title, string text, ToolTipIcon icon)
        {
            _tray.ShowBalloonTip(2500, title, text, icon);
        }

        private async Task OpenSettingsAsync()
        {
            using (SettingsForm form = new SettingsForm(_cfg, _cachedPolicies, _cachedHosts, _authPaused))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    if (form.LoadedPolicies != null && form.LoadedPolicies.Count > 0)
                        _cachedPolicies = new List<PolicyInfo>(form.LoadedPolicies);
                    if (form.LoadedHosts != null && form.LoadedHosts.Count > 0)
                        _cachedHosts = new List<HostInfo>(form.LoadedHosts);
                    _miAuto.Checked = _cfg.AutoSwitchEnabled;
                    _miSaveRouter.Checked = _cfg.SaveConfigOnRouter;
                    _timer.Interval = Math.Max(2, _cfg.PollIntervalSec) * 1000;
                    _autoSwitched = false;
                    _lastAutoPolicy = "";
                    _authPaused = false;
                    _lastMatchedProc = "";
                    RegisterConfiguredHotkey(true);
                    ApplyLocalization();
                    ApplyMenuTheme();
                    RebuildClient();
                    await RefreshStatusAsync(true);
                }
            }
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _hotkey.Dispose();
            _timer.Stop();
            _timer.Dispose();
            if (_flyout != null && !_flyout.IsDisposed) _flyout.Close();
            if (_logForm != null && !_logForm.IsDisposed) _logForm.Close();
            _tray.Visible = false;
            _tray.Dispose();
            _menu.Dispose();
            _iconAuto.Dispose();
            _iconUnknown.Dispose();
            PolicyStyleHelper.DisposeCache();
            if (_client != null) _client.Dispose();
            base.ExitThreadCore();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\NetcrazeProfiles_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    AppConfig cfg = ConfigStore.Load();
                    L.SetLanguage(cfg.Language);
                    MessageBox.Show(L.AlreadyRunning, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }
    }
}
