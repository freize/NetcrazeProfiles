using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NetcrazeProfiles
{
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
                        if (cfg.AuthMode == null) cfg.AuthMode = "";
                        if (cfg.DetectedFirmware == null) cfg.DetectedFirmware = "";
                        if (cfg.AuthScheme == null) cfg.AuthScheme = "";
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

    public class AuthGuardException : InvalidOperationException
    {
        public TimeSpan Remaining { get; private set; }
        public bool IsModeMismatch { get; private set; }
        public string RecommendedMode { get; private set; }

        public AuthGuardException(string message, TimeSpan remaining, bool isModeMismatch, string recommendedMode)
            : base(message)
        {
            Remaining = remaining;
            IsModeMismatch = isModeMismatch;
            RecommendedMode = recommendedMode ?? "";
        }
    }

    public class RouterAuthProbeResult
    {
        public bool Ok { get; set; }
        public string RecommendedMode { get; set; } // "token", "password", or ""
        public string AuthScheme { get; set; }      // "ndw4", "ndw2", "ndw4+ndw2", "open", ""
        public string FirmwareVersion { get; set; } // e.g. "5.2.1" if known
        public bool SupportsNdw4 { get; set; }
        public bool SupportsNdw2 { get; set; }
        public bool AccessBlocked { get; set; }
        public bool SuspectedIpBan { get; set; }
        public bool InCooldown { get; set; }
        public TimeSpan CooldownRemaining { get; set; }
        public int HttpStatus { get; set; }
        public string Message { get; set; }

        public RouterAuthProbeResult()
        {
            RecommendedMode = "";
            AuthScheme = "";
            FirmwareVersion = "";
            Message = "";
        }
    }

    /// <summary>
    /// Client-side anti-lockout guard for KeeneticOS / Netcraze routers.
    /// Router default brute-force ban: 5 failed attempts in 3 minutes -> 15 min IP ban.
    /// Stops strictly earlier (3 failures / 3 min) and blocks repeating unchanged bad credentials.
    /// </summary>
    public static class AuthGuard
    {
        public const int MaxFailuresPerWindow = 3;
        public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(3);
        public static readonly TimeSpan LockoutCooldown = TimeSpan.FromMinutes(3);
        public static readonly TimeSpan SameCredCooldown = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan MinProbeInterval = TimeSpan.FromSeconds(2);

        private class HostAuthState
        {
            public readonly List<DateTime> Failures = new List<DateTime>();
            public DateTime LockoutUntilUtc = DateTime.MinValue;
            public DateTime LastFailedAtUtc = DateTime.MinValue;
            public string LastFailedMode = "";
            public string LastFailedCredHash = "";
            public DateTime LastProbeUtc = DateTime.MinValue;
        }

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, HostAuthState> States = new Dictionary<string, HostAuthState>(StringComparer.OrdinalIgnoreCase);

        public static string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "";
            string trimmed = url.Trim().TrimEnd('/');
            Uri u;
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out u))
            {
                string scheme = (u.Scheme ?? "").ToLowerInvariant();
                string host = (u.Host ?? "").ToLowerInvariant();
                string port = u.IsDefaultPort ? "" : ":" + u.Port.ToString(CultureInfo.InvariantCulture);
                string path = (u.AbsolutePath ?? "").TrimEnd('/');
                return scheme + "://" + host + port + path;
            }
            return trimmed.ToLowerInvariant();
        }

        public static bool IsValidRouterUrl(string url, out string error)
        {
            error = "";
            string trimmed = (url ?? "").Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                error = L.T("Router URL is empty.", "URL роутера не задан.");
                return false;
            }
            Uri u;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out u) ||
                (!string.Equals(u.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(u.Scheme, "https", StringComparison.OrdinalIgnoreCase)) ||
                string.IsNullOrWhiteSpace(u.Host))
            {
                error = L.T(
                    "Invalid router URL. Use https://... or http://...",
                    "Некорректный URL роутера. Укажите https://... или http://...");
                return false;
            }
            return true;
        }

        public static bool IsHttps(string url)
        {
            Uri u;
            return Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u) &&
                   string.Equals(u.Scheme, "https", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsLoopbackHttp(string url)
        {
            Uri u;
            if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u)) return false;
            if (!string.Equals(u.Scheme, "http", StringComparison.OrdinalIgnoreCase)) return false;
            string host = (u.Host ?? "").ToLowerInvariant();
            return host == "127.0.0.1" || host == "localhost" || host == "::1";
        }

        public static bool IsTokenTransportSafe(string url)
        {
            return IsHttps(url) || IsLoopbackHttp(url);
        }

        public static string ComputeCredFingerprint(string authMode, string login, string password, string token)
        {
            string raw = (authMode ?? "").Trim().ToLowerInvariant() + "\0" +
                         (login ?? "").Trim() + "\0" +
                         (password ?? "") + "\0" +
                         (token ?? "").Trim();
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static HostAuthState GetStateLocked(string key)
        {
            HostAuthState st;
            if (!States.TryGetValue(key, out st))
            {
                st = new HostAuthState();
                States[key] = st;
            }
            DateTime cutoff = DateTime.UtcNow - FailureWindow;
            for (int i = st.Failures.Count - 1; i >= 0; i--)
            {
                if (st.Failures[i] < cutoff) st.Failures.RemoveAt(i);
            }
            return st;
        }

        public static string FormatRemaining(TimeSpan ts)
        {
            if (ts <= TimeSpan.Zero) return "0:00";
            int totalSec = Math.Max(1, (int)Math.Ceiling(ts.TotalSeconds));
            return (totalSec / 60).ToString(CultureInfo.InvariantCulture) + ":" + (totalSec % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public static bool TryCheckAllowed(string url, string authMode, string credHash, out string reason, out TimeSpan remaining)
        {
            reason = "";
            remaining = TimeSpan.Zero;
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return true;

            lock (Sync)
            {
                HostAuthState st = GetStateLocked(key);
                DateTime now = DateTime.UtcNow;

                if (st.LockoutUntilUtc > now)
                {
                    remaining = st.LockoutUntilUtc - now;
                    reason = L.T(
                        "Anti-ban pause active (" + FormatRemaining(remaining) + " left). Too many failed auth attempts — stopped before router's 15-min IP ban.",
                        "Пауза защиты от бана (осталось " + FormatRemaining(remaining) + "). Остановлено до срабатывания 15-мин блокировки роутера.");
                    return false;
                }

                if (!string.IsNullOrEmpty(credHash) &&
                    string.Equals(st.LastFailedCredHash, credHash, StringComparison.Ordinal) &&
                    string.Equals(st.LastFailedMode, authMode ?? "", StringComparison.OrdinalIgnoreCase) &&
                    st.LastFailedAtUtc != DateTime.MinValue)
                {
                    TimeSpan elapsed = now - st.LastFailedAtUtc;
                    if (elapsed < SameCredCooldown)
                    {
                        remaining = SameCredCooldown - elapsed;
                        reason = L.T(
                            "These exact credentials were just rejected. Update them or wait " + FormatRemaining(remaining) + " (anti-ban protection).",
                            "Эти данные только что были отклонены роутером. Измените их или подождите " + FormatRemaining(remaining) + " (защита от бана).");
                        return false;
                    }
                }
                return true;
            }
        }

        public static bool CanProbeNow(string url, out TimeSpan remaining)
        {
            remaining = TimeSpan.Zero;
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return true;

            lock (Sync)
            {
                HostAuthState st = GetStateLocked(key);
                DateTime now = DateTime.UtcNow;
                if (st.LockoutUntilUtc > now)
                {
                    remaining = st.LockoutUntilUtc - now;
                    return false;
                }
                TimeSpan elapsed = now - st.LastProbeUtc;
                if (st.LastProbeUtc != DateTime.MinValue && elapsed < MinProbeInterval)
                {
                    remaining = MinProbeInterval - elapsed;
                    return false;
                }
                st.LastProbeUtc = now;
                return true;
            }
        }

        public static int RecordAuthFailure(string url, string authMode, string credHash, out bool triggeredLockout)
        {
            triggeredLockout = false;
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return 0;

            lock (Sync)
            {
                HostAuthState st = GetStateLocked(key);
                DateTime now = DateTime.UtcNow;
                st.Failures.Add(now);
                st.LastFailedAtUtc = now;
                st.LastFailedMode = authMode ?? "";
                st.LastFailedCredHash = credHash ?? "";
                if (st.Failures.Count >= MaxFailuresPerWindow)
                {
                    st.LockoutUntilUtc = now + LockoutCooldown;
                    triggeredLockout = true;
                }
                return st.Failures.Count;
            }
        }

        public static void RecordSuspectedBan(string url)
        {
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return;

            lock (Sync)
            {
                HostAuthState st = GetStateLocked(key);
                if (st.Failures.Count > 0)
                {
                    st.LockoutUntilUtc = DateTime.UtcNow + LockoutCooldown;
                }
            }
        }

        public static void RecordAuthSuccess(string url)
        {
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return;

            lock (Sync)
            {
                HostAuthState st;
                if (States.TryGetValue(key, out st))
                {
                    st.Failures.Clear();
                    st.LockoutUntilUtc = DateTime.MinValue;
                    st.LastFailedAtUtc = DateTime.MinValue;
                    st.LastFailedMode = "";
                    st.LastFailedCredHash = "";
                }
            }
        }

        public static int GetRecentFailureCount(string url)
        {
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return 0;
            lock (Sync)
            {
                return GetStateLocked(key).Failures.Count;
            }
        }

        public static TimeSpan GetRemainingLockout(string url)
        {
            string key = NormalizeUrl(url);
            if (string.IsNullOrEmpty(key)) return TimeSpan.Zero;
            lock (Sync)
            {
                HostAuthState st = GetStateLocked(key);
                TimeSpan rem = st.LockoutUntilUtc - DateTime.UtcNow;
                return rem > TimeSpan.Zero ? rem : TimeSpan.Zero;
            }
        }

        public static bool IsVersionTokenRequired(string versionText)
        {
            if (string.IsNullOrWhiteSpace(versionText)) return false;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(versionText, @"(\d+)\.(\d+)(?:\.(\d+))?");
            if (!m.Success) return false;
            int maj, min, patch = 0;
            if (!int.TryParse(m.Groups[1].Value, out maj)) return false;
            if (!int.TryParse(m.Groups[2].Value, out min)) return false;
            if (m.Groups[3].Success) int.TryParse(m.Groups[3].Value, out patch);
            if (maj > 5) return true;
            if (maj == 5 && min >= 2) return true;
            if (maj == 5 && min == 1 && patch >= 9) return true;
            return false;
        }
    }

    public class KeeneticRciClient : IDisposable
    {
        private readonly string _baseUrl;
        private readonly string _login;
        private readonly string _password;
        private readonly string _accessToken;
        private readonly string _credFingerprint;
        private readonly HttpClient _http;
        private readonly JavaScriptSerializer _json;
        private readonly SemaphoreSlim _authLock = new SemaphoreSlim(1, 1);
        private DateTime _lastAuthOkUtc = DateTime.MinValue;
        private string _detectedFirmware = "";
        private string _detectedScheme = "";

        public string DetectedFirmware { get { return _detectedFirmware; } }
        public string DetectedScheme { get { return _detectedScheme; } }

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
            _accessToken = (accessToken ?? "").Trim();
            bool tokenMode = !string.IsNullOrEmpty(_accessToken);
            _login = tokenMode ? "" : (login ?? "");
            _password = tokenMode ? "" : (password ?? "");
            _credFingerprint = AuthGuard.ComputeCredFingerprint(tokenMode ? "token" : "password", _login, _password, _accessToken);
            var handler = new HttpClientHandler();
            handler.CookieContainer = new CookieContainer();
            handler.UseCookies = true;
            _http = new HttpClient(handler);
            _http.Timeout = TimeSpan.FromSeconds(8);
            if (tokenMode)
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

        private static string GetJoinedHeaderValue(HttpResponseMessage resp, string name)
        {
            IEnumerable<string> values;
            if (resp.Headers.TryGetValues(name, out values))
            {
                return string.Join(" | ", values.ToArray());
            }
            return "";
        }

        private void TryParseFirmwareFromJson(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            try
            {
                Dictionary<string, object> d = _json.Deserialize<Dictionary<string, object>>(raw);
                if (d == null) return;
                string ver = GetString(d, "release");
                if (string.IsNullOrEmpty(ver)) ver = GetString(d, "title");
                if (!string.IsNullOrEmpty(ver)) _detectedFirmware = ver;
            }
            catch
            {
            }
        }

        /// <summary>
        /// Safe read-only probe (GET /auth with NO credentials and NO X-NDMA-TKN).
        /// Does not consume brute-force lockout attempts on KeeneticOS / Netcraze.
        /// </summary>
        public static async Task<RouterAuthProbeResult> ProbeRouterAuthAsync(string baseUrl)
        {
            RouterAuthProbeResult res = new RouterAuthProbeResult();
            string urlErr;
            if (!AuthGuard.IsValidRouterUrl(baseUrl, out urlErr))
            {
                res.Message = urlErr;
                return res;
            }
            string cleanUrl = baseUrl.Trim().TrimEnd('/');

            TimeSpan wait;
            if (!AuthGuard.CanProbeNow(cleanUrl, out wait))
            {
                TimeSpan lockRem = AuthGuard.GetRemainingLockout(cleanUrl);
                res.InCooldown = lockRem > TimeSpan.Zero;
                res.CooldownRemaining = lockRem > TimeSpan.Zero ? lockRem : wait;
                res.Message = res.InCooldown
                    ? L.T(
                        "Anti-ban pause (" + AuthGuard.FormatRemaining(lockRem) + " left). Stopped to avoid router IP ban.",
                        "Пауза защиты от бана (осталось " + AuthGuard.FormatRemaining(lockRem) + "). Остановлено во избежание блокировки IP.")
                    : L.T(
                        "Please wait " + AuthGuard.FormatRemaining(wait) + " before probing again.",
                        "Подождите " + AuthGuard.FormatRemaining(wait) + " перед повторной проверкой.");
                return res;
            }

            try
            {
                var handler = new HttpClientHandler();
                handler.UseCookies = false;
                using (HttpClient client = new HttpClient(handler))
                {
                    client.Timeout = TimeSpan.FromSeconds(5);
                    HttpResponseMessage resp = await client.GetAsync(cleanUrl + "/auth");
                    res.HttpStatus = (int)resp.StatusCode;

                    if (resp.StatusCode == HttpStatusCode.OK)
                    {
                        res.Ok = true;
                        res.AuthScheme = "open";
                        // Try reading /rci/show/version only when /auth already answered 200 (e.g. loopback)
                        try
                        {
                            HttpResponseMessage vResp = await client.GetAsync(cleanUrl + "/rci/show/version");
                            if (vResp.StatusCode == HttpStatusCode.OK)
                            {
                                string vRaw = await vResp.Content.ReadAsStringAsync();
                                var js = new JavaScriptSerializer();
                                Dictionary<string, object> vd = js.Deserialize<Dictionary<string, object>>(vRaw);
                                if (vd != null)
                                {
                                    string ver = GetString(vd, "release");
                                    if (string.IsNullOrEmpty(ver)) ver = GetString(vd, "title");
                                    res.FirmwareVersion = ver;
                                }
                            }
                        }
                        catch { }

                        bool needsToken = AuthGuard.IsVersionTokenRequired(res.FirmwareVersion);
                        res.RecommendedMode = needsToken ? "token" : "password";
                        res.Message = string.IsNullOrEmpty(res.FirmwareVersion)
                            ? L.T("Router responded OK without auth prompt.", "Роутер ответил без запроса авторизации.")
                            : L.T("Firmware " + res.FirmwareVersion + " detected.", "Обнаружена прошивка " + res.FirmwareVersion + ".");
                        return res;
                    }

                    string wwwAuth = GetJoinedHeaderValue(resp, "WWW-Authenticate");
                    string realm = GetHeaderValue(resp, "X-NDM-Realm");
                    string challenge = GetHeaderValue(resp, "X-NDM-Challenge");

                    bool hasNdw4 = wwwAuth.IndexOf("x-ndw4-interactive", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool hasNdw2 = wwwAuth.IndexOf("x-ndw2-interactive", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   (!string.IsNullOrEmpty(realm) && !string.IsNullOrEmpty(challenge));

                    res.SupportsNdw4 = hasNdw4;
                    res.SupportsNdw2 = hasNdw2;

                    if (hasNdw4)
                    {
                        res.Ok = true;
                        res.AuthScheme = hasNdw2 ? "ndw4+ndw2" : "ndw4";
                        res.RecommendedMode = "token";
                        res.Message = L.T(
                            "Firmware 5.2+ (x-ndw4) detected — Access Token (X-NDMA-TKN) is required.",
                            "Прошивка 5.2+ (x-ndw4) — требуется токен доступа (X-NDMA-TKN).");
                        return res;
                    }

                    if (hasNdw2)
                    {
                        res.Ok = true;
                        res.AuthScheme = "ndw2";
                        res.RecommendedMode = "password";
                        res.Message = L.T(
                            "Firmware 5.1 or older (x-ndw2) detected — use Login and Password.",
                            "Прошивка до 5.1 (x-ndw2) — используйте логин и пароль.");
                        return res;
                    }

                    if (resp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        res.AccessBlocked = true;
                        res.Message = L.T(
                            "Router denied /auth (HTTP 403). Check RCI/web access rules or HTTPS URL.",
                            "Роутер запретил /auth (HTTP 403). Проверьте права доступа к веб/RCI или HTTPS.");
                        return res;
                    }

                    res.Message = L.T(
                        "Router did not report auth scheme (HTTP " + res.HttpStatus + "). Choose mode manually.",
                        "Роутер не вернул схему входа (HTTP " + res.HttpStatus + "). Выберите режим вручную.");
                    return res;
                }
            }
            catch (TaskCanceledException)
            {
                if (AuthGuard.GetRecentFailureCount(cleanUrl) > 0)
                {
                    AuthGuard.RecordSuspectedBan(cleanUrl);
                    res.SuspectedIpBan = true;
                    res.Message = L.T(
                        "Connection timed out after failed logins — router may have temporarily banned this IP (usually 15 min).",
                        "Таймаут после ошибок входа — возможно, роутер временно заблокировал IP (обычно на 15 мин).");
                }
                else
                {
                    res.Message = L.T(
                        "Router did not respond (timeout). Check URL and port.",
                        "Роутер не ответил (таймаут). Проверьте адрес и порт.");
                }
                return res;
            }
            catch (Exception ex)
            {
                res.Message = L.T("Connection check failed: ", "Ошибка проверки: ") + ex.Message;
                return res;
            }
        }

        private string FormatFailureSuffix(string mode, bool triggeredLockout, int failCount)
        {
            if (triggeredLockout)
            {
                return L.T(
                    "\n\nAnti-ban guard paused auth attempts for 3 min (" + failCount + "/" + AuthGuard.MaxFailuresPerWindow + " failures) to avoid router's 15-min IP ban.",
                    "\n\nЗащита от бана поставила паузу на 3 мин (" + failCount + "/" + AuthGuard.MaxFailuresPerWindow + " ошибок), чтобы роутер не забанил IP на 15 мин.");
            }
            int left = Math.Max(0, AuthGuard.MaxFailuresPerWindow - failCount);
            return L.T(
                "\nAttempts left before anti-ban pause: " + left + ".",
                "\nПопыток до паузы защиты от бана: " + left + ".");
        }

        public Task AuthenticateAsync()
        {
            return AuthenticateInternalAsync(null);
        }

        private async Task AuthenticateInternalAsync(DateTime? skipIfAuthedAfterUtc)
        {
            await _authLock.WaitAsync();
            try
            {
                if (skipIfAuthedAfterUtc.HasValue && _lastAuthOkUtc > skipIfAuthedAfterUtc.Value)
                    return;

                string urlErr;
                if (!AuthGuard.IsValidRouterUrl(_baseUrl, out urlErr))
                    throw new InvalidOperationException(urlErr);

                bool tokenMode = !string.IsNullOrEmpty(_accessToken);
                string modeName = tokenMode ? "token" : "password";

                string guardReason;
                TimeSpan guardWait;
                if (!AuthGuard.TryCheckAllowed(_baseUrl, modeName, _credFingerprint, out guardReason, out guardWait))
                {
                    throw new AuthGuardException(guardReason, guardWait, false, "");
                }

                if (tokenMode)
                {
                    // Pre-flight check: never send X-NDMA-TKN over plain HTTP (except loopback 127.0.0.1 / localhost)
                    if (!AuthGuard.IsTokenTransportSafe(_baseUrl))
                    {
                        throw new InvalidOperationException(L.T(
                            "Refusing to send Access Token (X-NDMA-TKN) over plain HTTP. Use HTTPS (e.g. https://192.168.1.1:8443) or 127.0.0.1:79.",
                            "Токен доступа (X-NDMA-TKN) не отправляется по обычному HTTP. Используйте HTTPS (например, https://192.168.1.1:8443) или 127.0.0.1:79."));
                    }

                    HttpResponseMessage checkResp;
                    try
                    {
                        checkResp = await _http.GetAsync(_baseUrl + "/rci/show/version");
                    }
                    catch (TaskCanceledException)
                    {
                        if (AuthGuard.GetRecentFailureCount(_baseUrl) > 0)
                        {
                            AuthGuard.RecordSuspectedBan(_baseUrl);
                            throw new AuthGuardException(
                                L.T("Router timed out after auth errors — possible temporary IP ban (15 min).",
                                    "Таймаут после ошибок входа — возможен временный бан IP (15 мин)."),
                                AuthGuard.LockoutCooldown, false, "");
                        }
                        throw;
                    }

                    if (checkResp.StatusCode == HttpStatusCode.OK)
                    {
                        string vRaw = await checkResp.Content.ReadAsStringAsync();
                        TryParseFirmwareFromJson(vRaw);
                        _detectedScheme = "token";
                        AuthGuard.RecordAuthSuccess(_baseUrl);
                        _lastAuthOkUtc = DateTime.UtcNow;
                        return;
                    }
                    if (checkResp.StatusCode == HttpStatusCode.Unauthorized || checkResp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        bool locked;
                        int fails = AuthGuard.RecordAuthFailure(_baseUrl, "token", _credFingerprint, out locked);
                        string detail = GetHeaderValue(checkResp, "X-Detail");
                        string extra = !string.IsNullOrEmpty(detail) ? "\nX-Detail: " + detail : "";
                        throw new InvalidOperationException(L.T(
                            "Access token (X-NDMA-TKN) rejected by router (HTTP " + (int)checkResp.StatusCode + ").",
                            "Токен доступа (X-NDMA-TKN) отклонён роутером (HTTP " + (int)checkResp.StatusCode + ").")
                            + extra + FormatFailureSuffix("token", locked, fails));
                    }
                    throw new InvalidOperationException(L.T(
                        "Token check failed (HTTP " + (int)checkResp.StatusCode + ").",
                        "Ошибка проверки токена (HTTP " + (int)checkResp.StatusCode + ")."));
                }

                // Password mode (x-ndw2-interactive)
                if (string.IsNullOrWhiteSpace(_login) || string.IsNullOrEmpty(_password))
                {
                    throw new InvalidOperationException(L.T(
                        "Enter login and password.",
                        "Введите логин и пароль."));
                }

                HttpResponseMessage getResp;
                try
                {
                    getResp = await _http.GetAsync(_baseUrl + "/auth");
                }
                catch (TaskCanceledException)
                {
                    if (AuthGuard.GetRecentFailureCount(_baseUrl) > 0)
                    {
                        AuthGuard.RecordSuspectedBan(_baseUrl);
                        throw new AuthGuardException(
                            L.T("Router timed out after auth errors — possible temporary IP ban (15 min).",
                                "Таймаут после ошибок входа — возможен временный бан IP (15 мин)."),
                            AuthGuard.LockoutCooldown, false, "");
                    }
                    throw;
                }

                if (getResp.StatusCode == HttpStatusCode.OK)
                {
                    AuthGuard.RecordAuthSuccess(_baseUrl);
                    _lastAuthOkUtc = DateTime.UtcNow;
                    return;
                }

                string realm = GetHeaderValue(getResp, "X-NDM-Realm");
                string challenge = GetHeaderValue(getResp, "X-NDM-Challenge");
                string wwwAuth = GetJoinedHeaderValue(getResp, "WWW-Authenticate");
                bool hasNdw4 = wwwAuth.IndexOf("x-ndw4-interactive", StringComparison.OrdinalIgnoreCase) >= 0;
                bool hasNdw2 = wwwAuth.IndexOf("x-ndw2-interactive", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (!string.IsNullOrEmpty(realm) && !string.IsNullOrEmpty(challenge));

                if (hasNdw4) _detectedScheme = hasNdw2 ? "ndw4+ndw2" : "ndw4";
                else if (hasNdw2) _detectedScheme = "ndw2";

                // Strict anti-ban: never POST legacy ndw2 hash if firmware only offers x-ndw4-interactive!
                if (hasNdw4 && !hasNdw2)
                {
                    throw new AuthGuardException(
                        L.T("Router firmware 5.2+ requires an Access Token (X-NDMA-TKN) over HTTPS. Login/password request was NOT sent to prevent an IP ban.",
                            "Прошивка 5.2+ требует токен доступа (X-NDMA-TKN) по HTTPS. Запрос с паролем НЕ отправлен, чтобы избежать бана IP."),
                        TimeSpan.Zero, true, "token");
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
                    bool locked;
                    int fails = AuthGuard.RecordAuthFailure(_baseUrl, "password", _credFingerprint, out locked);
                    if (hasNdw4)
                    {
                        throw new AuthGuardException(
                            L.T("Router (5.2+ / x-ndw4) rejected login/password (HTTP " + (int)postResp.StatusCode + "). Switch to Access Token (X-NDMA-TKN) over HTTPS.",
                                "Роутер (5.2+ / x-ndw4) отклонил логин и пароль (HTTP " + (int)postResp.StatusCode + "). Перейдите на токен доступа (X-NDMA-TKN) по HTTPS.")
                                + FormatFailureSuffix("password", locked, fails),
                            locked ? AuthGuard.LockoutCooldown : TimeSpan.Zero, true, "token");
                    }
                    throw new InvalidOperationException(L.T(
                        "Router authentication failed (HTTP " + (int)postResp.StatusCode + "). Check login and password.",
                        "Ошибка авторизации на роутере (HTTP " + (int)postResp.StatusCode + "). Проверьте логин и пароль.")
                        + FormatFailureSuffix("password", locked, fails));
                }

                AuthGuard.RecordAuthSuccess(_baseUrl);
                _lastAuthOkUtc = DateTime.UtcNow;
            }
            finally
            {
                _authLock.Release();
            }
        }

        public async Task<string> FetchFirmwareVersionSafeAsync()
        {
            if (!string.IsNullOrEmpty(_detectedFirmware)) return _detectedFirmware;
            try
            {
                string raw = await GetJsonAsync("/rci/show/version");
                TryParseFirmwareFromJson(raw);
            }
            catch
            {
            }
            return _detectedFirmware;
        }

        private Task ReauthenticateOnceIfStaleAsync(DateTime authBefore)
        {
            if (AuthGuard.GetRecentFailureCount(_baseUrl) > 0)
            {
                string reason;
                TimeSpan rem;
                if (!AuthGuard.TryCheckAllowed(_baseUrl, string.IsNullOrEmpty(_accessToken) ? "password" : "token", _credFingerprint, out reason, out rem))
                    throw new AuthGuardException(reason, rem, false, "");
                throw new AuthGuardException(
                    L.T("Stopped automatic re-login after previous auth error (anti-ban protection).",
                        "Автоповтор входа остановлен после ошибки авторизации (защита от бана)."),
                    TimeSpan.Zero, false, "");
            }
            return AuthenticateInternalAsync(authBefore);
        }

        private async Task<string> GetJsonAsync(string path)
        {
            DateTime authBefore = _lastAuthOkUtc;
            HttpResponseMessage resp = await _http.GetAsync(_baseUrl + path);
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
            {
                if (!string.IsNullOrEmpty(_accessToken))
                {
                    bool locked;
                    int fails = AuthGuard.RecordAuthFailure(_baseUrl, "token", _credFingerprint, out locked);
                    throw new InvalidOperationException(L.T(
                        "Access token (X-NDMA-TKN) rejected by router (HTTP 401).",
                        "Токен доступа (X-NDMA-TKN) отклонён роутером (HTTP 401).")
                        + FormatFailureSuffix("token", locked, fails));
                }
                await ReauthenticateOnceIfStaleAsync(authBefore);
                resp = await _http.GetAsync(_baseUrl + path);
            }
            else if (resp.StatusCode == HttpStatusCode.Forbidden && !string.IsNullOrEmpty(_accessToken))
            {
                bool locked;
                int fails = AuthGuard.RecordAuthFailure(_baseUrl, "token", _credFingerprint, out locked);
                throw new InvalidOperationException(L.T(
                    "Access token (X-NDMA-TKN) denied by router (HTTP 403).",
                    "Токен доступа (X-NDMA-TKN) запрещён роутером (HTTP 403).")
                    + FormatFailureSuffix("token", locked, fails));
            }
            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("RCI GET " + path + " -> HTTP " + (int)resp.StatusCode);
            }
            return await resp.Content.ReadAsStringAsync();
        }

        private async Task<string> PostJsonAsync(string path, object payload)
        {
            DateTime authBefore = _lastAuthOkUtc;
            string body = _json.Serialize(payload);
            HttpResponseMessage resp = await _http.PostAsync(_baseUrl + path, new StringContent(body, Encoding.UTF8, "application/json"));
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
            {
                if (!string.IsNullOrEmpty(_accessToken))
                {
                    bool locked;
                    int fails = AuthGuard.RecordAuthFailure(_baseUrl, "token", _credFingerprint, out locked);
                    throw new InvalidOperationException(L.T(
                        "Access token (X-NDMA-TKN) rejected by router (HTTP 401).",
                        "Токен доступа (X-NDMA-TKN) отклонён роутером (HTTP 401).")
                        + FormatFailureSuffix("token", locked, fails));
                }
                await ReauthenticateOnceIfStaleAsync(authBefore);
                resp = await _http.PostAsync(_baseUrl + path, new StringContent(body, Encoding.UTF8, "application/json"));
            }
            else if (resp.StatusCode == HttpStatusCode.Forbidden && !string.IsNullOrEmpty(_accessToken))
            {
                bool locked;
                int fails = AuthGuard.RecordAuthFailure(_baseUrl, "token", _credFingerprint, out locked);
                throw new InvalidOperationException(L.T(
                    "Access token (X-NDMA-TKN) denied by router (HTTP 403).",
                    "Токен доступа (X-NDMA-TKN) запрещён роутером (HTTP 403).")
                    + FormatFailureSuffix("token", locked, fails));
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

            // Fetch interface stats for all connected WANs in parallel (cuts latency ~N× on multi-WAN routers)
            List<WanInfo> connectedWans = new List<WanInfo>();
            List<Task<string>> statTasks = new List<Task<string>>();
            foreach (WanInfo w in list)
            {
                if (!w.Connected) continue;
                connectedWans.Add(w);
                statTasks.Add(FetchInterfaceStatSafeAsync(w.Id));
            }
            if (statTasks.Count > 0)
            {
                string[] statRaws = await Task.WhenAll(statTasks);
                for (int i = 0; i < connectedWans.Count; i++)
                {
                    string statRaw = statRaws[i];
                    if (string.IsNullOrEmpty(statRaw)) continue;
                    try
                    {
                        Dictionary<string, object> sd = _json.Deserialize<Dictionary<string, object>>(statRaw);
                        if (sd != null && !sd.ContainsKey("status"))
                        {
                            bool hasRx, hasTx, hasRxSpd, hasTxSpd;
                            long rxBytes = GetLong(sd, "rxbytes", out hasRx);
                            long txBytes = GetLong(sd, "txbytes", out hasTx);
                            long rxSpd = GetLong(sd, "rxspeed", out hasRxSpd);
                            long txSpd = GetLong(sd, "txspeed", out hasTxSpd);
                            WanInfo wi = connectedWans[i];
                            wi.RxBytes = rxBytes;
                            wi.TxBytes = txBytes;
                            wi.RxSpeedRaw = rxSpd;
                            wi.TxSpeedRaw = txSpd;
                            wi.HasCounters = hasRx && hasTx;
                            wi.HasSpeedHint = hasRxSpd && hasTxSpd;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            list.Sort((a, b) =>
            {
                if (a.IsDefaultGw != b.IsDefaultGw) return a.IsDefaultGw ? -1 : 1;
                if (a.Connected != b.Connected) return a.Connected ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private async Task<string> FetchInterfaceStatSafeAsync(string interfaceId)
        {
            try
            {
                return await GetJsonAsync("/rci/show/interface/stat?name=" + Uri.EscapeDataString(interfaceId));
            }
            catch
            {
                return null;
            }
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

        public async Task<GuestWifiState> GetGuestWifiStateAsync()
        {
            GuestWifiState st = new GuestWifiState();
            string raw = await GetJsonAsync("/rci/show/interface");
            Dictionary<string, object> dict = _json.Deserialize<Dictionary<string, object>>(raw);
            if (dict == null) return st;

            string bestId = "";
            Dictionary<string, object> bestObj = null;
            int bestScore = -1;

            foreach (KeyValuePair<string, object> kv in dict)
            {
                string id = kv.Key;
                if (string.IsNullOrWhiteSpace(id) || id.Equals("status", StringComparison.OrdinalIgnoreCase)) continue;
                Dictionary<string, object> d = kv.Value as Dictionary<string, object>;
                if (d == null) continue;

                string desc = GetString(d, "description");
                string type = GetString(d, "type");
                bool isAp = type.IndexOf("AccessPoint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            id.IndexOf("AccessPoint", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isGuestWord = id.IndexOf("Guest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   desc.IndexOf("guest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   desc.IndexOf("гост", StringComparison.OrdinalIgnoreCase) >= 0;

                int score = -1;
                if (string.Equals(id, "WifiMaster0/AccessPoint1", StringComparison.OrdinalIgnoreCase) && (isGuestWord || desc.Length > 0)) score = 100;
                else if (isAp && isGuestWord) score = 95;
                else if (string.Equals(id, "GuestWiFi", StringComparison.OrdinalIgnoreCase)) score = 90;
                else if (string.Equals(id, "WifiMaster0/AccessPoint1", StringComparison.OrdinalIgnoreCase)) score = 70;
                else if (isGuestWord && type.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0) score = 60;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestId = id;
                    bestObj = d;
                }
            }

            if (bestObj != null && !string.IsNullOrEmpty(bestId))
            {
                st.Available = true;
                st.InterfaceId = bestId;
                string desc = GetString(bestObj, "description");
                st.Name = string.IsNullOrWhiteSpace(desc) ? bestId : desc;
                string state = GetString(bestObj, "state");
                string link = GetString(bestObj, "link");
                st.Enabled = string.Equals(state, "up", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(link, "up", StringComparison.OrdinalIgnoreCase) ||
                             GetBool(bestObj, "up");
            }
            return st;
        }

        public async Task SetGuestWifiAsync(string interfaceId, bool enabled, bool saveConfig)
        {
            if (string.IsNullOrWhiteSpace(interfaceId)) return;
            Dictionary<string, object> upObj = new Dictionary<string, object>();
            upObj["up"] = enabled;
            Dictionary<string, object> body = new Dictionary<string, object>();
            body[interfaceId.Trim()] = upObj;
            string resp = await PostJsonAsync("/rci/interface", body);
            CheckRciStatus(resp);
            if (saveConfig)
            {
                await SaveConfigurationAsync();
            }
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

        public static void DrawCenteredGlyph(Graphics g, string text, string fontName, FontStyle style, float emSizePx, Brush brush, float centerX, float centerY)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                using (FontFamily ff = ResolveFontFamily(fontName))
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddString(text, ff, (int)style, emSizePx, PointF.Empty, StringFormat.GenericTypographic);
                    RectangleF b = gp.GetBounds();
                    if (!b.IsEmpty && b.Width > 0f && b.Height > 0f)
                    {
                        using (Matrix m = new Matrix())
                        {
                            float halfPxOffset = (g.PixelOffsetMode == PixelOffsetMode.HighQuality || g.PixelOffsetMode == PixelOffsetMode.Half) ? 0.5f : 0f;
                            m.Translate(centerX + halfPxOffset - (b.Left + b.Width * 0.5f), centerY + halfPxOffset - (b.Top + b.Height * 0.5f));
                            gp.Transform(m);
                        }
                        g.FillPath(brush, gp);
                        return;
                    }
                }
            }
            catch
            {
            }

            using (Font f = new Font(fontName, emSizePx, style, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, f, brush, new PointF(centerX, centerY), sf);
            }
        }

        private static FontFamily ResolveFontFamily(string fontName)
        {
            if (!string.IsNullOrEmpty(fontName))
            {
                try { return new FontFamily(fontName); } catch { }
            }
            return new FontFamily("Segoe UI");
        }

        public static Icon CreateStatusIcon(Color topColor, Color bottomColor, string letter)
        {
            using (Bitmap bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                Rectangle rect = new Rectangle(2, 2, 27, 27);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 8))
                using (LinearGradientBrush bg = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.ForwardDiagonal))
                using (Pen border = new Pen(Color.FromArgb(90, 255, 255, 255), 1.4f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                }

                float cx = rect.X + rect.Width * 0.5f;
                float cy = rect.Y + rect.Height * 0.5f;
                float fs = (letter != null && letter.Length > 1) ? 12.5f : 15.0f;
                using (Brush shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                using (Brush tb = new SolidBrush(Color.White))
                {
                    DrawCenteredGlyph(g, letter, ThemeHelper.DisplayFontName, FontStyle.Bold, fs, shadow, cx, cy + 1.0f);
                    DrawCenteredGlyph(g, letter, ThemeHelper.DisplayFontName, FontStyle.Bold, fs, tb, cx, cy);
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
                g.Clear(Color.Transparent);

                // Crisp Windows 11 monochrome rounded-square outline
                Rectangle frame = new Rectangle(3, 3, 25, 25);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(frame, 7))
                using (Pen pen = new Pen(strokeCol, 2.2f))
                {
                    g.DrawPath(pen, path);
                }

                // Mathematically centered crisp letter/badge (exact glyph bounds inside the frame)
                float cx = frame.X + frame.Width * 0.5f;
                float cy = frame.Y + frame.Height * 0.5f;
                float fs = txt.Length > 1 ? 13.0f : 16.5f;
                using (Brush tb = new SolidBrush(fg))
                {
                    DrawCenteredGlyph(g, txt, ThemeHelper.DisplayFontName, FontStyle.Bold, fs, tb, cx, cy);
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

}
