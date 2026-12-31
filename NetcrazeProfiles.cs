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
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]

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
        public List<ScheduleRule> ScheduleRules { get; set; }
        public bool NotifyWanChanges { get; set; }
        public bool FailoverEnabled { get; set; }
        public string FailoverPolicy { get; set; }
        public string PingHost { get; set; }
        public bool HomeNetworkOnly { get; set; }
        public string HomeGatewayIp { get; set; }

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
            ScheduleRules = new List<ScheduleRule>();
            NotifyWanChanges = true;
            FailoverEnabled = false;
            FailoverPolicy = "";
            PingHost = "1.1.1.1";
            HomeNetworkOnly = false;
            HomeGatewayIp = "";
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

        private static bool _fontsChecked;
        private static string _uiFontName = "Segoe UI";
        private static string _displayFontName = "Segoe UI";
        private static string _iconFontName = "";

        private static void EnsureFonts()
        {
            if (_fontsChecked) return;
            _fontsChecked = true;
            try
            {
                using (System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection())
                {
                    HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (FontFamily ff in fc.Families) names.Add(ff.Name);
                    if (names.Contains("Segoe UI Variable Text")) _uiFontName = "Segoe UI Variable Text";
                    if (names.Contains("Segoe UI Variable Display")) _displayFontName = "Segoe UI Variable Display";
                    else _displayFontName = _uiFontName;
                    if (names.Contains("Segoe Fluent Icons")) _iconFontName = "Segoe Fluent Icons";
                    else if (names.Contains("Segoe MDL2 Assets")) _iconFontName = "Segoe MDL2 Assets";
                }
            }
            catch { }
        }

        public static string UiFontName { get { EnsureFonts(); return _uiFontName; } }
        public static string DisplayFontName { get { EnsureFonts(); return _displayFontName; } }
        public static string IconFontName { get { EnsureFonts(); return _iconFontName; } }
        public static bool HasIconFont { get { EnsureFonts(); return !string.IsNullOrEmpty(_iconFontName); } }

        public static Font MakeFont(float size, FontStyle style)
        {
            return new Font(UiFontName, size, style);
        }

        public static Font MakeDisplayFont(float size, FontStyle style)
        {
            return new Font(DisplayFontName, size, style);
        }

        public static Font MakeIconFont(float size)
        {
            EnsureFonts();
            return new Font(string.IsNullOrEmpty(_iconFontName) ? _uiFontName : _iconFontName, size, FontStyle.Regular);
        }

        public static ThemePalette GetPalette(bool forSystemMenu)
        {
            bool dark = forSystemMenu ? IsSystemDark() : IsAppsDark();
            Color accent = GetAccentColor();
            if (dark)
            {
                double accLum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
                if (accLum < 0.42) accent = Blend(accent, Color.White, 0.28);
            }
            double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
            Color accentText = lum > 0.48 ? Color.FromArgb(16, 16, 16) : Color.White;

            if (dark)
            {
                Color back = Color.FromArgb(32, 32, 32);
                Color surface = Color.FromArgb(43, 43, 43);
                return new ThemePalette
                {
                    IsDark = true,
                    Accent = accent,
                    AccentHover = Blend(accent, Color.White, 0.12),
                    AccentText = accentText,
                    Back = back,
                    Surface = surface,
                    InputBack = Color.FromArgb(51, 51, 51),
                    HoverBack = Color.FromArgb(58, 58, 58),
                    Border = Color.FromArgb(62, 62, 62),
                    Separator = Color.FromArgb(58, 58, 58),
                    Text = Color.FromArgb(255, 255, 255),
                    MutedText = Color.FromArgb(182, 182, 182)
                };
            }
            else
            {
                Color back = Color.FromArgb(243, 243, 243);
                Color surface = Color.FromArgb(251, 251, 251);
                return new ThemePalette
                {
                    IsDark = false,
                    Accent = accent,
                    AccentHover = Blend(accent, Color.Black, 0.10),
                    AccentText = accentText,
                    Back = back,
                    Surface = surface,
                    InputBack = Color.White,
                    HoverBack = Color.FromArgb(234, 234, 234),
                    Border = Color.FromArgb(224, 224, 224),
                    Separator = Color.FromArgb(229, 229, 229),
                    Text = Color.FromArgb(26, 26, 26),
                    MutedText = Color.FromArgb(95, 95, 95)
                };
            }
        }

        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMSBT_MAINWINDOW = 2; // Mica
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

        private static int ColorToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        public static void ApplyWindowChrome(IntPtr handle, bool isDark)
        {
            ApplyWindowChrome(handle, isDark, false);
        }

        public static void ApplyWindowChrome(IntPtr handle, bool isDark, bool isTransient)
        {
            try
            {
                int darkVal = isDark ? 1 : 0;
                DwmSetWindowAttribute(handle, DWMWA_USE_IMMUTABLE_DARK_MODE, ref darkVal, sizeof(int));
            }
            catch { }
            try
            {
                int roundVal = DWMWCP_ROUND;
                DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundVal, sizeof(int));
            }
            catch { }
            try
            {
                Color caption = isDark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
                Color border = isDark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(204, 204, 204);
                Color text = isDark ? Color.FromArgb(243, 243, 243) : Color.FromArgb(26, 26, 26);
                int capRef = ColorToColorRef(caption);
                int borRef = ColorToColorRef(border);
                int txtRef = ColorToColorRef(text);
                DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref capRef, sizeof(int));
                DwmSetWindowAttribute(handle, DWMWA_BORDER_COLOR, ref borRef, sizeof(int));
                DwmSetWindowAttribute(handle, DWMWA_TEXT_COLOR, ref txtRef, sizeof(int));
            }
            catch { }
            try
            {
                int backdrop = isTransient ? DWMSBT_TRANSIENTWINDOW : DWMSBT_MAINWINDOW;
                DwmSetWindowAttribute(handle, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }
            catch { }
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
            // Smooth 1px outer border (DWM handles Windows 11 rounded corners)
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
            Rectangle rect = new Rectangle(5, 1, e.Item.Width - 10, e.Item.Height - 2);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 6))
            using (Brush b = new SolidBrush(_p.HoverBack))
            {
                g.FillPath(b, path);
            }
            // Subtle Fluent accent left pill
            Rectangle pill = new Rectangle(7, (e.Item.Height / 2) - 6, 3, 12);
            using (GraphicsPath pp = ThemeHelper.CreateRoundedRect(pill, 1))
            using (Brush pb = new SolidBrush(_p.Accent))
            {
                g.FillPath(pb, pp);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? _p.MutedText : _p.Text;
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
            using (Pen pen = new Pen(_p.AccentText, 1.9f))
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
                e.Graphics.DrawLine(pen, 12, y, e.Item.Width - 12, y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ArrowRectangle;
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            Color col = e.Item.Enabled ? _p.MutedText : _p.Separator;
            using (Pen pen = new Pen(col, 1.4f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(cx - 2f, cy - 4f),
                    new PointF(cx + 2f, cy),
                    new PointF(cx - 2f, cy + 4f)
                });
            }
        }
    }

    public class ModernToggleSwitch : Control
    {
        private readonly ThemePalette _p;
        private bool _checked;
        private bool _hovered;
        private bool _pressed;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                EventHandler h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public ModernToggleSwitch(ThemePalette palette)
        {
            _p = palette;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            Height = 22;
            BackColor = palette.Back;
            ForeColor = palette.Text;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _pressed)
            {
                _pressed = false;
                if (ClientRectangle.Contains(e.Location))
                {
                    Focus();
                    Checked = !Checked;
                }
                else
                {
                    Invalidate();
                }
            }
            base.OnMouseUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            int trackW = 40;
            int trackH = 20;
            int trackY = (Height - trackH) / 2;
            Rectangle track = new Rectangle(1, trackY, trackW, trackH);

            Color fill = _checked
                ? (_pressed ? ThemeHelper.Blend(_p.Accent, Color.Black, 0.14) : (_hovered ? _p.AccentHover : _p.Accent))
                : (_hovered ? ThemeHelper.Blend(_p.Surface, _p.Text, 0.08) : Color.Transparent);
            Color border = _checked ? fill : (_hovered ? _p.Text : _p.MutedText);

            using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(track, trackH / 2))
            {
                if (fill.A > 0)
                {
                    using (Brush fb = new SolidBrush(fill))
                        g.FillPath(fb, tp);
                }
                if (!_checked)
                {
                    using (Pen bp = new Pen(border, 1.2f))
                        g.DrawPath(bp, tp);
                }
            }

            int thumbD = _pressed ? 14 : (_hovered ? 13 : 12);
            int thumbX = _checked ? (track.Right - thumbD - 4) : (track.X + 4);
            int thumbY = track.Y + (track.Height - thumbD) / 2;
            Color thumbColor = _checked ? _p.AccentText : (_hovered ? _p.Text : _p.MutedText);
            using (Brush tb = new SolidBrush(thumbColor))
                g.FillEllipse(tb, thumbX, thumbY, thumbD, thumbD);

            if (!string.IsNullOrEmpty(Text))
            {
                Rectangle tr = new Rectangle(track.Right + 10, 0, Math.Max(0, Width - track.Right - 10), Height);
                TextRenderer.DrawText(
                    g,
                    Text,
                    Font,
                    tr,
                    Enabled ? _p.Text : _p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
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
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color borderColor = _focused
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 6))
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
                    g.DrawLine(accentLine, 7, Height - 2, Width - 8, Height - 2);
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

        public string IconGlyph { get; set; }

        public ModernButton(ThemePalette palette, bool primary)
        {
            _p = palette;
            _primary = primary;
            IconGlyph = "";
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
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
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
                Color baseFill = Parent != null && Parent.BackColor == _p.Surface
                    ? (_p.IsDark ? Color.FromArgb(55, 55, 55) : Color.FromArgb(255, 255, 255))
                    : _p.Surface;
                fill = _pressed
                    ? _p.HoverBack
                    : (_hovered ? ThemeHelper.Blend(baseFill, _p.Text, 0.08) : baseFill);
                border = _hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.22) : (_p.IsDark ? Color.FromArgb(68, 68, 68) : _p.Border);
                textColor = _p.Text;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 6))
            using (Brush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(bg, path);
                if (!_primary || !Enabled) g.DrawPath(pen, path);
            }

            // Signature WinUI 3 subtle top-edge sheen in dark mode
            if (_p.IsDark && !_primary && Enabled)
            {
                using (Pen sheen = new Pen(Color.FromArgb(24, 255, 255, 255), 1f))
                    g.DrawLine(sheen, 7, 1, Width - 8, 1);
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

            if (!string.IsNullOrEmpty(IconGlyph) && ThemeHelper.HasIconFont)
            {
                using (Font icf = ThemeHelper.MakeIconFont(9.5f))
                {
                    if (string.IsNullOrEmpty(Text))
                    {
                        TextRenderer.DrawText(g, IconGlyph, icf, ClientRectangle, textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                    else
                    {
                        Size textSz = TextRenderer.MeasureText(Text, Font, ClientRectangle.Size, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                        int totalW = 16 + 5 + textSz.Width;
                        int startX = Math.Max(6, (Width - totalW) / 2);
                        TextRenderer.DrawText(g, IconGlyph, icf, new Rectangle(startX, 0, 16, Height), textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        TextRenderer.DrawText(g, Text, Font, new Rectangle(startX + 20, 0, Math.Max(10, Width - startX - 24), Height), textColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }
                }
            }
            else
            {
                TextRenderer.DrawText(
                    g,
                    Text,
                    Font,
                    ClientRectangle,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

    public class ModernSelect : Control
    {
        private const int ChevronWidth = 30;

        private readonly ThemePalette _p;
        private readonly bool _editable;
        private readonly TextBox _edit;
        private readonly List<object> _items = new List<object>();
        private FluentMenuForm _popup;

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
                if (_dropped && _popup != null && !_popup.IsDisposed) _popup.CloseAll();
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
            if (_popup != null && !_popup.IsDisposed)
            {
                _popup.CloseAll();
                _popup = null;
            }

            List<FluentMenuItemData> list = new List<FluentMenuItemData>();
            if (_items.Count == 0)
            {
                list.Add(new FluentMenuItemData { Text = L.EmptyDevices, Enabled = false });
            }
            else
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    int idx = i;
                    string label = Convert.ToString(_items[i]) ?? "";
                    bool sel = (i == _selectedIndex);
                    list.Add(new FluentMenuItemData
                    {
                        Text = label,
                        Checked = sel,
                        Bold = sel,
                        Enabled = true,
                        OnClick = () => SelectedIndex = idx
                    });
                }
            }

            _popup = new FluentMenuForm(_p, list, null, null);
            int targetW = Math.Max(Width, Math.Max(MinDropDownWidth, _popup.Width));
            if (targetW > 520) targetW = 520;
            _popup.Width = targetW;
            _popup.FormClosed += (s, e) =>
            {
                _dropped = false;
                _popup = null;
                if (!IsDisposed) Invalidate();
            };

            Point screenPt = PointToScreen(new Point(0, Height + 3));
            Screen scr = Screen.FromControl(this);
            Rectangle wa = scr.WorkingArea;
            int x = screenPt.X;
            int y = screenPt.Y;
            if (x + _popup.Width > wa.Right - 6) x = wa.Right - _popup.Width - 6;
            if (x < wa.Left + 6) x = wa.Left + 6;
            if (y + _popup.Height > wa.Bottom - 6) y = Math.Max(wa.Top + 6, PointToScreen(Point.Empty).Y - _popup.Height - 3);
            _popup.Location = new Point(x, y);

            _dropped = true;
            Invalidate();
            _popup.Show();
            _popup.Activate();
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
            if (disposing && _popup != null && !_popup.IsDisposed)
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
                        if (cfg.ScheduleRules == null) cfg.ScheduleRules = new List<ScheduleRule>();
                        if (string.IsNullOrWhiteSpace(cfg.PingHost)) cfg.PingHost = "1.1.1.1";
                        if (cfg.FailoverPolicy == null) cfg.FailoverPolicy = "";
                        if (cfg.HomeGatewayIp == null) cfg.HomeGatewayIp = "";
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

        private static long GetLong(Dictionary<string, object> d, string key, out bool ok)
        {
            ok = false;
            if (d == null || !d.ContainsKey(key) || d[key] == null) return 0;
            try
            {
                long v = Convert.ToInt64(d[key], CultureInfo.InvariantCulture);
                ok = true;
                return v;
            }
            catch
            {
                long parsed;
                if (long.TryParse(d[key].ToString().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    ok = true;
                    return parsed;
                }
                return 0;
            }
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

                long rxBytes = 0, txBytes = 0, rxSpd = 0, txSpd = 0;
                bool hasRx = false, hasTx = false, hasRxSpd = false, hasTxSpd = false;

                if (connected)
                {
                    try
                    {
                        string statRaw = await GetJsonAsync("/rci/show/interface/stat?name=" + Uri.EscapeDataString(id));
                        Dictionary<string, object> sd = _json.Deserialize<Dictionary<string, object>>(statRaw);
                        if (sd != null && !sd.ContainsKey("status"))
                        {
                            rxBytes = GetLong(sd, "rxbytes", out hasRx);
                            txBytes = GetLong(sd, "txbytes", out hasTx);
                            rxSpd = GetLong(sd, "rxspeed", out hasRxSpd);
                            txSpd = GetLong(sd, "txspeed", out hasTxSpd);
                        }
                    }
                    catch
                    {
                    }
                }

                list.Add(new WanInfo
                {
                    Id = id,
                    Description = desc,
                    Type = type,
                    Ip = ip,
                    Connected = connected,
                    Link = link,
                    IsDefaultGw = isDefaultGw,
                    RxBytes = rxBytes,
                    TxBytes = txBytes,
                    RxSpeedRaw = rxSpd,
                    TxSpeedRaw = txSpd,
                    HasCounters = hasRx && hasTx,
                    HasSpeedHint = hasRxSpd && hasTxSpd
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

        public async Task<RouterSystemStats> GetSystemStatsAsync()
        {
            string raw = await GetJsonAsync("/rci/show/system");
            return SystemStatsTracker.ParseJson(raw);
        }

        public async Task WakeOnLanAsync(string mac)
        {
            string normMac = NetworkHelper.NormalizeMac(mac);
            if (string.IsNullOrEmpty(normMac)) return;
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["mac"] = normMac;
            string resp = await PostJsonAsync("/rci/ip/hotspot/wake", body);
            CheckRciStatus(resp);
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

        public static Icon CreateWin11TrayIcon(string badge, bool darkTaskbar, bool dimmed, bool showCornerDot)
        {
            string txt = string.IsNullOrWhiteSpace(badge) ? "?" : badge.Trim().ToUpperInvariant();
            if (txt.Length > 2) txt = txt.Substring(0, 2);

            Color fgBase = darkTaskbar ? Color.White : Color.FromArgb(24, 24, 26);
            Color fg = dimmed ? Color.FromArgb(140, fgBase.R, fgBase.G, fgBase.B) : fgBase;
            Color strokeCol = dimmed ? Color.FromArgb(115, fgBase.R, fgBase.G, fgBase.B) : fgBase;

            using (Bitmap bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // Crisp Windows 11 monochrome rounded-square outline
                Rectangle frame = new Rectangle(3, 3, 25, 25);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(frame, 7))
                using (Pen pen = new Pen(strokeCol, 2.2f))
                {
                    g.DrawPath(pen, path);
                }

                // Centered crisp letter/badge (no heavy background box!)
                float fs = txt.Length > 1 ? 13.0f : 16.5f;
                using (Font f = new Font(ThemeHelper.DisplayFontName, fs, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush tb = new SolidBrush(fg))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    g.DrawString(txt, f, tb, new RectangleF(1.5f, 2.0f, 28f, 28f), sf);
                }

                // Subtle corner indicator dot when Auto-switched or Temp timer is running
                if (showCornerDot)
                {
                    Rectangle cutout = new Rectangle(20, 20, 11, 11);
                    Color dot = darkTaskbar ? Color.White : Color.FromArgb(24, 24, 26);
                    using (GraphicsPath cp = new GraphicsPath())
                    {
                        cp.AddEllipse(cutout);
                        g.SetClip(cp);
                        g.Clear(Color.Transparent);
                        g.ResetClip();
                    }
                    using (Brush db = new SolidBrush(dot))
                        g.FillEllipse(db, 22, 22, 8, 8);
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
            _txtUrl = new TextBox();
            cardConn.Controls.Add(WrapTextBox(_txtUrl, inputX, cy, inputW, rowH));
            cy += rowStep;

            cardConn.Controls.Add(MakeLabel(L.TokenLabel, cPad, cy + 4, labelW));
            _txtToken = new TextBox { UseSystemPasswordChar = true };
            cardConn.Controls.Add(WrapTextBox(_txtToken, inputX, cy, inputW, rowH));
            cy += rowStep;

            const int loginW = 160;
            const int passLabelW = 72;
            const int passGap = 12;
            int passInputX = inputX + loginW + passGap + passLabelW;
            int passInputW = inputW - loginW - passGap - passLabelW;

            cardConn.Controls.Add(MakeLabel(L.OrLogin, cPad, cy + 4, labelW));
            _txtLogin = new TextBox();
            cardConn.Controls.Add(WrapTextBox(_txtLogin, inputX, cy, loginW, rowH));

            cardConn.Controls.Add(new Label
            {
                Text = L.PasswordShort,
                Left = inputX + loginW + passGap,
                Top = cy + 4,
                Width = passLabelW - 6,
                Height = 18,
                ForeColor = _palette.Text,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.TopRight
            });

            _txtPassword = new TextBox { UseSystemPasswordChar = true };
            cardConn.Controls.Add(WrapTextBox(_txtPassword, passInputX, cy, passInputW, rowH));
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
                Height = 122,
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
            Controls.Add(cardSys);
            y += cardSys.Height + 7;

            Font noteFont = ThemeHelper.MakeFont(7.9f, FontStyle.Regular);
            int noteHeight = TextRenderer.MeasureText(
                L.SecurityNote,
                noteFont,
                new Size(cardW, 120),
                TextFormatFlags.WordBreak).Height + 2;
            Label note = new Label
            {
                Text = L.SecurityNote,
                Left = padX + 2,
                Top = y,
                Width = cardW - 4,
                Height = noteHeight,
                ForeColor = _palette.MutedText,
                BackColor = Color.Transparent,
                Font = noteFont
            };
            Controls.Add(note);
            y += noteHeight + 8;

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

        private void LoadFromConfig()
        {
            _txtUrl.Text = _cfg.RouterUrl;
            _txtToken.Text = _cfg.GetAccessToken();
            _txtLogin.Text = _cfg.Login;
            _txtPassword.Text = _cfg.GetPassword();
            _txtPingHost.Text = string.IsNullOrWhiteSpace(_cfg.PingHost) ? "1.1.1.1" : _cfg.PingHost;

            _chkAuto.Checked = _cfg.AutoSwitchEnabled;
            _chkSaveRouter.Checked = _cfg.SaveConfigOnRouter;
            _chkNotify.Checked = _cfg.NotifyOnSwitch;
            _chkCheckUpdates.Checked = _cfg.CheckUpdates;
            _chkCycleAll.Checked = _cfg.HotkeyCycleAll;
            _chkWanAlerts.Checked = _cfg.NotifyWanChanges;
            _chkHomeOnly.Checked = _cfg.HomeNetworkOnly;
            _chkFailover.Checked = _cfg.FailoverEnabled;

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

            _txtHotkey.Text = _cfg.Hotkey ?? "";
            _txtProcesses.Text = _cfg.WatchedProcesses;
            _numPoll.Value = Math.Max(2, Math.Min(60, _cfg.PollIntervalSec));
            _btnRules.Text = GetRulesBtnText();
            _btnSchedule.Text = GetScheduleBtnText();
        }

        private void ApplyUiValuesToConfig()
        {
            _cfg.RouterUrl = _txtUrl.Text.Trim().TrimEnd('/');
            _cfg.SetAccessToken(_txtToken.Text);
            _cfg.Login = _txtLogin.Text.Trim();
            _cfg.SetPassword(_txtPassword.Text);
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
                    MessageBox.Show(
                        L.T("Settings exported successfully.\nTokens and passwords were NOT included.",
                            "Настройки успешно экспортированы.\nТокены и пароли НЕ включены в файл."),
                        "Netcraze Profiles",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    MessageBox.Show(
                        L.T("Settings imported. Click Save to apply changes.",
                            "Настройки импортированы. Нажмите «Сохранить», чтобы применить."),
                        "Netcraze Profiles",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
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
            ApplyUiValuesToConfig();
            ConfigStore.Save(_cfg);
            string logMsg = L.T("Settings saved.", "Настройки сохранены.");
            if (_cfg.HomeNetworkOnly && !string.IsNullOrEmpty(_cfg.HomeGatewayIp))
                logMsg += L.T(" (Home gateway: ", " (Домашний шлюз: ") + _cfg.HomeGatewayIp + ")";
            EventLog.Add(LogLevel.Info, logMsg);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class TrayAppContext : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly HotkeyWindow _hotkey;

        private readonly Icon _iconAuto;
        private readonly Icon _iconUnknown;

        private AppConfig _cfg;
        private KeeneticRciClient _client;
        private List<PolicyInfo> _cachedPolicies = new List<PolicyInfo>();
        private List<HostInfo> _cachedHosts = new List<HostInfo>();
        private List<WanInfo> _cachedWans = new List<WanInfo>();
        private readonly SpeedTracker _speedTracker = new SpeedTracker();
        private readonly PingTracker _pingTracker = new PingTracker();
        private readonly SystemStatsTracker _sysTracker = new SystemStatsTracker();
        private string _selectedSparkKey = SpeedTracker.AllSeriesKey;
        private readonly Dictionary<string, bool> _lastWanState = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private bool _wanStateInitialized = false;
        private string _failoverWatchedWanId = "";
        private bool _failoverActive = false;
        private string _preFailoverPolicy = "";
        private int _pingMs = int.MinValue;
        private bool _pingBusy = false;
        private DateTime _lastPingUtc = DateTime.MinValue;
        private string _currentPolicy = "";
        private string _lastWanIp = "";
        private bool _statusOk = false;
        private bool _busy = false;
        private bool _authPaused = false;
        private bool _awayMode = false;
        private bool _autoSwitched = false;
        private string _lastMatchedProc = "";
        private string _lastAutoPolicy = "";
        private string _preAutoPolicy = "";
        private bool _scheduleSwitched = false;
        private string _lastScheduleKey = "";
        private string _preSchedulePolicy = "";
        private DateTime _tempSwitchUntilUtc = DateTime.MinValue;
        private string _preTempPolicy = "";
        private string _tempSwitchLabel = "";
        private DateTime _autoPauseUntilUtc = DateTime.MinValue;
        private DateTime _lastRouterRefresh = DateTime.MinValue;
        private DateTime _lastUpdateCheckAttempt = DateTime.MinValue;
        private FlyoutForm _flyout;
        private FluentMenuForm _fluentMenu;
        private EventLogForm _logForm;
        private MonitorForm _monitorForm;
        private DateTime _lastFlyoutClosedUtc = DateTime.MinValue;
        private DateTime _lastMenuClosedUtc = DateTime.MinValue;

        public TrayAppContext()
        {
            _cfg = ConfigStore.Load();
            L.SetLanguage(_cfg.Language);
            RebuildClient();

            bool sysDark = ThemeHelper.IsSystemDark();
            _iconAuto = IconFactory.CreateWin11TrayIcon("A", sysDark, false, true);
            _iconUnknown = IconFactory.CreateWin11TrayIcon("?", sysDark, true, false);

            _hotkey = new HotkeyWindow();
            _hotkey.Pressed += async () => await OnHotkeyPressedAsync();
            RegisterConfiguredHotkey(false);

            _tray = new NotifyIcon();
            _tray.Icon = _iconUnknown;
            _tray.Text = "Netcraze Profiles";
            _tray.ContextMenuStrip = null;
            _tray.Visible = true;
            _tray.MouseClick += OnTrayMouseClick;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = Math.Max(2, _cfg.PollIntervalSec) * 1000;
            _timer.Tick += async (s, e) => await OnTickAsync();
            _timer.Start();

            EventLog.Add(LogLevel.Info, L.T("Netcraze Profiles started (v1.4.0).", "Netcraze Profiles запущено (v1.4.0)."));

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
            else if (CheckHomeNetworkState(false))
            {
                Task unused = RefreshStatusAsync(false);
                Task unusedPing = RunPingAsync();
            }
            else
            {
                UpdateTrayVisuals();
            }
        }

        private bool CheckHomeNetworkState(bool logChange)
        {
            if (!_cfg.HomeNetworkOnly || string.IsNullOrWhiteSpace(_cfg.HomeGatewayIp))
            {
                if (_awayMode)
                {
                    _awayMode = false;
                    if (logChange) EventLog.Add(LogLevel.Info, L.T("Home network mode disabled — resumed.", "Режим домашней сети выключен — работа возобновлена."));
                }
                return true;
            }

            bool atHome = HomeNetworkHelper.IsAtHome(_cfg.HomeGatewayIp);
            if (!atHome)
            {
                if (!_awayMode)
                {
                    _awayMode = true;
                    _statusOk = false;
                    if (logChange)
                        EventLog.Add(LogLevel.Info, L.T("Away from home network — polling paused silently.", "Вне домашней сети — опрос тихо приостановлен."));
                }
                return false;
            }
            else
            {
                if (_awayMode)
                {
                    _awayMode = false;
                    if (logChange)
                        EventLog.Add(LogLevel.Info, L.T("Back on home network — polling resumed.", "Возврат в домашнюю сеть — опрос возобновлён."));
                }
                return true;
            }
        }

        private async Task RunPingAsync()
        {
            if (_pingBusy || _awayMode) return;
            _pingBusy = true;
            _lastPingUtc = DateTime.UtcNow;
            try
            {
                string host = string.IsNullOrWhiteSpace(_cfg.PingHost) ? "1.1.1.1" : _cfg.PingHost.Trim();
                _pingMs = await PingMonitor.PingAsync(host);
                _pingTracker.Add(_pingMs, DateTime.UtcNow);
            }
            catch
            {
                _pingMs = -1;
                _pingTracker.Add(-1, DateTime.UtcNow);
            }
            finally
            {
                _pingBusy = false;
                PushLiveStatsToFlyout();
            }
        }

        private void PushLiveStatsToFlyout()
        {
            if (_flyout != null && !_flyout.IsDisposed)
            {
                try { _flyout.UpdateLiveStats(_pingMs, _speedTracker); } catch { }
            }
            if (_monitorForm != null && !_monitorForm.IsDisposed)
            {
                try { _monitorForm.UpdateTelemetry(_speedTracker, _pingTracker, _sysTracker, _cachedWans, _statusOk, _awayMode); } catch { }
            }
        }

        private void UpdateTimerInterval()
        {
            bool flyOpen = _flyout != null && !_flyout.IsDisposed;
            bool monOpen = _monitorForm != null && !_monitorForm.IsDisposed;
            _timer.Interval = (flyOpen || monOpen) ? 2000 : Math.Max(2, _cfg.PollIntervalSec) * 1000;
        }

        private string GetTempSwitchTargetPolicyId()
        {
            string nextPolicy = IsOnTargetPolicy(_currentPolicy) ? "" : (HasCustomTargetPolicy() ? _cfg.TargetPolicy : "");
            if (string.Equals(nextPolicy, _currentPolicy ?? "", StringComparison.OrdinalIgnoreCase))
            {
                if (_cachedPolicies.Count > 0)
                {
                    foreach (PolicyInfo p in _cachedPolicies)
                    {
                        if (!string.Equals(p.Id ?? "", _currentPolicy ?? "", StringComparison.OrdinalIgnoreCase))
                        {
                            return p.Id;
                        }
                    }
                }
            }
            return nextPolicy;
        }

        private async Task StartTempSwitchAsync(int minutes)
        {
            if (!IsConfigured() || _busy) return;
            if (minutes <= 0)
            {
                await CancelTempSwitchAsync(true);
                return;
            }
            string nextPolicy = GetTempSwitchTargetPolicyId();
            if (_tempSwitchUntilUtc <= DateTime.UtcNow)
            {
                _preTempPolicy = _currentPolicy ?? "";
            }
            _autoSwitched = false;
            _scheduleSwitched = false;
            string label = GetPolicyDisplayName(nextPolicy);
            _tempSwitchLabel = label;
            _tempSwitchUntilUtc = DateTime.UtcNow.AddMinutes(minutes);
            string msg = L.T(
                "Timed switch: " + label + " for " + minutes + " min",
                "Временно: " + label + " на " + minutes + " мин");
            bool ok = await SetTargetPolicyInternalAsync(nextPolicy, msg);
            if (!ok)
            {
                _tempSwitchUntilUtc = DateTime.MinValue;
                _tempSwitchLabel = "";
            }
        }

        private async Task CancelTempSwitchAsync(bool restorePrevious)
        {
            if (_tempSwitchUntilUtc <= DateTime.UtcNow) return;
            string restore = _preTempPolicy ?? "";
            _tempSwitchUntilUtc = DateTime.MinValue;
            _tempSwitchLabel = "";
            if (restorePrevious && !string.Equals(_currentPolicy ?? "", restore, StringComparison.OrdinalIgnoreCase) && !_busy)
            {
                string label = GetPolicyDisplayName(restore);
                await SetTargetPolicyInternalAsync(restore, L.T("Timer cancelled — restored to " + label, "Таймер отменён — возврат на " + label));
            }
            else
            {
                UpdateTrayVisuals();
            }
        }

        private void CloseFluentMenu()
        {
            if (_fluentMenu != null && !_fluentMenu.IsDisposed)
            {
                try { _fluentMenu.CloseAll(); } catch { }
            }
            _fluentMenu = null;
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                if (_flyout != null && !_flyout.IsDisposed) _flyout.Close();
                if (_fluentMenu != null && !_fluentMenu.IsDisposed)
                {
                    CloseFluentMenu();
                    return;
                }
                if ((DateTime.UtcNow - _lastMenuClosedUtc).TotalMilliseconds < 180) return;
                ShowFluentMenu();
                return;
            }

            if (e.Button != MouseButtons.Left) return;
            CloseFluentMenu();
            if (_flyout != null && !_flyout.IsDisposed)
            {
                _flyout.Close();
                return;
            }
            if ((DateTime.UtcNow - _lastFlyoutClosedUtc).TotalMilliseconds < 220) return;
            ShowFlyout();
        }

        private void ShowFluentMenu()
        {
            ThemePalette p = ThemeHelper.GetPalette(true);
            List<FluentMenuItemData> items = BuildTrayMenuItems(p);
            _fluentMenu = new FluentMenuForm(p, items, null, () =>
            {
                _lastMenuClosedUtc = DateTime.UtcNow;
                _fluentMenu = null;
            });
            _fluentMenu.FormClosed += (s, ev) =>
            {
                _lastMenuClosedUtc = DateTime.UtcNow;
                _fluentMenu = null;
            };
            _fluentMenu.ShowAtCursor();
        }

        private List<FluentMenuItemData> BuildTrayMenuItems(ThemePalette p)
        {
            List<FluentMenuItemData> items = new List<FluentMenuItemData>();

            // Header with device, active policy, and optional ping badge
            string headerText;
            string toggleText;
            if (!IsConfigured())
            {
                headerText = L.NotConfigured;
                toggleText = L.Configure;
            }
            else
            {
                string dev = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
                if (_awayMode)
                {
                    headerText = dev + " • " + L.T("Away (paused)", "Вне дома (пауза)");
                    toggleText = L.RetrySwitch;
                }
                else if (!_statusOk)
                {
                    headerText = dev + " • " + (_authPaused ? L.AuthPaused : L.Disconnected);
                    toggleText = L.RetrySwitch;
                }
                else
                {
                    string polLabel = GetPolicyDisplayName(_currentPolicy);
                    if (_autoSwitched)
                    {
                        string procInfo = string.IsNullOrEmpty(_lastMatchedProc) ? "Auto" : _lastMatchedProc;
                        headerText = dev + " • " + polLabel + " (" + procInfo + ")";
                        toggleText = HasCustomTargetPolicy()
                            ? (IsOnTargetPolicy(_currentPolicy) ? L.SwitchToDefault : (L.ReturnToPrefix + GetTargetPolicyDisplay()))
                            : L.SwitchToDefault;
                    }
                    else
                    {
                        headerText = dev + " • " + polLabel;
                        if (IsOnTargetPolicy(_currentPolicy))
                            toggleText = L.SwitchToDefault;
                        else if (string.IsNullOrEmpty(_currentPolicy))
                            toggleText = HasCustomTargetPolicy() ? (L.SwitchToPrefix + GetTargetPolicyDisplay()) : L.Configure;
                        else
                            toggleText = HasCustomTargetPolicy() ? (L.SwitchToPrefix + GetTargetPolicyDisplay()) : L.SwitchToDefault;
                    }
                }
            }

            FluentMenuItemData hdr = new FluentMenuItemData
            {
                Text = headerText,
                Bold = true,
                Enabled = false,
                Glyph = FluentGlyphs.Router,
                HasGlyphColor = true,
                GlyphColor = _statusOk ? PolicyStyleHelper.ResolveColor(_cfg, _currentPolicy) : p.MutedText
            };
            if (_pingMs != int.MinValue && !_awayMode)
            {
                hdr.BadgeText = PingMonitor.Format(_pingMs);
                hdr.BadgeColor = PingMonitor.LatencyColor(_pingMs, p.MutedText);
            }
            items.Add(hdr);

            // Live speed line
            if (!_awayMode && _speedTracker.HasSpeed)
            {
                items.Add(new FluentMenuItemData
                {
                    Text = "↓ " + SpeedTracker.FormatSpeed(_speedTracker.RxRate) + "   ↑ " + SpeedTracker.FormatSpeed(_speedTracker.TxRate),
                    Enabled = false,
                    SubText = L.T("live", "сейчас")
                });
            }

            // WAN providers (inline 1..3, submenu >3)
            if (_cachedWans.Count > 0)
            {
                if (_cachedWans.Count <= 3)
                {
                    foreach (WanInfo w in _cachedWans)
                    {
                        items.Add(BuildWanMenuItem(w));
                    }
                }
                else
                {
                    int online = 0;
                    foreach (WanInfo w in _cachedWans) { if (w.Connected) online++; }
                    items.Add(FluentMenuItemData.SubMenu(
                        L.T("Providers", "Провайдеры"),
                        FluentGlyphs.Globe,
                        () =>
                        {
                            List<FluentMenuItemData> wlist = new List<FluentMenuItemData>();
                            foreach (WanInfo w in _cachedWans) wlist.Add(BuildWanMenuItem(w));
                            return wlist;
                        }));
                    items[items.Count - 1].SubText = online + "/" + _cachedWans.Count;
                }
            }

            items.Add(FluentMenuItemData.Separator());

            // Primary toggle + Timed switch + Policy picker
            items.Add(FluentMenuItemData.ActionItem(toggleText, FluentGlyphs.Switch, async () => await ManualToggleTargetAsync()));

            bool tempActive = _tempSwitchUntilUtc > DateTime.UtcNow;
            string tempTitle = tempActive
                ? L.T("Timer: " + _tempSwitchLabel, "Таймер: " + _tempSwitchLabel)
                : L.T("Timed switch", "Переключить на время");
            FluentMenuItemData tempItem = FluentMenuItemData.SubMenu(tempTitle, FluentGlyphs.Timer, () =>
            {
                List<FluentMenuItemData> sub = new List<FluentMenuItemData>();
                sub.Add(FluentMenuItemData.ActionItem(L.T("For 15 minutes", "На 15 минут"), FluentGlyphs.Timer, async () => await StartTempSwitchAsync(15)));
                sub.Add(FluentMenuItemData.ActionItem(L.T("For 30 minutes", "На 30 минут"), FluentGlyphs.Timer, async () => await StartTempSwitchAsync(30)));
                sub.Add(FluentMenuItemData.ActionItem(L.T("For 1 hour", "На 1 час"), FluentGlyphs.Timer, async () => await StartTempSwitchAsync(60)));
                sub.Add(FluentMenuItemData.Separator());
                FluentMenuItemData cancel = FluentMenuItemData.ActionItem(L.T("Cancel timer & restore", "Отменить и вернуть"), FluentGlyphs.Close, async () => await CancelTempSwitchAsync(true));
                cancel.Enabled = _tempSwitchUntilUtc > DateTime.UtcNow;
                sub.Add(cancel);
                return sub;
            });
            if (tempActive)
            {
                int mins = Math.Max(1, (int)Math.Ceiling((_tempSwitchUntilUtc - DateTime.UtcNow).TotalMinutes));
                tempItem.BadgeText = mins + L.T("m", "м");
                tempItem.BadgeColor = p.Accent;
            }
            items.Add(tempItem);

            items.Add(FluentMenuItemData.SubMenu(L.SelectPolicy, FluentGlyphs.Layers, () =>
            {
                if (!IsConfigured())
                {
                    return new List<FluentMenuItemData>
                    {
                        new FluentMenuItemData { Text = L.ConfigureFirst, Enabled = false }
                    };
                }
                return BuildFluentPolicyItems(_currentPolicy, async (polId, label) =>
                {
                    if (_busy) return;
                    _autoSwitched = false;
                    _scheduleSwitched = false;
                    _tempSwitchUntilUtc = DateTime.MinValue;
                    _tempSwitchLabel = "";
                    await SetTargetPolicyInternalAsync(polId, L.SwitchedToPrefix + label);
                });
            }));

            // Pinned devices
            List<HostInfo> pinned = new List<HostInfo>();
            foreach (HostInfo h in _cachedHosts)
            {
                if (_cfg.IsPinned(h.Mac)) pinned.Add(h);
            }
            if (pinned.Count > 0)
            {
                items.Add(FluentMenuItemData.Separator());
                items.Add(FluentMenuItemData.Header(L.T("Pinned devices", "Закреплённые устройства")));
                foreach (HostInfo h in pinned)
                {
                    items.Add(BuildFluentDeviceItem(h, true));
                }
            }

            items.Add(FluentMenuItemData.SubMenu(L.OtherDevices, FluentGlyphs.Devices, () =>
            {
                List<FluentMenuItemData> dlist = new List<FluentMenuItemData>();
                if (_cachedHosts.Count == 0)
                {
                    dlist.Add(new FluentMenuItemData { Text = L.EmptyDevices, Enabled = false });
                }
                else
                {
                    foreach (HostInfo host in _cachedHosts) dlist.Add(BuildFluentDeviceItem(host, false));
                }
                return dlist;
            }));

            items.Add(FluentMenuItemData.Separator());

            // Automation & Router controls
            items.Add(FluentMenuItemData.ToggleItem(L.MenuAutoP2P, FluentGlyphs.Lightning, _cfg.AutoSwitchEnabled, ToggleAutoEnabled));

            bool paused = _autoPauseUntilUtc > DateTime.UtcNow;
            FluentMenuItemData pauseItem = FluentMenuItemData.SubMenu(
                paused ? L.T("Auto paused", "Пауза авто") : L.T("Pause auto-switch", "Пауза автопереключения"),
                paused ? FluentGlyphs.Play : FluentGlyphs.Pause,
                () =>
                {
                    List<FluentMenuItemData> plist = new List<FluentMenuItemData>();
                    plist.Add(FluentMenuItemData.ActionItem(L.T("For 30 minutes", "На 30 минут"), FluentGlyphs.Pause, () => SetAutoPauseMinutes(30)));
                    plist.Add(FluentMenuItemData.ActionItem(L.T("For 1 hour", "На 1 час"), FluentGlyphs.Pause, () => SetAutoPauseMinutes(60)));
                    FluentMenuItemData resume = FluentMenuItemData.ActionItem(L.T("Resume now", "Возобновить сейчас"), FluentGlyphs.Play, () => SetAutoPauseMinutes(0));
                    resume.Enabled = _autoPauseUntilUtc > DateTime.UtcNow;
                    plist.Add(resume);
                    return plist;
                });
            if (paused)
            {
                int mins = Math.Max(1, (int)Math.Ceiling((_autoPauseUntilUtc - DateTime.UtcNow).TotalMinutes));
                pauseItem.BadgeText = mins + L.T("m", "м");
                pauseItem.BadgeColor = Color.FromArgb(245, 158, 11);
            }
            items.Add(pauseItem);

            items.Add(FluentMenuItemData.SubMenu(L.T("Router", "Роутер"), FluentGlyphs.Globe, () =>
            {
                List<FluentMenuItemData> rlist = new List<FluentMenuItemData>();
                rlist.Add(FluentMenuItemData.ActionItem(L.T("Open web interface", "Открыть веб-панель"), FluentGlyphs.Globe, OpenRouterWebUi));
                FluentMenuItemData copyIp = FluentMenuItemData.ActionItem(L.T("Copy active WAN IP", "Скопировать WAN IP"), FluentGlyphs.Copy, CopyActiveWanIp);
                copyIp.Enabled = !string.IsNullOrEmpty(GetActiveWanIp());
                rlist.Add(copyIp);
                rlist.Add(FluentMenuItemData.ActionItem(L.T("Save config now", "Сохранить конфиг сейчас"), FluentGlyphs.Save, async () => await SaveRouterConfigNowAsync()));
                return rlist;
            }));

            items.Add(FluentMenuItemData.ToggleItem(L.MenuSaveRouter, FluentGlyphs.Save, _cfg.SaveConfigOnRouter, () =>
            {
                _cfg.SaveConfigOnRouter = !_cfg.SaveConfigOnRouter;
                ConfigStore.Save(_cfg);
            }));

            items.Add(FluentMenuItemData.ToggleItem(L.MenuStartup, FluentGlyphs.Startup, StartupHelper.IsEnabled(), () =>
            {
                StartupHelper.SetEnabled(!StartupHelper.IsEnabled());
            }));

            items.Add(FluentMenuItemData.SubMenu(L.MenuLanguage, FluentGlyphs.Language, () =>
            {
                string pref = (_cfg.Language ?? "en").ToLowerInvariant();
                return new List<FluentMenuItemData>
                {
                    FluentMenuItemData.ToggleItem("English", "", pref == "en", () => SwitchLanguage("en")),
                    FluentMenuItemData.ToggleItem("Русский", "", pref == "ru", () => SwitchLanguage("ru")),
                    FluentMenuItemData.ToggleItem("Auto (Windows)", "", pref == "auto", () => SwitchLanguage("auto"))
                };
            }));

            items.Add(FluentMenuItemData.Separator());

            // Utilities & Exit
            items.Add(FluentMenuItemData.ActionItem(L.T("Monitoring...", "Мониторинг..."), FluentGlyphs.Chart, OpenMonitor));
            items.Add(FluentMenuItemData.ActionItem(L.T("Event log...", "Журнал событий..."), FluentGlyphs.History, OpenEventLog));
            items.Add(FluentMenuItemData.ActionItem(L.T("Check for updates", "Проверить обновления"), FluentGlyphs.Sync, async () => await CheckUpdatesAsync(true)));
            items.Add(FluentMenuItemData.ActionItem(L.MenuRefresh, FluentGlyphs.Refresh, async () =>
            {
                await RefreshStatusAsync(true);
                await RunPingAsync();
            }));
            items.Add(FluentMenuItemData.ActionItem(L.MenuSettings, FluentGlyphs.Settings, async () => await OpenSettingsAsync()));

            items.Add(FluentMenuItemData.Separator());

            FluentMenuItemData exitItem = FluentMenuItemData.ActionItem(L.MenuExit, FluentGlyphs.Power, () => ExitThread());
            exitItem.HasGlyphColor = true;
            exitItem.GlyphColor = Color.FromArgb(239, 68, 68);
            items.Add(exitItem);

            return items;
        }

        private FluentMenuItemData BuildWanMenuItem(WanInfo wan)
        {
            WanInfo w = wan;
            string tag = w.IsDefaultGw ? " ★" : "";
            string state;
            if (w.Connected)
                state = string.IsNullOrWhiteSpace(w.Ip) ? L.T("online", "онлайн") : w.Ip;
            else if (w.Link)
                state = L.T("no IP", "нет IP");
            else
                state = L.T("offline", "нет связи");

            bool canCopy = w.Connected && !string.IsNullOrWhiteSpace(w.Ip);
            string ip = w.Ip;
            return new FluentMenuItemData
            {
                Text = w.DisplayName + tag,
                SubText = state,
                HasDot = true,
                DotColor = w.Connected ? Color.FromArgb(16, 185, 129) : (w.Link ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68)),
                Bold = w.IsDefaultGw,
                Enabled = canCopy,
                OnClick = canCopy ? (Action)(() =>
                {
                    try
                    {
                        Clipboard.SetText(ip);
                        EventLog.Add(LogLevel.Info, L.T("Copied IP (" + w.DisplayName + "): ", "Скопирован IP (" + w.DisplayName + "): ") + ip);
                        ShowTip("Netcraze Profiles", w.DisplayName + " • " + ip, ToolTipIcon.Info);
                    }
                    catch { }
                }) : null
            };
        }

        private List<FluentMenuItemData> BuildFluentPolicyItems(string currentPolicyId, Func<string, string, Task> onPick)
        {
            List<FluentMenuItemData> list = new List<FluentMenuItemData>();
            bool isDefault = string.IsNullOrEmpty(currentPolicyId);
            list.Add(new FluentMenuItemData
            {
                Text = L.DefaultPolicy,
                Checked = isDefault,
                HasDot = !isDefault,
                DotColor = PolicyStyleHelper.ResolveColor(_cfg, ""),
                OnClick = async () => await onPick("", L.DefaultPolicy)
            });

            if (_cachedPolicies.Count > 0)
            {
                foreach (PolicyInfo p in _cachedPolicies)
                {
                    PolicyInfo pol = p;
                    bool isCur = string.Equals(currentPolicyId ?? "", pol.Id, StringComparison.OrdinalIgnoreCase);
                    string label = string.IsNullOrWhiteSpace(pol.Description) ? pol.Id : pol.Description;
                    list.Add(new FluentMenuItemData
                    {
                        Text = pol.DisplayName,
                        Checked = isCur,
                        HasDot = !isCur,
                        DotColor = PolicyStyleHelper.ResolveColor(_cfg, pol.Id),
                        OnClick = async () => await onPick(pol.Id, label)
                    });
                }
            }
            else if (!string.IsNullOrWhiteSpace(_cfg.TargetPolicy))
            {
                bool isCur = IsOnTargetPolicy(currentPolicyId);
                string label = GetTargetPolicyDisplay();
                list.Add(new FluentMenuItemData
                {
                    Text = label,
                    Checked = isCur,
                    HasDot = !isCur,
                    DotColor = PolicyStyleHelper.ResolveColor(_cfg, _cfg.TargetPolicy),
                    OnClick = async () => await onPick(_cfg.TargetPolicy, label)
                });
            }
            return list;
        }

        private FluentMenuItemData BuildFluentDeviceItem(HostInfo host, bool isPinnedSection)
        {
            HostInfo h = host;
            string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
            bool isTarget = string.Equals(h.Mac, targetMac, StringComparison.OrdinalIgnoreCase);
            bool pinned = _cfg.IsPinned(h.Mac);

            FluentMenuItemData item = new FluentMenuItemData
            {
                Text = h.DisplayName,
                SubText = GetPolicyDisplayName(h.Policy),
                Bold = isTarget,
                HasDot = !isPinnedSection,
                DotColor = h.Active ? Color.FromArgb(16, 185, 129) : Color.FromArgb(148, 163, 184),
                Glyph = isPinnedSection ? FluentGlyphs.Star : "",
                HasGlyphColor = isPinnedSection,
                GlyphColor = Color.FromArgb(245, 158, 11),
                SubMenuProvider = () =>
                {
                    List<FluentMenuItemData> sub = BuildFluentPolicyItems(h.Policy, async (polId, label) =>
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
                                _scheduleSwitched = false;
                                _tempSwitchUntilUtc = DateTime.MinValue;
                                _tempSwitchLabel = "";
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
                    });
                    sub.Add(FluentMenuItemData.Separator());
                    if (!h.Active)
                    {
                        sub.Add(FluentMenuItemData.ActionItem(L.T("Wake up (WoL)", "Разбудить (WoL)"), FluentGlyphs.Power, async () => await WakeDeviceAsync(h)));
                    }
                    sub.Add(FluentMenuItemData.ActionItem(
                        pinned ? L.T("Unpin device", "Открепить устройство") : L.T("Pin device to top", "Закрепить вверху меню"),
                        pinned ? FluentGlyphs.Unpin : FluentGlyphs.Pin,
                        () =>
                        {
                            _cfg.TogglePin(h.Mac);
                            ConfigStore.Save(_cfg);
                            EventLog.Add(LogLevel.Info, (pinned ? L.T("Unpinned: ", "Откреплено: ") : L.T("Pinned: ", "Закреплено: ")) + h.DisplayName);
                        }));
                    return sub;
                }
            };
            return item;
        }

        private void ShowFlyout()
        {
            string tempTargetId = GetTempSwitchTargetPolicyId();
            string tempTargetLabel = string.Equals(tempTargetId ?? "", _currentPolicy ?? "", StringComparison.OrdinalIgnoreCase)
                ? ""
                : GetPolicyDisplayName(tempTargetId);

            _flyout = new FlyoutForm(
                _cfg,
                _cachedPolicies,
                _currentPolicy,
                _cachedWans,
                _statusOk,
                _authPaused,
                _awayMode,
                _autoSwitched,
                _lastMatchedProc,
                _autoPauseUntilUtc,
                _tempSwitchUntilUtc,
                _tempSwitchLabel,
                tempTargetLabel,
                _pingMs,
                _speedTracker,
                async (polId, label) =>
                {
                    if (_busy) return;
                    _autoSwitched = false;
                    _scheduleSwitched = false;
                    _tempSwitchUntilUtc = DateTime.MinValue;
                    _tempSwitchLabel = "";
                    await SetTargetPolicyInternalAsync(polId, L.SwitchedToPrefix + label);
                },
                async (mins) =>
                {
                    await StartTempSwitchAsync(mins);
                },
                ToggleAutoEnabled,
                SetAutoPauseMinutes,
                OpenRouterWebUi,
                OpenEventLog,
                async () =>
                {
                    await RefreshStatusAsync(true);
                    await RunPingAsync();
                },
                async () => await OpenSettingsAsync());
            _flyout.AttachTelemetry(
                _pingTracker,
                _sysTracker,
                _selectedSparkKey,
                (key) => { _selectedSparkKey = string.IsNullOrEmpty(key) ? SpeedTracker.AllSeriesKey : key; },
                OpenMonitor);
            _flyout.FormClosed += (s, e) =>
            {
                _lastFlyoutClosedUtc = DateTime.UtcNow;
                _flyout = null;
                UpdateTimerInterval();
            };
            UpdateTimerInterval();
            _flyout.Show();
            _flyout.Activate();

            // Trigger an immediate fresh stat sample if the previous one is older than 1.5s
            if (IsConfigured() && !_busy && !_authPaused && !_awayMode && (DateTime.UtcNow - _lastRouterRefresh).TotalSeconds >= 1.5)
            {
                Task unused = RefreshStatusAsync(false);
            }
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
            if (!IsConfigured() || _busy || _awayMode) return;
            _tempSwitchUntilUtc = DateTime.MinValue;
            _tempSwitchLabel = "";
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
                _scheduleSwitched = false;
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
            UpdateTrayVisuals();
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
            catch { }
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

        private void OpenMonitor()
        {
            if (_monitorForm != null && !_monitorForm.IsDisposed)
            {
                _monitorForm.BringToFront();
                _monitorForm.Activate();
                return;
            }
            _monitorForm = new MonitorForm(
                _cfg,
                _speedTracker,
                _pingTracker,
                _sysTracker,
                _cachedWans,
                _statusOk,
                _awayMode,
                () =>
                {
                    Task u1 = RefreshStatusAsync(true);
                    Task u2 = RunPingAsync();
                });
            _monitorForm.FormClosed += (s, e) =>
            {
                _monitorForm = null;
                UpdateTimerInterval();
            };
            _timer.Interval = 2000;
            _monitorForm.Show();
            _monitorForm.Activate();

            if (IsConfigured() && !_busy && !_authPaused && !_awayMode && (DateTime.UtcNow - _lastRouterRefresh).TotalSeconds >= 1.5)
            {
                Task unused = RefreshStatusAsync(false);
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

        private void SwitchLanguage(string lang)
        {
            _cfg.Language = lang;
            L.SetLanguage(lang);
            ConfigStore.Save(_cfg);
            UpdateTrayVisuals();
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

        private ScheduleRule FindActiveSchedule(DateTime localNow)
        {
            if (_cfg.ScheduleRules == null) return null;
            for (int i = 0; i < _cfg.ScheduleRules.Count; i++)
            {
                ScheduleRule sr = _cfg.ScheduleRules[i];
                if (sr != null && sr.Matches(localNow)) return sr;
            }
            return null;
        }

        private async Task OnTickAsync()
        {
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

            bool atHome = CheckHomeNetworkState(true);
            if (!atHome)
            {
                UpdateTrayVisuals();
                return;
            }

            bool flyoutOpen = _flyout != null && !_flyout.IsDisposed;
            bool monitorOpen = _monitorForm != null && !_monitorForm.IsDisposed;
            int pingEvery = (flyoutOpen || monitorOpen) ? 6 : 15;
            if ((DateTime.UtcNow - _lastPingUtc).TotalSeconds >= pingEvery)
            {
                Task unusedPing = RunPingAsync();
            }

            if (!IsConfigured() || _busy || _authPaused) return;

            if (_tempSwitchUntilUtc != DateTime.MinValue && DateTime.UtcNow >= _tempSwitchUntilUtc)
            {
                string restore = _preTempPolicy ?? "";
                _tempSwitchUntilUtc = DateTime.MinValue;
                _tempSwitchLabel = "";
                string label = GetPolicyDisplayName(restore);
                await SetTargetPolicyInternalAsync(restore, L.T("Timer expired — restored to " + label, "Таймер истёк — возвращено на " + label));
                return;
            }

            double refreshEvery = flyoutOpen ? 1.8 : Math.Max(4.5, _cfg.PollIntervalSec - 0.25);
            if ((DateTime.UtcNow - _lastRouterRefresh).TotalSeconds >= refreshEvery)
            {
                await RefreshStatusAsync(false);
            }

            if (!_statusOk || _authPaused) return;
            if (_tempSwitchUntilUtc > DateTime.UtcNow || _failoverActive)
            {
                UpdateTrayVisuals();
                return;
            }

            // 1. Auto-switch by process
            if (_cfg.AutoSwitchEnabled && _autoPauseUntilUtc <= DateTime.UtcNow)
            {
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
                    UpdateTrayVisuals();
                    return;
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
            }

            // 2. Schedule rules (time & day)
            ScheduleRule activeSched = FindActiveSchedule(DateTime.Now);
            if (activeSched != null)
            {
                string key = activeSched.StartTime + "-" + activeSched.EndTime + "|" + activeSched.DaysMask + "|" + (activeSched.PolicyId ?? "");
                if (!_scheduleSwitched || !string.Equals(_lastScheduleKey, key, StringComparison.Ordinal))
                {
                    if (!_scheduleSwitched) _preSchedulePolicy = _currentPolicy ?? "";
                    _lastScheduleKey = key;
                    _scheduleSwitched = true;
                    if (!string.Equals(_currentPolicy ?? "", activeSched.PolicyId ?? "", StringComparison.OrdinalIgnoreCase))
                    {
                        string polName = GetPolicyDisplayName(activeSched.PolicyId);
                        await SetTargetPolicyInternalAsync(activeSched.PolicyId, L.T(
                            "Schedule (" + activeSched.Summary() + ") — switched to " + polName,
                            "Расписание (" + activeSched.Summary() + ") — переключено на " + polName));
                    }
                }
            }
            else if (_scheduleSwitched)
            {
                string restore = _preSchedulePolicy ?? "";
                _scheduleSwitched = false;
                _lastScheduleKey = "";
                if (!string.Equals(_currentPolicy ?? "", restore, StringComparison.OrdinalIgnoreCase))
                {
                    string restoreName = GetPolicyDisplayName(restore);
                    await SetTargetPolicyInternalAsync(restore, L.T(
                        "Schedule ended — restored to " + restoreName,
                        "Расписание завершилось — возвращено на " + restoreName));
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
            if (!notifyOnError && !CheckHomeNetworkState(true))
            {
                UpdateTrayVisuals();
                return;
            }
            if (notifyOnError)
            {
                _authPaused = false;
                _awayMode = false;
            }
            if (_authPaused) return;
            _busy = true;
            string pendingSwitchPolicy = null;
            string pendingSwitchMsg = null;
            bool pendingIsFailoverStart = false;
            bool pendingIsFailoverEnd = false;

            try
            {
                _cachedHosts = await _client.GetHostsAsync();
                try { _cachedPolicies = await _client.GetPoliciesAsync(); } catch { }
                try
                {
                    _cachedWans = await _client.GetWanInterfacesAsync();
                    _speedTracker.Update(_cachedWans, DateTime.UtcNow);

                    string newIp = GetActiveWanIp();
                    if (!string.IsNullOrEmpty(newIp) && !string.Equals(newIp, _lastWanIp, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(_lastWanIp))
                            EventLog.Add(LogLevel.Info, L.T("WAN IP changed: ", "WAN IP изменился: ") + _lastWanIp + " → " + newIp);
                        _lastWanIp = newIp;
                    }

                    if (!_wanStateInitialized)
                    {
                        _lastWanState.Clear();
                        foreach (WanInfo w in _cachedWans)
                        {
                            _lastWanState[w.Id] = w.Connected;
                            if (w.IsDefaultGw && string.IsNullOrEmpty(_failoverWatchedWanId))
                                _failoverWatchedWanId = w.Id;
                        }
                        if (string.IsNullOrEmpty(_failoverWatchedWanId) && _cachedWans.Count > 0)
                            _failoverWatchedWanId = _cachedWans[0].Id;
                        _wanStateInitialized = true;
                    }
                    else
                    {
                        foreach (WanInfo w in _cachedWans)
                        {
                            bool prev;
                            if (_lastWanState.TryGetValue(w.Id, out prev) && prev != w.Connected)
                            {
                                string msg = w.Connected
                                    ? L.T("WAN UP: ", "WAN ПОДКЛЮЧЁН: ") + w.DisplayName + (string.IsNullOrWhiteSpace(w.Ip) ? "" : " (" + w.Ip + ")")
                                    : L.T("WAN DOWN: ", "WAN ОТКЛЮЧЁН: ") + w.DisplayName;
                                EventLog.Add(w.Connected ? LogLevel.Success : LogLevel.Warning, msg);
                                if (_cfg.NotifyWanChanges)
                                    ShowTip("Netcraze Profiles", msg, w.Connected ? ToolTipIcon.Info : ToolTipIcon.Warning);

                                if (_cfg.FailoverEnabled)
                                {
                                    bool isPrimary = string.Equals(w.Id, _failoverWatchedWanId, StringComparison.OrdinalIgnoreCase) || w.IsDefaultGw;
                                    if (!w.Connected && isPrimary && !_failoverActive)
                                    {
                                        pendingIsFailoverStart = true;
                                        pendingSwitchPolicy = _cfg.FailoverPolicy ?? "";
                                        pendingSwitchMsg = L.T(
                                            "Failover: " + w.DisplayName + " dropped → " + GetPolicyDisplayName(pendingSwitchPolicy),
                                            "Резерв: " + w.DisplayName + " упал → " + GetPolicyDisplayName(pendingSwitchPolicy));
                                    }
                                    else if (w.Connected && isPrimary && _failoverActive)
                                    {
                                        pendingIsFailoverEnd = true;
                                        pendingSwitchPolicy = _preFailoverPolicy ?? "";
                                        pendingSwitchMsg = L.T(
                                            "WAN restored: " + w.DisplayName + " → " + GetPolicyDisplayName(pendingSwitchPolicy),
                                            "WAN восстановлен: " + w.DisplayName + " → " + GetPolicyDisplayName(pendingSwitchPolicy));
                                    }
                                }
                            }
                            _lastWanState[w.Id] = w.Connected;
                            if (w.IsDefaultGw) _failoverWatchedWanId = w.Id;
                        }
                    }
                }
                catch { }

                try
                {
                    RouterSystemStats sysStats = await _client.GetSystemStatsAsync();
                    if (sysStats != null && sysStats.Valid)
                        _sysTracker.Add(sysStats, DateTime.UtcNow);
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
                PushLiveStatsToFlyout();
            }

            if (pendingIsFailoverStart)
            {
                _preFailoverPolicy = _currentPolicy ?? "";
                _failoverActive = true;
                if (!string.Equals(_currentPolicy ?? "", pendingSwitchPolicy ?? "", StringComparison.OrdinalIgnoreCase))
                    await SetTargetPolicyInternalAsync(pendingSwitchPolicy, pendingSwitchMsg);
            }
            else if (pendingIsFailoverEnd)
            {
                _failoverActive = false;
                if (!string.Equals(_currentPolicy ?? "", pendingSwitchPolicy ?? "", StringComparison.OrdinalIgnoreCase))
                    await SetTargetPolicyInternalAsync(pendingSwitchPolicy, pendingSwitchMsg);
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
            _scheduleSwitched = false;
            _tempSwitchUntilUtc = DateTime.MinValue;
            _tempSwitchLabel = "";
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

        private async Task WakeDeviceAsync(HostInfo host)
        {
            string devName = string.IsNullOrWhiteSpace(host.Name) ? host.Mac : host.Name;
            string err;
            bool udpOk = WakeOnLanHelper.SendMagicPacket(host.Mac, out err);
            bool routerOk = false;
            try
            {
                if (_client != null && !_awayMode)
                {
                    await _client.WakeOnLanAsync(host.Mac);
                    routerOk = true;
                }
            }
            catch { }

            if (udpOk || routerOk)
            {
                string via = (udpOk && routerOk) ? "UDP + Router" : (udpOk ? "UDP" : "Router");
                string msg = L.T("WoL sent to " + devName + " (" + via + ")", "WoL отправлен: " + devName + " (" + via + ")");
                EventLog.Add(LogLevel.Success, msg);
                ShowTip("Netcraze Profiles", msg, ToolTipIcon.Info);
            }
            else
            {
                string msg = L.T("WoL failed for " + devName + ": ", "Ошибка WoL для " + devName + ": ") + err;
                EventLog.Add(LogLevel.Error, msg);
                ShowTip(L.ErrTitle, msg, ToolTipIcon.Warning);
            }
        }

        private void UpdateTrayVisuals()
        {
            bool sysDark = ThemeHelper.IsSystemDark();
            if (!IsConfigured())
            {
                _tray.Icon = PolicyStyleHelper.GetOrCreateWin11Icon("?", sysDark, true, false);
                _tray.Text = TrimTooltip("Netcraze Profiles: " + L.Configure);
                return;
            }

            string dev = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
            if (_awayMode)
            {
                _tray.Icon = PolicyStyleHelper.GetOrCreateWin11Icon("—", sysDark, true, false);
                string away = L.T("Away (paused)", "Вне дома (пауза)");
                _tray.Text = TrimTooltip("Netcraze Profiles: " + away);
                return;
            }

            if (!_statusOk)
            {
                _tray.Icon = PolicyStyleHelper.GetOrCreateWin11Icon("?", sysDark, true, false);
                _tray.Text = TrimTooltip("Netcraze Profiles: " + L.Disconnected + " (" + dev + ")");
                return;
            }

            string polLabel = GetPolicyDisplayName(_currentPolicy);
            bool tempActive = _tempSwitchUntilUtc > DateTime.UtcNow;
            if (_autoSwitched)
            {
                _tray.Icon = PolicyStyleHelper.GetOrCreateWin11Icon("A", sysDark, false, true);
                string procInfo = string.IsNullOrEmpty(_lastMatchedProc) ? "Auto" : _lastMatchedProc;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + " (" + procInfo + ")");
            }
            else
            {
                string badge = PolicyStyleHelper.ResolveBadge(_cfg, _currentPolicy, polLabel);
                _tray.Icon = PolicyStyleHelper.GetOrCreateWin11Icon(badge, sysDark, false, tempActive || _failoverActive);
                string extra = tempActive
                    ? " [T]"
                    : (_failoverActive ? " [!]" : "");
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + extra + " (" + dev + ")");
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
            string prevUrl = _cfg.RouterUrl;
            using (SettingsForm form = new SettingsForm(_cfg, _cachedPolicies, _cachedHosts, _authPaused))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    if (form.LoadedPolicies != null && form.LoadedPolicies.Count > 0)
                        _cachedPolicies = new List<PolicyInfo>(form.LoadedPolicies);
                    if (form.LoadedHosts != null && form.LoadedHosts.Count > 0)
                        _cachedHosts = new List<HostInfo>(form.LoadedHosts);
                    if (!string.Equals(prevUrl ?? "", _cfg.RouterUrl ?? "", StringComparison.OrdinalIgnoreCase))
                    {
                        _speedTracker.Reset();
                        _pingTracker.Reset();
                        _sysTracker.Reset();
                        _lastWanState.Clear();
                        _wanStateInitialized = false;
                    }
                    UpdateTimerInterval();
                    _autoSwitched = false;
                    _lastAutoPolicy = "";
                    _scheduleSwitched = false;
                    _lastScheduleKey = "";
                    _failoverActive = false;
                    _authPaused = false;
                    _lastMatchedProc = "";
                    _lastPingUtc = DateTime.MinValue;
                    RegisterConfiguredHotkey(true);
                    RebuildClient();
                    if (CheckHomeNetworkState(true))
                    {
                        await RefreshStatusAsync(true);
                        Task unusedPing = RunPingAsync();
                    }
                    else
                    {
                        UpdateTrayVisuals();
                    }
                }
            }
        }

        protected override void ExitThreadCore()
        {
            _hotkey.Dispose();
            _timer.Stop();
            _timer.Dispose();
            CloseFluentMenu();
            if (_flyout != null && !_flyout.IsDisposed) _flyout.Close();
            if (_monitorForm != null && !_monitorForm.IsDisposed) _monitorForm.Close();
            if (_logForm != null && !_logForm.IsDisposed) _logForm.Close();
            _tray.Visible = false;
            _tray.Dispose();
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
            FluentNative.TryEnablePerMonitorDpiV2();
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
