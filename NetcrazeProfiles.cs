using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Netcraze Profiles")]
[assembly: AssemblyProduct("Netcraze Profiles")]
[assembly: AssemblyCompany("freize")]
[assembly: AssemblyDescription("Netcraze Profiles — Keenetic / Netcraze policy switcher")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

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
        public string AuthMode { get; set; }
        public string DetectedFirmware { get; set; }
        public string AuthScheme { get; set; }
        public string SelectedSparkKey { get; set; }
        public int MonitorWindowSec { get; set; }
        public bool MonitorPinned { get; set; }
        public int HighPingAlertMs { get; set; }
        public bool MiniWidgetEnabled { get; set; }
        public int MiniWidgetX { get; set; }
        public int MiniWidgetY { get; set; }
        public List<SceneRule> Scenes { get; set; }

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
            AuthMode = "";
            DetectedFirmware = "";
            AuthScheme = "";
            SelectedSparkKey = SpeedTracker.AllSeriesKey;
            MonitorWindowSec = 300;
            MonitorPinned = false;
            HighPingAlertMs = 0;
            MiniWidgetEnabled = false;
            MiniWidgetX = -1;
            MiniWidgetY = -1;
            Scenes = new List<SceneRule>();
        }

        public string GetEffectiveAuthMode()
        {
            string m = (AuthMode ?? "").Trim().ToLowerInvariant();
            if (m == "token" || m == "password") return m;
            if (!string.IsNullOrEmpty(GetAccessToken())) return "token";
            if (!string.IsNullOrEmpty(GetPassword())) return "password";
            return "";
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
        private readonly PingTracker _routerPingTracker = new PingTracker();
        private readonly SystemStatsTracker _sysTracker = new SystemStatsTracker();
        private readonly PolicyEventTracker _policyEvents = new PolicyEventTracker();
        private string _selectedSparkKey = SpeedTracker.AllSeriesKey;
        private DateTime _lastHighPingAlertUtc = DateTime.MinValue;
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
        private UpdateCheckResult _pendingUpdate;
        private bool _updating;
        private FlyoutForm _flyout;
        private FluentMenuForm _fluentMenu;
        private EventLogForm _logForm;
        private MonitorForm _monitorForm;
        private MiniWidgetForm _miniWidget;
        private GuestWifiState _guestWifi = new GuestWifiState();
        private DateTime _guestWifiOffAtUtc = DateTime.MinValue;
        private DateTime _lastGuestWifiPollUtc = DateTime.MinValue;
        private DateTime _lastFlyoutClosedUtc = DateTime.MinValue;
        private DateTime _lastMenuClosedUtc = DateTime.MinValue;

        public TrayAppContext()
        {
            _cfg = ConfigStore.Load();
            if (!string.IsNullOrEmpty(_cfg.SelectedSparkKey))
                _selectedSparkKey = _cfg.SelectedSparkKey;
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

            Version appVer = UpdateChecker.GetCurrentVersion();
            string verText = appVer.Major + "." + appVer.Minor + "." + Math.Max(0, appVer.Build);
            EventLog.Add(LogLevel.Info, L.T("Netcraze Profiles started (v" + verText + ").", "Netcraze Profiles запущено (v" + verText + ")."));

            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnSystemThemeChanged;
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
            SyncMiniWidgetVisibility();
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
                Task<int> tNet = PingMonitor.PingAsync(host);
                Task<int> tGw = null;
                Uri routerUri;
                if (!string.IsNullOrWhiteSpace(_cfg.RouterUrl) && Uri.TryCreate(_cfg.RouterUrl, UriKind.Absolute, out routerUri) && !string.IsNullOrEmpty(routerUri.Host))
                {
                    tGw = PingMonitor.PingAsync(routerUri.Host);
                }

                _pingMs = await tNet;
                DateTime now = DateTime.UtcNow;
                _pingTracker.Add(_pingMs, now);

                if (tGw != null)
                {
                    try
                    {
                        int gwMs = await tGw;
                        _routerPingTracker.Add(gwMs, now);
                    }
                    catch { }
                }

                if (_cfg.HighPingAlertMs > 0 && _pingMs >= _cfg.HighPingAlertMs &&
                    (now - _lastHighPingAlertUtc).TotalMinutes >= 3)
                {
                    _lastHighPingAlertUtc = now;
                    ShowTip(
                        "Netcraze Profiles",
                        L.T("High ping: " + _pingMs + " ms (threshold " + _cfg.HighPingAlertMs + " ms)",
                            "Высокий пинг: " + _pingMs + " мс (порог " + _cfg.HighPingAlertMs + " мс)"),
                        ToolTipIcon.Warning);
                }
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
                try { _monitorForm.UpdateTelemetry(_speedTracker, _pingTracker, _sysTracker, _cachedWans, _statusOk, _awayMode, _routerPingTracker, _policyEvents); } catch { }
            }
            PushMiniWidgetData();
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

            // Scenes (multi-device one-click presets)
            items.Add(FluentMenuItemData.SubMenu(L.T("Scenes", "Сценарии"), FluentGlyphs.Layers, () =>
            {
                List<FluentMenuItemData> slist = new List<FluentMenuItemData>();
                if (_cfg.Scenes != null && _cfg.Scenes.Count > 0)
                {
                    for (int i = 0; i < _cfg.Scenes.Count; i++)
                    {
                        SceneRule sc = _cfg.Scenes[i];
                        if (sc == null || string.IsNullOrWhiteSpace(sc.Name)) continue;
                        SceneRule scCopy = sc;
                        FluentMenuItemData sItem = FluentMenuItemData.ActionItem(sc.Name.Trim(), FluentGlyphs.Lightning, async () => await ApplySceneAsync(scCopy));
                        sItem.SubText = (sc.Targets != null ? sc.Targets.Count : 0).ToString(CultureInfo.InvariantCulture);
                        slist.Add(sItem);
                    }
                    slist.Add(FluentMenuItemData.Separator());
                }
                else
                {
                    slist.Add(new FluentMenuItemData { Text = L.T("No scenes yet", "Сценариев пока нет"), Enabled = false });
                }
                slist.Add(FluentMenuItemData.ActionItem(L.T("Edit scenes...", "Настроить сценарии..."), FluentGlyphs.Settings, OpenScenesEditor));
                return slist;
            }));

            // Guest Wi-Fi quick toggle (only shown when router exposes a guest Wi-Fi interface)
            if (_guestWifi != null && _guestWifi.Available)
            {
                bool gOn = _guestWifi.Enabled;
                string gTitle = L.T("Guest Wi-Fi", "Гостевой Wi-Fi");
                FluentMenuItemData guestItem = FluentMenuItemData.SubMenu(gTitle, FluentGlyphs.Wifi, () =>
                {
                    List<FluentMenuItemData> gl = new List<FluentMenuItemData>();
                    gl.Add(FluentMenuItemData.ToggleItem(L.T("Turn ON", "Включить"), FluentGlyphs.Wifi, gOn && _guestWifiOffAtUtc == DateTime.MinValue, async () => await SetGuestWifiStateAsync(true, 0)));
                    gl.Add(FluentMenuItemData.ActionItem(L.T("Turn ON for 1 hour", "Включить на 1 час"), FluentGlyphs.Timer, async () => await SetGuestWifiStateAsync(true, 60)));
                    gl.Add(FluentMenuItemData.ActionItem(L.T("Turn ON for 2 hours", "Включить на 2 часа"), FluentGlyphs.Timer, async () => await SetGuestWifiStateAsync(true, 120)));
                    gl.Add(FluentMenuItemData.Separator());
                    FluentMenuItemData offItem = FluentMenuItemData.ActionItem(L.T("Turn OFF", "Выключить"), FluentGlyphs.Close, async () => await SetGuestWifiStateAsync(false, 0));
                    offItem.Enabled = gOn;
                    gl.Add(offItem);
                    return gl;
                });
                guestItem.BadgeText = gOn
                    ? (_guestWifiOffAtUtc > DateTime.UtcNow
                        ? Math.Max(1, (int)Math.Ceiling((_guestWifiOffAtUtc - DateTime.UtcNow).TotalMinutes)) + L.T("m", "м")
                        : "ON")
                    : "OFF";
                guestItem.BadgeColor = gOn ? Color.FromArgb(16, 185, 129) : Color.FromArgb(148, 163, 184);
                items.Add(guestItem);
            }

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

            items.Add(FluentMenuItemData.ToggleItem(L.T("Mini widget (on top)", "Мини-виджет поверх окон"), FluentGlyphs.Pin, _cfg.MiniWidgetEnabled, () =>
            {
                _cfg.MiniWidgetEnabled = !_cfg.MiniWidgetEnabled;
                try { ConfigStore.Save(_cfg); } catch { }
                SyncMiniWidgetVisibility();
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
            if (_pendingUpdate != null && _pendingUpdate.HasUpdate)
            {
                UpdateCheckResult upd = _pendingUpdate;
                string updLabel = _updating
                    ? L.T("Installing update v" + upd.LatestVersion + "...", "Установка обновления v" + upd.LatestVersion + "...")
                    : L.T("Install update v" + upd.LatestVersion, "Установить обновление v" + upd.LatestVersion);
                FluentMenuItemData updItem = FluentMenuItemData.ActionItem(updLabel, FluentGlyphs.Sync, async () => await InstallUpdateAsync(upd));
                updItem.HasGlyphColor = true;
                updItem.GlyphColor = Color.FromArgb(16, 185, 129);
                items.Add(updItem);
            }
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
                (key) =>
                {
                    _selectedSparkKey = string.IsNullOrEmpty(key) ? SpeedTracker.AllSeriesKey : key;
                    _cfg.SelectedSparkKey = _selectedSparkKey;
                    try { ConfigStore.Save(_cfg); } catch { }
                },
                OpenMonitor,
                _policyEvents);
            _flyout.AttachDevices(
                _cachedHosts,
                async (mac, nextPolId, nextLabel) =>
                {
                    if (_busy || _client == null || _awayMode) return;
                    _busy = true;
                    try
                    {
                        string eff = await _client.SetHostPolicyAsync(mac, nextPolId, _cfg.SaveConfigOnRouter);
                        string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
                        string devName = mac;
                        for (int i = 0; i < _cachedHosts.Count; i++)
                        {
                            if (string.Equals(_cachedHosts[i].Mac, mac, StringComparison.OrdinalIgnoreCase))
                            {
                                _cachedHosts[i].Policy = eff;
                                devName = _cachedHosts[i].DisplayName;
                                break;
                            }
                        }
                        if (string.Equals(mac, targetMac, StringComparison.OrdinalIgnoreCase))
                        {
                            _currentPolicy = eff;
                            _autoSwitched = false;
                            _scheduleSwitched = false;
                            _tempSwitchUntilUtc = DateTime.MinValue;
                            _tempSwitchLabel = "";
                            _policyEvents.Add(DateTime.UtcNow, GetPolicyDisplayName(eff), PolicyStyleHelper.ResolveColor(_cfg, eff).ToArgb());
                        }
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
                },
                async (mac, name) =>
                {
                    HostInfo h = null;
                    for (int i = 0; i < _cachedHosts.Count; i++)
                    {
                        if (string.Equals(_cachedHosts[i].Mac, mac, StringComparison.OrdinalIgnoreCase)) { h = _cachedHosts[i]; break; }
                    }
                    if (h == null) h = new HostInfo { Mac = mac, Name = name };
                    await WakeDeviceAsync(h);
                });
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
                },
                _routerPingTracker,
                _policyEvents,
                (sec) =>
                {
                    _cfg.MonitorWindowSec = sec;
                    try { ConfigStore.Save(_cfg); } catch { }
                },
                (pin) =>
                {
                    _cfg.MonitorPinned = pin;
                    try { ConfigStore.Save(_cfg); } catch { }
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
            _logForm = new EventLogForm(BuildDiagnosticReportText);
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
                if (manual) FluentMessageBox.Show(res.Error, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (res.HasUpdate)
            {
                _pendingUpdate = res;
                string msg = L.T(
                    "New version available: v" + res.LatestVersion + " (current: v" + res.CurrentVersion + ")",
                    "Доступна новая версия: v" + res.LatestVersion + " (текущая: v" + res.CurrentVersion + ")");
                EventLog.Add(LogLevel.Success, msg);
                if (manual)
                {
                    bool canAutoInstall = !string.IsNullOrEmpty(res.ExeUrl) || !string.IsNullOrEmpty(res.InstallerUrl);
                    string body = msg;
                    if (!string.IsNullOrEmpty(res.ReleaseNotes))
                        body += "\n\n" + res.ReleaseNotes;
                    if (canAutoInstall)
                    {
                        body += L.T(
                            "\n\nDownload and install automatically now?\nYes — download, verify SHA-256 & restart\nNo — open GitHub release page\nCancel — later",
                            "\n\nСкачать и установить обновление автоматически?\n«Да» — скачать, проверить SHA-256 и перезапустить\n«Нет» — открыть страницу релиза на GitHub\n«Отмена» — позже");
                        DialogResult dr = FluentMessageBox.Show(
                            body,
                            "Netcraze Profiles",
                            MessageBoxButtons.YesNoCancel,
                            MessageBoxIcon.Information);
                        if (dr == DialogResult.Yes)
                        {
                            await InstallUpdateAsync(res);
                        }
                        else if (dr == DialogResult.No)
                        {
                            try { Process.Start(res.ReleaseUrl); } catch { }
                        }
                    }
                    else
                    {
                        DialogResult dr = FluentMessageBox.Show(
                            body + L.T("\n\nOpen download page on GitHub?", "\n\nОткрыть страницу скачивания на GitHub?"),
                            "Netcraze Profiles",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Information);
                        if (dr == DialogResult.Yes)
                        {
                            try { Process.Start(res.ReleaseUrl); } catch { }
                        }
                    }
                }
                else
                {
                    ShowTip(
                        "Netcraze Profiles",
                        msg + L.T("\nOpen tray menu to install.", "\nОткройте меню трея для установки."),
                        ToolTipIcon.Info);
                }
            }
            else
            {
                _pendingUpdate = null;
                if (manual)
                {
                    string msg = L.T(
                        "You are running the latest version (v" + res.CurrentVersion + ").",
                        "Установлена актуальная версия (v" + res.CurrentVersion + ").");
                    EventLog.Add(LogLevel.Info, msg);
                    FluentMessageBox.Show(msg, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private async Task InstallUpdateAsync(UpdateCheckResult res)
        {
            if (res == null || _updating) return;
            _updating = true;
            try
            {
                string startMsg = L.T(
                    "Downloading update v" + res.LatestVersion + " from GitHub...",
                    "Загрузка обновления v" + res.LatestVersion + " с GitHub...");
                EventLog.Add(LogLevel.Info, startMsg);
                ShowTip("Netcraze Profiles", startMsg, ToolTipIcon.Info);

                string err = await UpdateChecker.DownloadAndApplyUpdateAsync(res);
                if (!string.IsNullOrEmpty(err))
                {
                    EventLog.Add(LogLevel.Error, L.T("Update failed: ", "Ошибка обновления: ") + err);
                    DialogResult dr = FluentMessageBox.Show(
                        L.T("Could not install update automatically:\n", "Не удалось автоматически установить обновление:\n") + err +
                        L.T("\n\nOpen download page on GitHub?", "\n\nОткрыть страницу скачивания на GitHub?"),
                        "Netcraze Profiles",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (dr == DialogResult.Yes && !string.IsNullOrEmpty(res.ReleaseUrl))
                    {
                        try { Process.Start(res.ReleaseUrl); } catch { }
                    }
                    return;
                }

                EventLog.Add(LogLevel.Success, L.T("Update verified (SHA-256). Restarting...", "Обновление проверено (SHA-256). Перезапуск..."));
                ExitThread();
            }
            finally
            {
                _updating = false;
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
            if (string.IsNullOrWhiteSpace(_cfg.RouterUrl) || string.IsNullOrWhiteSpace(_cfg.TargetMac))
                return false;
            string mode = _cfg.GetEffectiveAuthMode();
            if (mode == "token") return !string.IsNullOrEmpty(_cfg.GetAccessToken());
            if (mode == "password") return !string.IsNullOrWhiteSpace(_cfg.Login) && !string.IsNullOrEmpty(_cfg.GetPassword());
            bool hasToken = !string.IsNullOrEmpty(_cfg.GetAccessToken());
            bool hasCreds = !string.IsNullOrWhiteSpace(_cfg.Login) && !string.IsNullOrEmpty(_cfg.GetPassword());
            return hasToken || hasCreds;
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
            string mode = _cfg.GetEffectiveAuthMode();
            if (mode == "token")
                _client = new KeeneticRciClient(_cfg.RouterUrl, "", "", _cfg.GetAccessToken());
            else if (mode == "password")
                _client = new KeeneticRciClient(_cfg.RouterUrl, _cfg.Login, _cfg.GetPassword(), "");
            else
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

            if (_guestWifiOffAtUtc != DateTime.MinValue && DateTime.UtcNow >= _guestWifiOffAtUtc)
            {
                _guestWifiOffAtUtc = DateTime.MinValue;
                if (_guestWifi != null && _guestWifi.Available && _guestWifi.Enabled)
                {
                    await SetGuestWifiStateAsync(false, 0);
                    return;
                }
            }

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
            if (ex is AuthGuardException) return true;
            string m = (ex != null && ex.Message != null) ? ex.Message.ToLowerInvariant() : "";
            return m.Contains("401") || m.Contains("403") || m.Contains("auth") || m.Contains("token") ||
                   m.Contains("авторизац") || m.Contains("токен") || m.Contains("x-ndw4") || m.Contains("x-ndma-tkn") ||
                   m.Contains("anti-ban") || m.Contains("защита от бана") || m.Contains("бан ip");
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

                if ((DateTime.UtcNow - _lastGuestWifiPollUtc).TotalSeconds >= 30 || !_guestWifi.Available && _lastGuestWifiPollUtc == DateTime.MinValue)
                {
                    _lastGuestWifiPollUtc = DateTime.UtcNow;
                    try
                    {
                        GuestWifiState gw = await _client.GetGuestWifiStateAsync();
                        if (gw != null) _guestWifi = gw;
                    }
                    catch { }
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
                string evLabel = GetPolicyDisplayName(effective);
                Color evColor = PolicyStyleHelper.ResolveColor(_cfg, effective);
                _policyEvents.Add(DateTime.UtcNow, evLabel, evColor.ToArgb());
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
            PushMiniWidgetData();
        }

        private void SyncMiniWidgetVisibility()
        {
            if (_cfg.MiniWidgetEnabled)
            {
                if (_miniWidget == null || _miniWidget.IsDisposed)
                {
                    _miniWidget = new MiniWidgetForm(
                        _cfg,
                        async () => { await ManualToggleTargetAsync(); },
                        OpenMonitor,
                        ShowFlyout,
                        () =>
                        {
                            _cfg.MiniWidgetEnabled = false;
                            try { ConfigStore.Save(_cfg); } catch { }
                            SyncMiniWidgetVisibility();
                        },
                        (x, y) =>
                        {
                            _cfg.MiniWidgetX = x;
                            _cfg.MiniWidgetY = y;
                            try { ConfigStore.Save(_cfg); } catch { }
                        });
                    _miniWidget.FormClosed += (s, e) => { _miniWidget = null; };
                    _miniWidget.Show();
                }
                PushMiniWidgetData();
            }
            else if (_miniWidget != null && !_miniWidget.IsDisposed)
            {
                try { _miniWidget.Close(); } catch { }
                _miniWidget = null;
            }
        }

        private void PushMiniWidgetData()
        {
            if (_miniWidget == null || _miniWidget.IsDisposed) return;
            try
            {
                string polLabel = GetPolicyDisplayName(_currentPolicy);
                Color polCol = _statusOk ? PolicyStyleHelper.ResolveColor(_cfg, _currentPolicy) : Color.FromArgb(120, 130, 145);
                string badge = _statusOk ? PolicyStyleHelper.ResolveBadge(_cfg, _currentPolicy, polLabel) : "?";
                if (_autoSwitched && _statusOk) { polCol = Color.FromArgb(245, 158, 11); badge = "A"; }
                _miniWidget.UpdateData(
                    _currentPolicy,
                    polLabel,
                    polCol,
                    badge,
                    _pingMs,
                    _speedTracker.RxRate,
                    _speedTracker.TxRate,
                    _statusOk,
                    _awayMode);
            }
            catch { }
        }

        private void OpenScenesEditor()
        {
            using (ScenesForm dlg = new ScenesForm(_cfg.Scenes, _cachedHosts, _cachedPolicies))
            {
                if (dlg.ShowDialog() == DialogResult.OK && dlg.ResultScenes != null)
                {
                    _cfg.Scenes = dlg.ResultScenes;
                    try { ConfigStore.Save(_cfg); } catch { }
                    EventLog.Add(LogLevel.Info, L.T("Scenes saved (" + _cfg.Scenes.Count + ").", "Сценарии сохранены (" + _cfg.Scenes.Count + ")."));
                }
            }
        }

        private async Task ApplySceneAsync(SceneRule scene)
        {
            if (scene == null || scene.Targets == null || scene.Targets.Count == 0 || !IsConfigured() || _client == null || _awayMode || _busy)
                return;
            _busy = true;
            int ok = 0;
            int fail = 0;
            string targetMac = NetworkHelper.NormalizeMac(_cfg.TargetMac);
            try
            {
                for (int i = 0; i < scene.Targets.Count; i++)
                {
                    SceneDeviceTarget t = scene.Targets[i];
                    if (t == null || string.IsNullOrWhiteSpace(t.Mac)) continue;
                    try
                    {
                        string eff = await _client.SetHostPolicyAsync(t.Mac, t.Policy ?? "", false);
                        ok++;
                        for (int j = 0; j < _cachedHosts.Count; j++)
                        {
                            if (string.Equals(_cachedHosts[j].Mac, t.Mac, StringComparison.OrdinalIgnoreCase))
                            {
                                _cachedHosts[j].Policy = eff;
                                break;
                            }
                        }
                        if (string.Equals(NetworkHelper.NormalizeMac(t.Mac), targetMac, StringComparison.OrdinalIgnoreCase))
                        {
                            _currentPolicy = eff;
                            _autoSwitched = false;
                            _scheduleSwitched = false;
                            _tempSwitchUntilUtc = DateTime.MinValue;
                            _tempSwitchLabel = "";
                            _policyEvents.Add(DateTime.UtcNow, scene.Name + ": " + GetPolicyDisplayName(eff), PolicyStyleHelper.ResolveColor(_cfg, eff).ToArgb());
                        }
                    }
                    catch
                    {
                        fail++;
                    }
                }
                if (ok > 0 && _cfg.SaveConfigOnRouter)
                {
                    try { await _client.SaveConfigurationAsync(); } catch { }
                }
                string msg = L.T(
                    "Scene \"" + scene.Name + "\": " + ok + " switched" + (fail > 0 ? ", " + fail + " failed" : ""),
                    "Сценарий «" + scene.Name + "»: переключено " + ok + (fail > 0 ? ", ошибок " + fail : ""));
                EventLog.Add(fail == 0 ? LogLevel.Success : LogLevel.Warning, msg);
                ShowTip("Netcraze Profiles", msg, fail == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
            finally
            {
                _busy = false;
                UpdateTrayVisuals();
            }
        }

        private async Task SetGuestWifiStateAsync(bool enabled, int autoOffMinutes)
        {
            if (_guestWifi == null || !_guestWifi.Available || _client == null || _awayMode || _busy) return;
            _busy = true;
            try
            {
                await _client.SetGuestWifiAsync(_guestWifi.InterfaceId, enabled, _cfg.SaveConfigOnRouter);
                _guestWifi.Enabled = enabled;
                _guestWifiOffAtUtc = (enabled && autoOffMinutes > 0) ? DateTime.UtcNow.AddMinutes(autoOffMinutes) : DateTime.MinValue;
                string msg = enabled
                    ? (autoOffMinutes > 0
                        ? L.T("Guest Wi-Fi ON (" + autoOffMinutes + " min timer)", "Гостевой Wi-Fi включён (таймер " + autoOffMinutes + " мин)")
                        : L.T("Guest Wi-Fi ON", "Гостевой Wi-Fi включён"))
                    : L.T("Guest Wi-Fi OFF", "Гостевой Wi-Fi выключен");
                EventLog.Add(LogLevel.Success, msg);
                ShowTip("Netcraze Profiles", msg, ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                EventLog.Add(LogLevel.Error, L.T("Guest Wi-Fi error: ", "Ошибка гостевого Wi-Fi: ") + ex.Message);
                ShowTip(L.ErrTitle, ex.Message, ToolTipIcon.Warning);
            }
            finally
            {
                _busy = false;
            }
        }

        private string BuildDiagnosticReportText()
        {
            return DiagnosticReport.Build(
                _cfg,
                _sysTracker,
                _pingTracker,
                _routerPingTracker,
                _cachedWans,
                _cachedPolicies,
                _guestWifi,
                _statusOk,
                _authPaused,
                _awayMode,
                _failoverActive);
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
            string prevMode = _cfg.GetEffectiveAuthMode();
            string prevCredHash = AuthGuard.ComputeCredFingerprint(prevMode, _cfg.Login, _cfg.GetPassword(), _cfg.GetAccessToken());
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
                    string newMode = _cfg.GetEffectiveAuthMode();
                    string newCredHash = AuthGuard.ComputeCredFingerprint(newMode, _cfg.Login, _cfg.GetPassword(), _cfg.GetAccessToken());
                    bool authChanged = !string.Equals(prevUrl ?? "", _cfg.RouterUrl ?? "", StringComparison.OrdinalIgnoreCase) ||
                                       !string.Equals(prevMode, newMode, StringComparison.OrdinalIgnoreCase) ||
                                       !string.Equals(prevCredHash, newCredHash, StringComparison.Ordinal);

                    UpdateTimerInterval();
                    _autoSwitched = false;
                    _lastAutoPolicy = "";
                    _scheduleSwitched = false;
                    _lastScheduleKey = "";
                    _failoverActive = false;
                    if (authChanged) _authPaused = false;
                    _lastMatchedProc = "";
                    _lastPingUtc = DateTime.MinValue;
                    RegisterConfiguredHotkey(true);
                    RebuildClient();
                    SyncMiniWidgetVisibility();
                    if (CheckHomeNetworkState(true))
                    {
                        if (!_authPaused && (authChanged || AuthGuard.GetRemainingLockout(_cfg.RouterUrl) == TimeSpan.Zero))
                            await RefreshStatusAsync(true);
                        else
                            UpdateTrayVisuals();
                        Task unusedPing = RunPingAsync();
                    }
                    else
                    {
                        UpdateTrayVisuals();
                    }
                }
            }
        }

        private void OnSystemThemeChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (e.Category != Microsoft.Win32.UserPreferenceCategory.General &&
                e.Category != Microsoft.Win32.UserPreferenceCategory.Color) return;
            try
            {
                if (_miniWidget != null && !_miniWidget.IsDisposed) _miniWidget.RefreshTheme();
                if (_monitorForm != null && !_monitorForm.IsDisposed) _monitorForm.RefreshTheme();
                UpdateTrayVisuals();
            }
            catch { }
        }

        protected override void ExitThreadCore()
        {
            try { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemThemeChanged; } catch { }
            _hotkey.Dispose();
            _timer.Stop();
            _timer.Dispose();
            CloseFluentMenu();
            if (_miniWidget != null && !_miniWidget.IsDisposed) _miniWidget.Close();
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
                    FluentMessageBox.Show(L.AlreadyRunning, "Netcraze Profiles", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }
    }
}
