using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Reflection;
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

        public AppConfig()
        {
            RouterUrl = "http://192.168.2.1:81";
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
                        if (string.IsNullOrWhiteSpace(cfg.RouterUrl)) cfg.RouterUrl = "http://192.168.2.1:81";
                        if (cfg.PollIntervalSec < 2) cfg.PollIntervalSec = 5;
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
                if (!string.IsNullOrWhiteSpace(Description) && !string.Equals(Description, Id, StringComparison.OrdinalIgnoreCase))
                    return Description + " (" + Id + ")";
                return Id;
            }
        }

        public override string ToString()
        {
            return DisplayName;
        }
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

        public override string ToString()
        {
            return DisplayName;
        }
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
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
                return ToLowerHex(hash);
            }
        }

        private static string HexSha256(string input)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                return ToLowerHex(hash);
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
                if (string.IsNullOrEmpty(_baseUrl)) throw new InvalidOperationException("URL роутера не задан");
                if (!string.IsNullOrEmpty(_accessToken))
                {
                    HttpResponseMessage checkResp = await _http.GetAsync(_baseUrl + "/rci/show/version");
                    if (checkResp.StatusCode == HttpStatusCode.OK) return;
                    if (checkResp.StatusCode == HttpStatusCode.Unauthorized || checkResp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        string detail = GetHeaderValue(checkResp, "X-Detail");
                        string extra = _baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                                       _baseUrl.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) < 0
                            ? "\n\nВАЖНО: KeeneticOS / Netcraze разрешает X-NDMA-TKN ТОЛЬКО по HTTPS (например, https://192.168.2.1:8443) или по HTTP на 127.0.0.1:79!"
                            : "";
                        if (!string.IsNullOrEmpty(detail)) extra = "\nX-Detail: " + detail + extra;
                        throw new InvalidOperationException("Токен доступа (X-NDMA-TKN) отклонён роутером (HTTP " + (int)checkResp.StatusCode + ")." + extra);
                    }
                    throw new InvalidOperationException("Ошибка проверки токена (HTTP " + (int)checkResp.StatusCode + ").");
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
                    throw new InvalidOperationException("Роутер не вернул заголовки авторизации RCI (HTTP " + (int)getResp.StatusCode + ")");
                }

                string md5 = HexMd5(_login + ":" + realm + ":" + _password);
                string hashed = HexSha256(challenge + md5);

                var payload = new Dictionary<string, string>();
                payload["login"] = _login;
                payload["password"] = hashed;
                string body = _json.Serialize(payload);
                HttpContent content = new StringContent(body, Encoding.UTF8, "application/json");
                HttpResponseMessage postResp = await _http.PostAsync(_baseUrl + "/auth", content);
                if (postResp.StatusCode != HttpStatusCode.OK)
                {
                    if (wwwAuth.IndexOf("x-ndw4-interactive", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new InvalidOperationException("Роутер (Netcraze / KeeneticOS 5.2+) требует токен доступа (X-NDMA-TKN) или x-ndw4-interactive (HTTP " + (int)postResp.StatusCode + ").\n\nСоздайте токен в веб-интерфейсе:\nУправление -> Пользователи и доступ -> Токены доступа\nи вставьте его в поле «Токен доступа».");
                    }
                    throw new InvalidOperationException("Ошибка авторизации на роутере (HTTP " + (int)postResp.StatusCode + "). Проверьте логин и пароль.");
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
            HttpResponseMessage resp = await _http.PostAsync(
                _baseUrl + path,
                new StringContent(body, Encoding.UTF8, "application/json"));
            if (resp.StatusCode == HttpStatusCode.Unauthorized && string.IsNullOrEmpty(_accessToken))
            {
                await AuthenticateAsync();
                resp = await _http.PostAsync(
                    _baseUrl + path,
                    new StringContent(body, Encoding.UTF8, "application/json"));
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
                if (pdict != null)
                {
                    desc = GetString(pdict, "description");
                }
                PolicyInfo info = new PolicyInfo();
                info.Id = id;
                info.Description = desc;
                list.Add(info);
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
                        HostInfo hi = new HostInfo();
                        hi.Mac = mac;
                        hi.Ip = GetString(h, "ip");
                        hi.Name = name;
                        hi.Policy = ExtractPolicyString(h.ContainsKey("policy") ? h["policy"] : null);
                        hi.Active = GetBool(h, "active");
                        hi.Registered = GetBool(h, "registered");
                        map[mac] = hi;
                    }
                }
            }

            // Overlay exact policy bindings from /rci/ip/hotspot/host if available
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
                            HostInfo hi = new HostInfo();
                            hi.Mac = mac;
                            hi.Name = GetString(h, "name");
                            hi.Policy = policy;
                            hi.Registered = true;
                            map[mac] = hi;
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
            if (string.IsNullOrEmpty(normMac)) throw new InvalidOperationException("MAC-адрес устройства не задан");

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
                await PostJsonAsync("/rci/system/configuration/save", new Dictionary<string, object>());
            }

            // Read back to verify effective policy
            List<HostInfo> hosts = await GetHostsAsync();
            foreach (HostInfo h in hosts)
            {
                if (string.Equals(h.Mac, normMac, StringComparison.OrdinalIgnoreCase))
                {
                    return h.Policy ?? "";
                }
            }
            return policyIdOrEmpty ?? "";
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
                                string msg = GetString(st, "message");
                                throw new InvalidOperationException("RCI ошибка: " + msg);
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
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon CreateBadgeIcon(Color bg, Color border, string letter)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (Brush b = new SolidBrush(bg))
                using (Pen p = new Pen(border, 2f))
                {
                    g.FillEllipse(b, 2, 2, 27, 27);
                    g.DrawEllipse(p, 2, 2, 27, 27);
                }

                using (Font f = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush tb = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(letter, f, tb, new RectangleF(1, 2, 30, 29), sf);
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
        private ComboBox _cmbPolicy;
        private ComboBox _cmbDevice;
        private Button _btnLoad;
        private Label _lblLoadStatus;
        private CheckBox _chkAuto;
        private CheckBox _chkSaveRouter;
        private CheckBox _chkNotify;
        private TextBox _txtProcesses;
        private NumericUpDown _numPoll;
        private Button _btnOk;
        private Button _btnCancel;

        private readonly AppConfig _cfg;
        private List<PolicyInfo> _policies = new List<PolicyInfo>();
        private List<HostInfo> _hosts = new List<HostInfo>();

        public SettingsForm(AppConfig cfg)
        {
            _cfg = cfg;
            Text = "Netcraze Profiles — Настройки";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(490, 482);
            Font = new Font("Segoe UI", 9f);
            BuildUi();
            LoadFromConfig();
        }

        private void BuildUi()
        {
            int labelX = 16;
            int inputX = 160;
            int inputW = 310;
            int y = 16;

            Controls.Add(MakeLabel("URL роутера (RCI):", labelX, y + 3));
            _txtUrl = new TextBox { Left = inputX, Top = y, Width = inputW };
            Controls.Add(_txtUrl);
            y += 30;

            Controls.Add(MakeLabel("Токен (X-NDMA-TKN):", labelX, y + 3));
            _txtToken = new TextBox { Left = inputX, Top = y, Width = inputW, UseSystemPasswordChar = true };
            Controls.Add(_txtToken);
            y += 30;

            Controls.Add(MakeLabel("или Логин:", labelX, y + 3));
            _txtLogin = new TextBox { Left = inputX, Top = y, Width = inputW };
            Controls.Add(_txtLogin);
            y += 30;

            Controls.Add(MakeLabel("и Пароль:", labelX, y + 3));
            _txtPassword = new TextBox { Left = inputX, Top = y, Width = inputW, UseSystemPasswordChar = true };
            Controls.Add(_txtPassword);
            y += 32;

            _btnLoad = new Button { Text = "Загрузить с роутера", Left = inputX, Top = y, Width = 160, Height = 26 };
            _btnLoad.Click += async (s, e) => await LoadFromRouterAsync();
            Controls.Add(_btnLoad);

            _lblLoadStatus = new Label { Left = inputX + 168, Top = y + 5, Width = 148, Height = 20, ForeColor = Color.DimGray };
            Controls.Add(_lblLoadStatus);
            y += 34;

            Controls.Add(MakeLabel("Политика XKeen:", labelX, y + 3));
            _cmbPolicy = new ComboBox { Left = inputX, Top = y, Width = inputW, DropDownStyle = ComboBoxStyle.DropDown };
            Controls.Add(_cmbPolicy);
            y += 30;

            Controls.Add(MakeLabel("Основное устройство:", labelX, y + 3));
            _cmbDevice = new ComboBox { Left = inputX, Top = y, Width = inputW, DropDownStyle = ComboBoxStyle.DropDown };
            Controls.Add(_cmbDevice);
            y += 34;

            _chkAuto = new CheckBox
            {
                Text = "Авто-переключение на Default при запуске P2P/торрент-приложений",
                Left = labelX,
                Top = y,
                Width = 454
            };
            Controls.Add(_chkAuto);
            y += 26;

            Controls.Add(MakeLabel("Процессы (через ,):", labelX, y + 3));
            _txtProcesses = new TextBox { Left = inputX, Top = y, Width = inputW, Height = 46, Multiline = true };
            Controls.Add(_txtProcesses);
            y += 54;

            Controls.Add(MakeLabel("Интервал проверки (с):", labelX, y + 3));
            _numPoll = new NumericUpDown { Left = inputX, Top = y, Width = 70, Minimum = 2, Maximum = 60, Value = 5 };
            Controls.Add(_numPoll);
            y += 32;

            _chkSaveRouter = new CheckBox
            {
                Text = "Сохранять конфиг на роутере (system configuration save)",
                Left = labelX,
                Top = y,
                Width = 454
            };
            Controls.Add(_chkSaveRouter);
            y += 24;

            _chkNotify = new CheckBox
            {
                Text = "Показывать уведомления при переключении",
                Left = labelX,
                Top = y,
                Width = 454
            };
            Controls.Add(_chkNotify);
            y += 34;

            Label note = new Label
            {
                Text = "Рекомендуется токен (Управление -> Пользователи и доступ -> Токены). Токен и пароль шифруются через DPAPI.",
                Left = labelX,
                Top = y,
                Width = 454,
                Height = 28,
                ForeColor = Color.DimGray,
                Font = new Font("Segoe UI", 8f)
            };
            Controls.Add(note);
            y += 36;

            _btnOk = new Button { Text = "Сохранить", Left = 294, Top = y, Width = 85, Height = 28, DialogResult = DialogResult.None };
            _btnOk.Click += OnSaveClick;
            _btnCancel = new Button { Text = "Отмена", Left = 385, Top = y, Width = 85, Height = 28, DialogResult = DialogResult.Cancel };
            Controls.Add(_btnOk);
            Controls.Add(_btnCancel);
            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            return new Label { Text = text, Left = x, Top = y, Width = 140, Height = 20 };
        }

        private void LoadFromConfig()
        {
            _txtUrl.Text = _cfg.RouterUrl;
            _txtToken.Text = _cfg.GetAccessToken();
            _txtLogin.Text = _cfg.Login;
            _txtPassword.Text = _cfg.GetPassword();
            _cmbPolicy.Text = string.IsNullOrEmpty(_cfg.TargetPolicy) ? "" : _cfg.TargetPolicy;
            string mac = string.IsNullOrEmpty(_cfg.TargetMac) ? NetworkHelper.DetectLocalMac() : _cfg.TargetMac;
            _cmbDevice.Text = mac;
            _chkAuto.Checked = _cfg.AutoSwitchEnabled;
            _chkSaveRouter.Checked = _cfg.SaveConfigOnRouter;
            _chkNotify.Checked = _cfg.NotifyOnSwitch;
            _txtProcesses.Text = _cfg.WatchedProcesses;
            _numPoll.Value = Math.Max(2, Math.Min(60, _cfg.PollIntervalSec));
        }

        private async Task LoadFromRouterAsync()
        {
            _btnLoad.Enabled = false;
            _lblLoadStatus.ForeColor = Color.DimGray;
            _lblLoadStatus.Text = "Загрузка...";
            try
            {
                using (KeeneticRciClient client = new KeeneticRciClient(_txtUrl.Text.Trim(), _txtLogin.Text.Trim(), _txtPassword.Text, _txtToken.Text))
                {
                    await client.AuthenticateAsync();
                    _policies = await client.GetPoliciesAsync();
                    _hosts = await client.GetHostsAsync();

                    _cmbPolicy.Items.Clear();
                    int selPol = -1;
                    for (int i = 0; i < _policies.Count; i++)
                    {
                        _cmbPolicy.Items.Add(_policies[i]);
                        if (string.Equals(_policies[i].Id, _cfg.TargetPolicy, StringComparison.OrdinalIgnoreCase))
                            selPol = i;
                        else if (selPol < 0 && _policies[i].DisplayName.ToLowerInvariant().Contains("xkeen"))
                            selPol = i;
                    }
                    if (selPol >= 0) _cmbPolicy.SelectedIndex = selPol;
                    else if (_policies.Count > 0 && string.IsNullOrWhiteSpace(_cmbPolicy.Text)) _cmbPolicy.SelectedIndex = 0;

                    string desiredMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
                    if (string.IsNullOrEmpty(desiredMac)) desiredMac = NetworkHelper.DetectLocalMac();

                    _cmbDevice.Items.Clear();
                    int selHost = -1;
                    for (int i = 0; i < _hosts.Count; i++)
                    {
                        _cmbDevice.Items.Add(_hosts[i]);
                        if (string.Equals(_hosts[i].Mac, desiredMac, StringComparison.OrdinalIgnoreCase))
                            selHost = i;
                    }
                    if (selHost >= 0) _cmbDevice.SelectedIndex = selHost;

                    _lblLoadStatus.ForeColor = Color.ForestGreen;
                    _lblLoadStatus.Text = "OK: " + _policies.Count + " пол., " + _hosts.Count + " устр.";
                }
            }
            catch (Exception ex)
            {
                _lblLoadStatus.ForeColor = Color.Firebrick;
                _lblLoadStatus.Text = "Ошибка";
                MessageBox.Show(ex.Message, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            _cfg.WatchedProcesses = _txtProcesses.Text.Trim();
            _cfg.PollIntervalSec = (int)_numPoll.Value;

            ConfigStore.Save(_cfg);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class TrayAppContext : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _miHeader;
        private readonly ToolStripMenuItem _miToggle;
        private readonly ToolStripMenuItem _miPolicies;
        private readonly ToolStripMenuItem _miDevices;
        private readonly ToolStripMenuItem _miAuto;
        private readonly ToolStripMenuItem _miSaveRouter;
        private readonly ToolStripMenuItem _miStartup;
        private readonly System.Windows.Forms.Timer _timer;

        private readonly Icon _iconXkeen;
        private readonly Icon _iconDefault;
        private readonly Icon _iconOther;
        private readonly Icon _iconAuto;
        private readonly Icon _iconUnknown;

        private AppConfig _cfg;
        private KeeneticRciClient _client;
        private List<PolicyInfo> _cachedPolicies = new List<PolicyInfo>();
        private List<HostInfo> _cachedHosts = new List<HostInfo>();
        private string _currentPolicy = "";
        private bool _statusOk = false;
        private bool _busy = false;
        private bool _authPaused = false;
        private bool _autoSwitched = false;
        private string _lastMatchedProc = "";
        private DateTime _lastRouterRefresh = DateTime.MinValue;

        public TrayAppContext()
        {
            _cfg = ConfigStore.Load();
            RebuildClient();

            _iconXkeen = IconFactory.CreateBadgeIcon(Color.FromArgb(22, 163, 74), Color.FromArgb(21, 128, 61), "X");
            _iconDefault = IconFactory.CreateBadgeIcon(Color.FromArgb(37, 99, 235), Color.FromArgb(29, 78, 216), "D");
            _iconOther = IconFactory.CreateBadgeIcon(Color.FromArgb(124, 58, 237), Color.FromArgb(109, 40, 217), "A");
            _iconAuto = IconFactory.CreateBadgeIcon(Color.FromArgb(217, 119, 6), Color.FromArgb(180, 83, 9), "P");
            _iconUnknown = IconFactory.CreateBadgeIcon(Color.FromArgb(100, 116, 139), Color.FromArgb(71, 85, 105), "?");

            _menu = new ContextMenuStrip();
            _miHeader = new ToolStripMenuItem("Netcraze Profiles — не настроено") { Enabled = false };
            _miHeader.Font = new Font(_miHeader.Font, FontStyle.Bold);

            _miToggle = new ToolStripMenuItem("Переключить политику");
            _miToggle.Click += async (s, e) => await ManualToggleTargetAsync();

            _miPolicies = new ToolStripMenuItem("Выбрать политику (этот ПК)");
            _miPolicies.DropDownOpening += (s, e) => PopulateTargetPoliciesMenu();

            _miDevices = new ToolStripMenuItem("Другие устройства");
            _miDevices.DropDownOpening += (s, e) => PopulateDevicesMenu();

            _miAuto = new ToolStripMenuItem("Авто на Default при P2P / торрентах") { CheckOnClick = false, Checked = _cfg.AutoSwitchEnabled };
            _miAuto.Click += (s, e) =>
            {
                _cfg.AutoSwitchEnabled = !_cfg.AutoSwitchEnabled;
                _miAuto.Checked = _cfg.AutoSwitchEnabled;
                if (!_cfg.AutoSwitchEnabled) _autoSwitched = false;
                ConfigStore.Save(_cfg);
                UpdateTrayVisuals();
            };

            _miSaveRouter = new ToolStripMenuItem("Сохранять конфиг на роутере") { CheckOnClick = false, Checked = _cfg.SaveConfigOnRouter };
            _miSaveRouter.Click += (s, e) =>
            {
                _cfg.SaveConfigOnRouter = !_cfg.SaveConfigOnRouter;
                _miSaveRouter.Checked = _cfg.SaveConfigOnRouter;
                ConfigStore.Save(_cfg);
            };

            _miStartup = new ToolStripMenuItem("Запускать вместе с Windows") { CheckOnClick = false, Checked = StartupHelper.IsEnabled() };
            _miStartup.Click += (s, e) =>
            {
                bool next = !StartupHelper.IsEnabled();
                StartupHelper.SetEnabled(next);
                _miStartup.Checked = next;
            };

            ToolStripMenuItem miRefresh = new ToolStripMenuItem("Обновить статус");
            miRefresh.Click += async (s, e) => await RefreshStatusAsync(true);

            ToolStripMenuItem miSettings = new ToolStripMenuItem("Настройки...");
            miSettings.Click += async (s, e) => await OpenSettingsAsync();

            ToolStripMenuItem miExit = new ToolStripMenuItem("Выход");
            miExit.Click += (s, e) => ExitThread();

            _menu.Items.Add(_miHeader);
            _menu.Items.Add(_miToggle);
            _menu.Items.Add(_miPolicies);
            _menu.Items.Add(_miDevices);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_miAuto);
            _menu.Items.Add(_miSaveRouter);
            _menu.Items.Add(_miStartup);
            _menu.Items.Add(miRefresh);
            _menu.Items.Add(miSettings);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(miExit);

            _tray = new NotifyIcon();
            _tray.Icon = _iconUnknown;
            _tray.Text = "Netcraze Profiles";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = true;
            _tray.DoubleClick += async (s, e) => await ManualToggleTargetAsync();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = Math.Max(2, _cfg.PollIntervalSec) * 1000;
            _timer.Tick += async (s, e) => await OnTickAsync();
            _timer.Start();

            if (!IsConfigured())
            {
                UpdateTrayVisuals();
                // Open settings right away on first run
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

        private bool IsConfigured()
        {
            bool hasToken = !string.IsNullOrEmpty(_cfg.GetAccessToken());
            bool hasCreds = !string.IsNullOrWhiteSpace(_cfg.Login) && !string.IsNullOrEmpty(_cfg.GetPassword());
            return !string.IsNullOrWhiteSpace(_cfg.RouterUrl) &&
                   (hasToken || hasCreds) &&
                   !string.IsNullOrWhiteSpace(_cfg.TargetMac) &&
                   !string.IsNullOrWhiteSpace(_cfg.TargetPolicy);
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

        private string FindRunningWatchedProcess()
        {
            List<string> watched = _cfg.GetWatchedProcessList();
            if (watched.Count == 0) return "";
            try
            {
                Process[] procs = Process.GetProcesses();
                foreach (Process p in procs)
                {
                    try
                    {
                        string pname = p.ProcessName.ToLowerInvariant();
                        for (int i = 0; i < watched.Count; i++)
                        {
                            if (pname == watched[i]) return p.ProcessName;
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch
            {
            }
            return "";
        }

        private async Task OnTickAsync()
        {
            if (!IsConfigured() || _busy || _authPaused) return;

            if ((DateTime.UtcNow - _lastRouterRefresh).TotalSeconds >= 10)
            {
                await RefreshStatusAsync(false);
            }

            if (!_cfg.AutoSwitchEnabled || !_statusOk || _authPaused) return;

            string proc = FindRunningWatchedProcess();
            if (!string.IsNullOrEmpty(proc))
            {
                if (string.IsNullOrEmpty(_lastMatchedProc) && IsOnTargetPolicy(_currentPolicy))
                {
                    _lastMatchedProc = proc;
                    bool ok = await SetTargetPolicyInternalAsync("", "Обнаружен процесс «" + proc + "» — политика переключена на Default");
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
                    _autoSwitched = false;
                    if (!IsOnTargetPolicy(_currentPolicy))
                    {
                        await SetTargetPolicyInternalAsync(_cfg.TargetPolicy, "P2P-приложения закрыты — возвращено на " + GetTargetPolicyDisplay());
                    }
                }
            }
            UpdateTrayVisuals();
        }

        private static bool IsAuthError(Exception ex)
        {
            string m = (ex != null && ex.Message != null) ? ex.Message.ToLowerInvariant() : "";
            return m.Contains("401") || m.Contains("403") || m.Contains("авторизац") || m.Contains("токен") || m.Contains("x-ndw4");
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
                try
                {
                    _cachedPolicies = await _client.GetPoliciesAsync();
                }
                catch
                {
                }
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
                if (notifyOnError || _authPaused)
                {
                    string extra = _authPaused ? "\n\nАвтоопрос роутера приостановлен, чтобы избежать блокировки IP." : "";
                    ShowTip("Netcraze Profiles — ошибка связи", ex.Message + extra, ToolTipIcon.Warning);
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

            // User explicitly toggled — cancel pending automatic restore so we don't fight them.
            _autoSwitched = false;
            string nextPolicy = IsOnTargetPolicy(_currentPolicy) ? "" : _cfg.TargetPolicy;
            string label = string.IsNullOrEmpty(nextPolicy) ? "По умолчанию (Default)" : GetTargetPolicyDisplay();
            await SetTargetPolicyInternalAsync(nextPolicy, "Переключено на: " + label);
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
                ShowTip("Netcraze Profiles — ошибка", ex.Message, ToolTipIcon.Error);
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
                {
                    return string.IsNullOrWhiteSpace(p.Description) ? p.Id : p.Description;
                }
            }
            if (IsOnTargetPolicy(policyId)) return GetTargetPolicyDisplay();
            return policyId;
        }

        private List<ToolStripMenuItem> BuildPolicyItems(string currentPolicyId, Func<string, string, Task> onPick)
        {
            var items = new List<ToolStripMenuItem>();

            bool isDefault = string.IsNullOrEmpty(currentPolicyId);
            ToolStripMenuItem miDefault = new ToolStripMenuItem("По умолчанию (Default)") { Checked = isDefault };
            miDefault.Click += async (s, e) => await onPick("", "По умолчанию (Default)");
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

        private void PopulateTargetPoliciesMenu()
        {
            _miPolicies.DropDownItems.Clear();
            if (!IsConfigured())
            {
                _miPolicies.DropDownItems.Add(new ToolStripMenuItem("Сначала настройте подключение") { Enabled = false });
                return;
            }
            List<ToolStripMenuItem> items = BuildPolicyItems(_currentPolicy, async (polId, label) =>
            {
                if (_busy) return;
                _autoSwitched = false;
                await SetTargetPolicyInternalAsync(polId, "Переключено на: " + label);
            });
            foreach (ToolStripMenuItem mi in items)
            {
                _miPolicies.DropDownItems.Add(mi);
            }
        }

        private void PopulateDevicesMenu()
        {
            _miDevices.DropDownItems.Clear();
            if (_cachedHosts.Count == 0)
            {
                _miDevices.DropDownItems.Add(new ToolStripMenuItem("Список пуст (обновите статус)") { Enabled = false });
                return;
            }
            string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
            foreach (HostInfo host in _cachedHosts)
            {
                HostInfo h = host;
                string suffix = " — " + GetPolicyDisplayName(h.Policy);
                string text = (h.Active ? "● " : "○ ") + h.DisplayName + suffix;
                ToolStripMenuItem devMenu = new ToolStripMenuItem(text)
                {
                    Checked = string.Equals(h.Mac, targetMac, StringComparison.OrdinalIgnoreCase)
                };
                List<ToolStripMenuItem> polItems = BuildPolicyItems(h.Policy, async (polId, label) =>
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
                        if (_cfg.NotifyOnSwitch)
                        {
                            string devName = string.IsNullOrWhiteSpace(h.Name) ? h.Mac : h.Name;
                            ShowTip("Netcraze Profiles", devName + " → " + GetPolicyDisplayName(eff), ToolTipIcon.Info);
                        }
                    }
                    catch (Exception ex)
                    {
                        if (IsAuthError(ex)) _authPaused = true;
                        ShowTip("Netcraze Profiles — ошибка", ex.Message, ToolTipIcon.Error);
                    }
                    finally
                    {
                        _busy = false;
                        UpdateTrayVisuals();
                    }
                });
                foreach (ToolStripMenuItem pi in polItems)
                {
                    devMenu.DropDownItems.Add(pi);
                }
                _miDevices.DropDownItems.Add(devMenu);
            }
        }

        private void UpdateTrayVisuals()
        {
            if (!IsConfigured())
            {
                _tray.Icon = _iconUnknown;
                _tray.Text = "Netcraze Profiles: не настроено";
                _miHeader.Text = "Не настроено — откройте «Настройки...»";
                _miToggle.Text = "Настроить...";
                return;
            }

            string dev = string.IsNullOrWhiteSpace(_cfg.TargetName) ? _cfg.TargetMac : _cfg.TargetName;
            if (!_statusOk)
            {
                _tray.Icon = _iconUnknown;
                _tray.Text = TrimTooltip("Netcraze Profiles: нет связи (" + dev + ")");
                _miHeader.Text = dev + (_authPaused ? " • Пауза (ошибка входа)" : " • Нет связи с роутером");
                _miToggle.Text = "Повторить / переключить";
                return;
            }

            bool onXkeen = IsOnTargetPolicy(_currentPolicy);
            bool onDefault = string.IsNullOrEmpty(_currentPolicy);
            string polLabel = GetPolicyDisplayName(_currentPolicy);

            if (_autoSwitched && !onXkeen)
            {
                _tray.Icon = _iconAuto;
                string procInfo = string.IsNullOrEmpty(_lastMatchedProc) ? "P2P" : _lastMatchedProc;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + " (" + procInfo + ")");
                _miHeader.Text = dev + " • " + polLabel + " (авто: " + procInfo + ")";
                _miToggle.Text = "Вернуть на " + GetTargetPolicyDisplay();
            }
            else if (onXkeen)
            {
                _tray.Icon = _iconXkeen;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + " (" + dev + ")");
                _miHeader.Text = dev + " • " + polLabel;
                _miToggle.Text = "Переключить на Default";
            }
            else if (onDefault)
            {
                _tray.Icon = _iconDefault;
                _tray.Text = TrimTooltip("Netcraze Profiles: Default (" + dev + ")");
                _miHeader.Text = dev + " • Default";
                _miToggle.Text = "Переключить на " + GetTargetPolicyDisplay();
            }
            else
            {
                _tray.Icon = _iconOther;
                _tray.Text = TrimTooltip("Netcraze Profiles: " + polLabel + " (" + dev + ")");
                _miHeader.Text = dev + " • " + polLabel;
                _miToggle.Text = "Переключить на " + GetTargetPolicyDisplay();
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
            using (SettingsForm form = new SettingsForm(_cfg))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    _miAuto.Checked = _cfg.AutoSwitchEnabled;
                    _miSaveRouter.Checked = _cfg.SaveConfigOnRouter;
                    _timer.Interval = Math.Max(2, _cfg.PollIntervalSec) * 1000;
                    _autoSwitched = false;
                    _authPaused = false;
                    _lastMatchedProc = "";
                    RebuildClient();
                    await RefreshStatusAsync(true);
                }
            }
        }

        protected override void ExitThreadCore()
        {
            _timer.Stop();
            _timer.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            _menu.Dispose();
            _iconXkeen.Dispose();
            _iconDefault.Dispose();
            _iconOther.Dispose();
            _iconAuto.Dispose();
            _iconUnknown.Dispose();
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
                    MessageBox.Show("Netcraze Profiles уже запущено в системном трее.", "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }
    }
}
