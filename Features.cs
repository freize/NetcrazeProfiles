using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public enum LogLevel
    {
        Info,
        Success,
        Warning,
        Error
    }

    public class EventLogEntry
    {
        public DateTime Timestamp { get; set; }
        public LogLevel Level { get; set; }
        public string Message { get; set; }
    }

    public static class EventLog
    {
        private const int MaxEntries = 200;
        private static readonly object Sync = new object();
        private static readonly List<EventLogEntry> Entries = new List<EventLogEntry>();

        public static event Action Changed;

        public static void Add(LogLevel level, string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            EventLogEntry entry = new EventLogEntry
            {
                Timestamp = DateTime.Now,
                Level = level,
                Message = message
            };
            lock (Sync)
            {
                Entries.Add(entry);
                while (Entries.Count > MaxEntries)
                    Entries.RemoveAt(0);
            }
            Action handler = Changed;
            if (handler != null)
            {
                try { handler(); } catch { }
            }
        }

        public static List<EventLogEntry> Snapshot()
        {
            lock (Sync)
            {
                List<EventLogEntry> copy = new List<EventLogEntry>(Entries.Count);
                for (int i = Entries.Count - 1; i >= 0; i--)
                    copy.Add(Entries[i]);
                return copy;
            }
        }

        public static void Clear()
        {
            lock (Sync)
            {
                Entries.Clear();
            }
            Action handler = Changed;
            if (handler != null)
            {
                try { handler(); } catch { }
            }
        }

        public static Color LevelColor(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Success: return Color.FromArgb(16, 185, 129);
                case LogLevel.Warning: return Color.FromArgb(245, 158, 11);
                case LogLevel.Error: return Color.FromArgb(239, 68, 68);
                default: return Color.FromArgb(59, 130, 246);
            }
        }
    }

    public class PolicyStyle
    {
        public string PolicyId { get; set; }
        public string Badge { get; set; }
        public string ColorHex { get; set; }

        public PolicyStyle()
        {
            PolicyId = "";
            Badge = "";
            ColorHex = "";
        }
    }

    public class AutoRule
    {
        public string Processes { get; set; }
        public string PolicyId { get; set; }
        public bool Enabled { get; set; }

        public AutoRule()
        {
            Processes = "";
            PolicyId = "";
            Enabled = true;
        }

        public List<string> GetProcessList()
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(Processes)) return result;
            string[] parts = Processes.Split(new char[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string name = part.Trim().ToLowerInvariant();
                if (name.EndsWith(".exe")) name = name.Substring(0, name.Length - 4);
                if (name.Length > 0 && !result.Contains(name)) result.Add(name);
            }
            return result;
        }
    }

    public class WanInfo
    {
        public string Id { get; set; }
        public string Description { get; set; }
        public string Type { get; set; }
        public string Ip { get; set; }
        public bool Connected { get; set; }
        public bool Link { get; set; }
        public bool IsDefaultGw { get; set; }
        public long RxBytes { get; set; }
        public long TxBytes { get; set; }
        public long RxSpeedRaw { get; set; }
        public long TxSpeedRaw { get; set; }
        public bool HasCounters { get; set; }
        public bool HasSpeedHint { get; set; }

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Description)) return Description;
                return Id ?? "";
            }
        }
    }

    public static class PolicyStyleHelper
    {
        public static readonly string[] Swatches = new string[]
        {
            "#10B981", // Emerald
            "#3B82F6", // Blue
            "#8B5CF6", // Violet
            "#F59E0B", // Amber
            "#EF4444", // Rose
            "#06B6D4", // Cyan
            "#6366F1", // Indigo
            "#64748B"  // Slate
        };

        private static readonly Dictionary<string, Icon> IconCache = new Dictionary<string, Icon>();
        private static readonly object CacheLock = new object();

        public static Color ParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            try
            {
                string s = hex.Trim();
                if (!s.StartsWith("#")) s = "#" + s;
                return ColorTranslator.FromHtml(s);
            }
            catch
            {
                return fallback;
            }
        }

        public static string ToHex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static string ResolveBadge(AppConfig cfg, string policyId, string displayName)
        {
            PolicyStyle st = cfg != null ? cfg.GetStyle(policyId) : null;
            if (st != null && !string.IsNullOrWhiteSpace(st.Badge))
            {
                string b = st.Badge.Trim().ToUpperInvariant();
                return b.Length > 2 ? b.Substring(0, 2) : b;
            }
            if (string.IsNullOrEmpty(policyId)) return "D";
            if (cfg != null && string.Equals(policyId, cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    char ch = char.ToUpperInvariant(displayName.Trim()[0]);
                    if (char.IsLetterOrDigit(ch)) return ch.ToString();
                }
                return "X";
            }
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                char ch = char.ToUpperInvariant(displayName.Trim()[0]);
                if (char.IsLetterOrDigit(ch)) return ch.ToString();
            }
            return "A";
        }

        public static Color ResolveColor(AppConfig cfg, string policyId)
        {
            PolicyStyle st = cfg != null ? cfg.GetStyle(policyId) : null;
            if (st != null && !string.IsNullOrWhiteSpace(st.ColorHex))
                return ParseColor(st.ColorHex, Color.FromArgb(139, 92, 246));

            if (string.IsNullOrEmpty(policyId)) return Color.FromArgb(59, 130, 246);
            if (cfg != null && string.Equals(policyId, cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase))
                return Color.FromArgb(16, 185, 129);
            return Color.FromArgb(139, 92, 246);
        }

        public static Icon GetOrCreateIcon(Color baseColor, string badge)
        {
            string b = string.IsNullOrWhiteSpace(badge) ? "?" : badge.Trim().ToUpperInvariant();
            if (b.Length > 2) b = b.Substring(0, 2);
            string key = ToHex(baseColor) + "|" + b;
            lock (CacheLock)
            {
                Icon existing;
                if (IconCache.TryGetValue(key, out existing)) return existing;
                Color bottom = ThemeHelper.Blend(baseColor, Color.Black, 0.22);
                Icon created = IconFactory.CreateStatusIcon(baseColor, bottom, b);
                IconCache[key] = created;
                return created;
            }
        }

        public static Icon GetOrCreateWin11Icon(string badge, bool darkTaskbar, bool dimmed, bool showCornerDot)
        {
            string b = string.IsNullOrWhiteSpace(badge) ? "?" : badge.Trim().ToUpperInvariant();
            if (b.Length > 2) b = b.Substring(0, 2);
            string key = "W11|" + (darkTaskbar ? "D" : "L") + "|" + (dimmed ? "1" : "0") + "|" + (showCornerDot ? "1" : "0") + "|" + b;
            lock (CacheLock)
            {
                Icon existing;
                if (IconCache.TryGetValue(key, out existing)) return existing;
                Icon created = IconFactory.CreateWin11TrayIcon(b, darkTaskbar, dimmed, showCornerDot);
                IconCache[key] = created;
                return created;
            }
        }

        public static Bitmap CreateBadgeBitmap(Color baseColor, string badge, int size)
        {
            string b = string.IsNullOrWhiteSpace(badge) ? "?" : badge.Trim().ToUpperInvariant();
            if (b.Length > 2) b = b.Substring(0, 2);
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                Rectangle rect = new Rectangle(1, 1, size - 2, size - 2);
                int radius = Math.Max(4, size / 4);
                Color bottom = ThemeHelper.Blend(baseColor, Color.Black, 0.22);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, radius))
                using (LinearGradientBrush bg = new LinearGradientBrush(rect, baseColor, bottom, LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(bg, path);
                }
                float fontSize = b.Length > 1 ? size * 0.40f : size * 0.50f;
                using (Font f = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush tb = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(b, f, tb, new RectangleF(0, 0.5f, size, size), sf);
                }
            }
            return bmp;
        }

        public static void DisposeCache()
        {
            lock (CacheLock)
            {
                foreach (Icon ico in IconCache.Values)
                {
                    try { ico.Dispose(); } catch { }
                }
                IconCache.Clear();
            }
        }
    }

    public sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 0x4E50;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private bool _registered;
        public string ActiveHotkey { get; private set; }
        public event Action Pressed;

        public HotkeyWindow()
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "NetcrazeProfiles_Hotkey";
            CreateHandle(cp);
        }

        public bool Register(string spec)
        {
            Unregister();
            if (string.IsNullOrWhiteSpace(spec))
            {
                ActiveHotkey = "";
                return true;
            }
            uint mods;
            uint vk;
            if (!TryParse(spec, out mods, out vk))
            {
                ActiveHotkey = "";
                return false;
            }
            _registered = RegisterHotKey(Handle, HOTKEY_ID, mods | MOD_NOREPEAT, vk);
            ActiveHotkey = _registered ? spec.Trim() : "";
            return _registered;
        }

        public void Unregister()
        {
            if (_registered && Handle != IntPtr.Zero)
            {
                try { UnregisterHotKey(Handle, HOTKEY_ID); } catch { }
            }
            _registered = false;
            ActiveHotkey = "";
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                Action h = Pressed;
                if (h != null) h();
                return;
            }
            base.WndProc(ref m);
        }

        public static bool TryParse(string spec, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(spec)) return false;

            string[] parts = spec.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string t = raw.Trim();
                string u = t.ToUpperInvariant();
                if (u == "CTRL" || u == "CONTROL") modifiers |= MOD_CONTROL;
                else if (u == "ALT") modifiers |= MOD_ALT;
                else if (u == "SHIFT") modifiers |= MOD_SHIFT;
                else if (u == "WIN" || u == "WINDOWS") modifiers |= MOD_WIN;
                else
                {
                    Keys parsed;
                    if (Enum.TryParse<Keys>(t, true, out parsed) && parsed != Keys.None)
                    {
                        vk = (uint)(parsed & Keys.KeyCode);
                    }
                    else if (u.Length == 1)
                    {
                        char c = u[0];
                        if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                            vk = (uint)c;
                        else
                            return false;
                    }
                    else
                    {
                        return false;
                    }
                }
            }
            return vk != 0;
        }

        public static string FormatKeyEvent(KeyEventArgs e)
        {
            Keys key = e.KeyCode;
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu ||
                key == Keys.LWin || key == Keys.RWin || key == Keys.None)
                return null;

            List<string> parts = new List<string>();
            if (e.Control) parts.Add("Ctrl");
            if (e.Alt) parts.Add("Alt");
            if (e.Shift) parts.Add("Shift");
            parts.Add(key.ToString());
            return string.Join("+", parts.ToArray());
        }

        public void Dispose()
        {
            Unregister();
            if (Handle != IntPtr.Zero)
            {
                try { DestroyHandle(); } catch { }
            }
        }
    }

    public class UpdateCheckResult
    {
        public bool HasUpdate { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseUrl { get; set; }
        public string InstallerUrl { get; set; }
        public string Error { get; set; }
    }

    public static class UpdateChecker
    {
        private const string LatestApiUrl = "https://api.github.com/repos/freize/NetcrazeProfiles/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/freize/NetcrazeProfiles/releases";

        public static Version GetCurrentVersion()
        {
            return Assembly.GetExecutingAssembly().GetName().Version;
        }

        public static async Task<UpdateCheckResult> CheckAsync()
        {
            Version cur = GetCurrentVersion();
            UpdateCheckResult res = new UpdateCheckResult
            {
                CurrentVersion = cur.Major + "." + cur.Minor + "." + cur.Build,
                ReleaseUrl = ReleasesPageUrl
            };

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (HttpClient http = new HttpClient())
                {
                    http.Timeout = TimeSpan.FromSeconds(10);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("NetcrazeProfiles/" + res.CurrentVersion);
                    http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

                    string body = await http.GetStringAsync(LatestApiUrl);
                    JavaScriptSerializer json = new JavaScriptSerializer();
                    Dictionary<string, object> d = json.Deserialize<Dictionary<string, object>>(body);
                    if (d == null || !d.ContainsKey("tag_name"))
                    {
                        res.Error = L.T("Unexpected GitHub response.", "Неожиданный ответ от GitHub.");
                        return res;
                    }

                    string tag = Convert.ToString(d["tag_name"]) ?? "";
                    res.LatestVersion = tag.TrimStart('v', 'V');
                    if (d.ContainsKey("html_url") && d["html_url"] != null)
                        res.ReleaseUrl = Convert.ToString(d["html_url"]);

                    if (d.ContainsKey("assets"))
                    {
                        System.Collections.ArrayList assets = d["assets"] as System.Collections.ArrayList;
                        if (assets != null)
                        {
                            foreach (object item in assets)
                            {
                                Dictionary<string, object> a = item as Dictionary<string, object>;
                                if (a == null) continue;
                                string name = a.ContainsKey("name") ? Convert.ToString(a["name"]) : "";
                                if (name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase) && a.ContainsKey("browser_download_url"))
                                {
                                    res.InstallerUrl = Convert.ToString(a["browser_download_url"]);
                                    break;
                                }
                            }
                        }
                    }

                    Version latest = ParseSimpleVersion(res.LatestVersion);
                    Version currentNorm = new Version(cur.Major, cur.Minor, Math.Max(0, cur.Build));
                    if (latest != null && latest > currentNorm)
                    {
                        res.HasUpdate = true;
                    }
                }
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        private static Version ParseSimpleVersion(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            string clean = s.Trim().TrimStart('v', 'V');
            int dash = clean.IndexOf('-');
            if (dash > 0) clean = clean.Substring(0, dash);
            string[] parts = clean.Split('.');
            if (parts.Length < 2) return null;
            int maj, min, pat = 0;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out maj)) return null;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out min)) return null;
            if (parts.Length >= 3) int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pat);
            return new Version(maj, min, pat);
        }
    }
}
