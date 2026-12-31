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

}
