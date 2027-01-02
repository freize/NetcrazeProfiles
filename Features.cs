using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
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
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float fontSize = b.Length > 1 ? size * 0.42f : size * 0.52f;
                using (Brush tb = new SolidBrush(Color.White))
                {
                    IconFactory.DrawCenteredGlyph(g, b, ThemeHelper.DisplayFontName, FontStyle.Bold, fontSize, tb, rect.X + rect.Width * 0.5f, rect.Y + rect.Height * 0.5f);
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
        public string TagName { get; set; }
        public string ReleaseUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string ExeUrl { get; set; }
        public string ExeSha256Url { get; set; }
        public long ExeSizeBytes { get; set; }
        public string InstallerUrl { get; set; }
        public string InstallerSha256Url { get; set; }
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

        public static string GetCurrentVersionText()
        {
            Version cur = GetCurrentVersion();
            return cur.Major + "." + cur.Minor + "." + Math.Max(0, cur.Build);
        }

        public static async Task<UpdateCheckResult> CheckAsync()
        {
            Version cur = GetCurrentVersion();
            UpdateCheckResult res = new UpdateCheckResult
            {
                CurrentVersion = cur.Major + "." + cur.Minor + "." + Math.Max(0, cur.Build),
                ReleaseUrl = ReleasesPageUrl
            };

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (HttpClient http = CreateHttpClient(res.CurrentVersion, TimeSpan.FromSeconds(10)))
                {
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
                    res.TagName = tag;
                    res.LatestVersion = tag.TrimStart('v', 'V');
                    if (d.ContainsKey("html_url") && d["html_url"] != null)
                        res.ReleaseUrl = Convert.ToString(d["html_url"]);
                    if (d.ContainsKey("body") && d["body"] != null)
                        res.ReleaseNotes = TrimReleaseNotes(Convert.ToString(d["body"]));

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
                                string dlUrl = a.ContainsKey("browser_download_url") ? Convert.ToString(a["browser_download_url"]) : "";
                                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(dlUrl)) continue;

                                if (string.Equals(name, "NetcrazeProfiles.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    res.ExeUrl = dlUrl;
                                    if (a.ContainsKey("size") && a["size"] != null)
                                    {
                                        long sz;
                                        if (long.TryParse(Convert.ToString(a["size"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out sz))
                                            res.ExeSizeBytes = sz;
                                    }
                                }
                                else if (string.Equals(name, "NetcrazeProfiles.exe.sha256", StringComparison.OrdinalIgnoreCase))
                                {
                                    res.ExeSha256Url = dlUrl;
                                }
                                else if (name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    res.InstallerUrl = dlUrl;
                                }
                                else if (name.EndsWith("Setup.exe.sha256", StringComparison.OrdinalIgnoreCase))
                                {
                                    res.InstallerSha256Url = dlUrl;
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

        public static bool IsAllowedDownloadUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            string host = (uri.Host ?? "").ToLowerInvariant();
            return host == "github.com" ||
                   host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase) ||
                   host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        public static async Task<string> DownloadAndApplyUpdateAsync(UpdateCheckResult info)
        {
            if (info == null) return L.T("No update metadata.", "Нет данных об обновлении.");

            string currentExe = Application.ExecutablePath;
            string exeDir = Path.GetDirectoryName(currentExe);
            if (string.IsNullOrEmpty(exeDir)) return L.T("Cannot determine app directory.", "Не удалось определить папку приложения.");

            bool dirWritable = CanWriteDirectory(exeDir);
            bool useExe = dirWritable && !string.IsNullOrEmpty(info.ExeUrl);
            bool useInstaller = !useExe && !string.IsNullOrEmpty(info.InstallerUrl);

            if (!useExe && !useInstaller)
            {
                return L.T("Release does not contain a compatible Windows binary.", "В релизе нет подходящего файла для Windows.");
            }

            string targetUrl = useExe ? info.ExeUrl : info.InstallerUrl;
            string shaUrl = useExe ? info.ExeSha256Url : info.InstallerSha256Url;
            if (!IsAllowedDownloadUrl(targetUrl))
            {
                return L.T("Blocked untrusted download URL.", "Заблокирован недоверенный URL загрузки.");
            }

            string tempPath = useExe
                ? Path.Combine(exeDir, "NetcrazeProfiles.update.exe")
                : Path.Combine(Path.GetTempPath(), "NetcrazeProfiles-Setup-" + SanitizeFilePart(info.LatestVersion) + ".exe");

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (HttpClient http = CreateHttpClient(GetCurrentVersionText(), TimeSpan.FromMinutes(2)))
                {
                    if (File.Exists(tempPath))
                    {
                        try { File.Delete(tempPath); } catch { }
                    }

                    using (HttpResponseMessage resp = await http.GetAsync(targetUrl, HttpCompletionOption.ResponseHeadersRead))
                    {
                        resp.EnsureSuccessStatusCode();
                        if (resp.RequestMessage != null && resp.RequestMessage.RequestUri != null &&
                            !IsAllowedDownloadUrl(resp.RequestMessage.RequestUri.ToString()))
                        {
                            return L.T("Blocked untrusted redirect URL.", "Заблокировано недоверенное перенаправление.");
                        }

                        using (Stream src = await resp.Content.ReadAsStreamAsync())
                        using (FileStream dst = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            await src.CopyToAsync(dst);
                        }
                    }

                    FileInfo fi = new FileInfo(tempPath);
                    if (!fi.Exists || fi.Length < 50 * 1024)
                    {
                        SafeDelete(tempPath);
                        return L.T("Downloaded file is too small or incomplete.", "Скачанный файл слишком мал или повреждён.");
                    }

                    if (!HasMzHeader(tempPath))
                    {
                        SafeDelete(tempPath);
                        return L.T("Downloaded file is not a valid Windows executable.", "Скачанный файл не является исполняемым файлом Windows.");
                    }

                    if (!string.IsNullOrEmpty(shaUrl) && IsAllowedDownloadUrl(shaUrl))
                    {
                        string shaText = await http.GetStringAsync(shaUrl);
                        string expectedHash = ParseSha256Text(shaText);
                        if (!string.IsNullOrEmpty(expectedHash))
                        {
                            string actualHash = ComputeFileSha256(tempPath);
                            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                            {
                                SafeDelete(tempPath);
                                return L.T(
                                    "SHA-256 verification failed. Update aborted.",
                                    "Проверка контрольной суммы SHA-256 не пройдена. Обновление отменено.");
                            }
                        }
                    }
                }

                if (useExe)
                {
                    StartSelfReplaceHelper(Process.GetCurrentProcess().Id, tempPath, currentExe);
                }
                else
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = tempPath,
                        Arguments = "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                        UseShellExecute = true
                    };
                    Process.Start(psi);
                }
                return null;
            }
            catch (Exception ex)
            {
                SafeDelete(tempPath);
                return ex.Message;
            }
        }

        private static void StartSelfReplaceHelper(int targetPid, string newExe, string targetExe)
        {
            string scriptPath = Path.Combine(Path.GetTempPath(), "netcraze-selfupdate-" + targetPid + ".ps1");
            string script =
                "param([int]$TargetPid, [string]$NewExe, [string]$TargetExe)\r\n" +
                "$ErrorActionPreference = 'SilentlyContinue'\r\n" +
                "for ($i = 0; $i -lt 40; $i++) {\r\n" +
                "    $p = Get-Process -Id $TargetPid -ErrorAction SilentlyContinue\r\n" +
                "    if (-not $p) { break }\r\n" +
                "    Start-Sleep -Milliseconds 300\r\n" +
                "}\r\n" +
                "$bak = $TargetExe + '.bak'\r\n" +
                "$swapped = $false\r\n" +
                "for ($i = 0; $i -lt 10; $i++) {\r\n" +
                "    try {\r\n" +
                "        if (Test-Path -LiteralPath $TargetExe) {\r\n" +
                "            Copy-Item -LiteralPath $TargetExe -Destination $bak -Force -ErrorAction Stop\r\n" +
                "        }\r\n" +
                "        Move-Item -LiteralPath $NewExe -Destination $TargetExe -Force -ErrorAction Stop\r\n" +
                "        $swapped = $true\r\n" +
                "        break\r\n" +
                "    } catch {\r\n" +
                "        Start-Sleep -Milliseconds 500\r\n" +
                "    }\r\n" +
                "}\r\n" +
                "if ($swapped) {\r\n" +
                "    $wd = Split-Path -Parent $TargetExe\r\n" +
                "    Start-Process -FilePath $TargetExe -WorkingDirectory $wd\r\n" +
                "}\r\n" +
                "Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue\r\n";

            File.WriteAllText(scriptPath, script, new UTF8Encoding(true));

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath +
                            "\" -TargetPid " + targetPid +
                            " -NewExe \"" + newExe +
                            "\" -TargetExe \"" + targetExe + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi);
        }

        private static HttpClient CreateHttpClient(string versionText, TimeSpan timeout)
        {
            HttpClient http = new HttpClient();
            http.Timeout = timeout;
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NetcrazeProfiles/" + (versionText ?? "1.0.0"));
            return http;
        }

        private static bool CanWriteDirectory(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".ncp-write-test-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool HasMzHeader(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (fs.Length < 2) return false;
                int b0 = fs.ReadByte();
                int b1 = fs.ReadByte();
                return b0 == 0x4D && b1 == 0x5A;
            }
        }

        private static string ParseSha256Text(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string trimmed = text.Trim();
            string[] parts = trimmed.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return null;
            string candidate = parts[0].Trim();
            if (candidate.Length != 64) return null;
            for (int i = 0; i < candidate.Length; i++)
            {
                char c = candidate[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex) return null;
            }
            return candidate.ToLowerInvariant();
        }

        private static string ComputeFileSha256(string path)
        {
            using (SHA256Managed sha = new SHA256Managed())
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static void SafeDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }

        private static string SanitizeFilePart(string s)
        {
            if (string.IsNullOrEmpty(s)) return "latest";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')
                    sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "latest";
        }

        private static string TrimReleaseNotes(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return "";
            string clean = body.Trim().Replace("\r\n", "\n");
            if (clean.Length > 360) clean = clean.Substring(0, 357).TrimEnd() + "...";
            return clean;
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

    public class GuestWifiState
    {
        public bool Available { get; set; }
        public bool Enabled { get; set; }
        public string InterfaceId { get; set; }
        public string Name { get; set; }

        public GuestWifiState()
        {
            InterfaceId = "";
            Name = "";
        }
    }

    public static class DiagnosticReport
    {
        public static string Build(
            AppConfig cfg,
            SystemStatsTracker sys,
            PingTracker netPing,
            PingTracker gwPing,
            List<WanInfo> wans,
            List<PolicyInfo> policies,
            GuestWifiState guestWifi,
            bool statusOk,
            bool authPaused,
            bool awayMode,
            bool failoverActive)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== Netcraze Profiles Diagnostic Report ===");
            sb.AppendLine("Generated: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC");
            sb.AppendLine("App version: v" + UpdateChecker.GetCurrentVersionText());
            sb.AppendLine("OS: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " (x64)" : " (x86)"));
            sb.AppendLine("CLR: " + Environment.Version.ToString());
            sb.AppendLine();

            if (cfg != null)
            {
                sb.AppendLine("[Connection]");
                sb.AppendLine("Router: " + SanitizeRouterUrl(cfg.RouterUrl));
                sb.AppendLine("Auth mode: " + cfg.GetEffectiveAuthMode());
                sb.AppendLine("Detected scheme: " + (string.IsNullOrEmpty(cfg.AuthScheme) ? "unknown" : cfg.AuthScheme));
                sb.AppendLine("Detected firmware: " + (string.IsNullOrEmpty(cfg.DetectedFirmware) ? "unknown" : cfg.DetectedFirmware));
                sb.AppendLine("Status OK: " + statusOk + " | Auth paused: " + authPaused + " | Away: " + awayMode + " | Failover: " + failoverActive);
                sb.AppendLine("Home network only: " + cfg.HomeNetworkOnly + " | Poll: " + cfg.PollIntervalSec + "s");
                sb.AppendLine("Auto-switch: " + cfg.AutoSwitchEnabled + " | High-ping alert: " + cfg.HighPingAlertMs + "ms | Mini widget: " + cfg.MiniWidgetEnabled);
                sb.AppendLine("Scenes count: " + (cfg.Scenes != null ? cfg.Scenes.Count : 0));
                sb.AppendLine();
            }

            if (netPing != null)
            {
                PingStats ps = netPing.GetStats(DateTime.UtcNow, TimeSpan.FromMinutes(5));
                sb.AppendLine("[Ping - Internet (" + (cfg != null && !string.IsNullOrEmpty(cfg.PingHost) ? cfg.PingHost : "1.1.1.1") + ", 5m)]");
                if (ps.TotalSamples > 0)
                    sb.AppendLine("samples=" + ps.TotalSamples + " min=" + ps.MinMs + "ms avg=" + ps.AvgMs + "ms max=" + ps.MaxMs + "ms jitter=" + ps.JitterMs + "ms loss=" + ps.LossPct.ToString("0.0", CultureInfo.InvariantCulture) + "%");
                else
                    sb.AppendLine("no samples");
            }
            if (gwPing != null)
            {
                PingStats gs = gwPing.GetStats(DateTime.UtcNow, TimeSpan.FromMinutes(5));
                sb.AppendLine("[Ping - Router Gateway (5m)]");
                if (gs.TotalSamples > 0)
                    sb.AppendLine("samples=" + gs.TotalSamples + " min=" + gs.MinMs + "ms avg=" + gs.AvgMs + "ms max=" + gs.MaxMs + "ms jitter=" + gs.JitterMs + "ms loss=" + gs.LossPct.ToString("0.0", CultureInfo.InvariantCulture) + "%");
                else
                    sb.AppendLine("no samples");
            }
            if (sys != null && sys.HasData)
            {
                sb.AppendLine();
                sb.AppendLine("[Router System]");
                sb.AppendLine("Model: " + (string.IsNullOrEmpty(sys.Model) ? "unknown" : sys.Model));
                sb.AppendLine("CPU: " + sys.CpuPct.ToString("0.0", CultureInfo.InvariantCulture) + "% | RAM: " + sys.RamPct.ToString("0.0", CultureInfo.InvariantCulture) + "% | Uptime: " + TelemetryFormat.FormatUptime(sys.UptimeSec));
            }
            if (guestWifi != null && guestWifi.Available)
            {
                sb.AppendLine("Guest Wi-Fi: " + guestWifi.InterfaceId + " (" + (guestWifi.Enabled ? "ON" : "OFF") + ")");
            }

            if (wans != null && wans.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("[WAN Interfaces]");
                for (int i = 0; i < wans.Count; i++)
                {
                    WanInfo w = wans[i];
                    if (w == null) continue;
                    sb.AppendLine("- " + w.Id + " (" + w.Type + "): connected=" + w.Connected + " link=" + w.Link + " gw=" + w.IsDefaultGw + " ip=" + MaskIp(w.Ip));
                }
            }

            if (policies != null)
            {
                sb.AppendLine();
                sb.AppendLine("[Policies: " + (policies.Count + 1) + "]");
                sb.AppendLine("- (default)");
                for (int i = 0; i < policies.Count; i++)
                {
                    if (policies[i] != null)
                        sb.AppendLine("- " + policies[i].Id + " (" + policies[i].DisplayName + ")");
                }
            }

            sb.AppendLine();
            sb.AppendLine("[Recent Event Log (last 25, sanitized)]");
            List<EventLogEntry> entries = EventLog.Snapshot();
            int start = Math.Max(0, entries.Count - 25);
            for (int i = start; i < entries.Count; i++)
            {
                EventLogEntry e = entries[i];
                sb.AppendLine(e.Timestamp.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " [" + e.Level + "] " + SanitizeLogLine(e.Message));
            }
            sb.AppendLine("=== End of Report (no tokens/passwords included) ===");
            return sb.ToString();
        }

        private static string SanitizeRouterUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "(not set)";
            try
            {
                Uri u = new Uri(url.Trim());
                string portPart = u.IsDefaultPort ? "" : (":" + u.Port);
                return u.Scheme + "://" + u.Host + portPart;
            }
            catch
            {
                return "(invalid url)";
            }
        }

        public static string MaskIp(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return "none";
            string s = ip.Trim();
            string[] parts = s.Split('.');
            if (parts.Length == 4)
            {
                return parts[0] + "." + parts[1] + ".x.x";
            }
            if (s.Contains(":"))
            {
                int colon = s.IndexOf(':');
                return s.Substring(0, Math.Min(s.Length, colon + 5)) + "::xxxx";
            }
            return "(masked)";
        }

        public static string SanitizeLogLine(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return "";
            string s = msg;
            s = System.Text.RegularExpressions.Regex.Replace(
                s,
                @"(?i)(X-NDMA-TKN|token|password|passwd|secret|cookie|authorization)\s*[:=]\s*\S+",
                "$1=[REDACTED]");
            s = System.Text.RegularExpressions.Regex.Replace(
                s,
                @"\b[A-Za-z0-9+/_\-]{32,}\b",
                "[REDACTED]");
            return s;
        }
    }
}
