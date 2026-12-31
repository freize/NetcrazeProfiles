using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class ScheduleRule
    {
        public string Name { get; set; }
        public string StartTime { get; set; }
        public string EndTime { get; set; }
        public int DaysMask { get; set; } // Bit 0 = Mon ... Bit 6 = Sun
        public string PolicyId { get; set; }
        public bool Enabled { get; set; }

        public ScheduleRule()
        {
            Name = "";
            StartTime = "09:00";
            EndTime = "18:00";
            DaysMask = 127;
            PolicyId = "";
            Enabled = true;
        }

        public static int DayBit(DayOfWeek dow)
        {
            switch (dow)
            {
                case DayOfWeek.Monday: return 1 << 0;
                case DayOfWeek.Tuesday: return 1 << 1;
                case DayOfWeek.Wednesday: return 1 << 2;
                case DayOfWeek.Thursday: return 1 << 3;
                case DayOfWeek.Friday: return 1 << 4;
                case DayOfWeek.Saturday: return 1 << 5;
                case DayOfWeek.Sunday: return 1 << 6;
                default: return 0;
            }
        }

        public static bool TryParseTime(string s, out TimeSpan result)
        {
            result = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(s)) return false;
            string t = s.Trim();
            string[] formats = new string[] { @"hh\:mm", @"h\:mm" };
            if (TimeSpan.TryParseExact(t, formats, CultureInfo.InvariantCulture, out result))
            {
                if (result.TotalHours >= 0 && result.TotalHours < 24) return true;
            }
            return false;
        }

        public bool Matches(DateTime localNow)
        {
            if (!Enabled || DaysMask == 0) return false;
            TimeSpan start, end;
            if (!TryParseTime(StartTime, out start) || !TryParseTime(EndTime, out end)) return false;
            if (start == end) return false;

            TimeSpan now = localNow.TimeOfDay;
            if (start < end)
            {
                if ((DaysMask & DayBit(localNow.DayOfWeek)) == 0) return false;
                return now >= start && now < end;
            }
            else
            {
                // Overnight range, e.g. 23:00 - 07:00
                if (now >= start)
                {
                    return (DaysMask & DayBit(localNow.DayOfWeek)) != 0;
                }
                if (now < end)
                {
                    DayOfWeek yesterday = localNow.AddDays(-1).DayOfWeek;
                    return (DaysMask & DayBit(yesterday)) != 0;
                }
                return false;
            }
        }

        public string Summary()
        {
            return (StartTime ?? "") + "–" + (EndTime ?? "");
        }
    }

    public class SpeedTracker
    {
        public const string AllSeriesKey = "__ALL__";
        private const int MaxSamples = 24;
        private readonly Dictionary<string, CounterSample> _prev = new Dictionary<string, CounterSample>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, WanSeries> _series = new Dictionary<string, WanSeries>(StringComparer.OrdinalIgnoreCase);
        private readonly WanSeries _totalSeries = new WanSeries { Id = AllSeriesKey, DisplayName = "All", Connected = true };

        private class CounterSample
        {
            public long RxBytes;
            public long TxBytes;
            public DateTime TimestampUtc;
        }

        public List<double> RxHistory { get; private set; }
        public List<double> TxHistory { get; private set; }
        public double RxRate { get; private set; }
        public double TxRate { get; private set; }
        public bool HasSpeed { get; private set; }

        public SpeedTracker()
        {
            RxHistory = new List<double>();
            TxHistory = new List<double>();
        }

        public void Reset()
        {
            _prev.Clear();
            _series.Clear();
            _totalSeries.History.Clear();
            _totalSeries.RxRate = 0;
            _totalSeries.TxRate = 0;
            _totalSeries.PeakRx = 0;
            _totalSeries.PeakTx = 0;
            _totalSeries.SessionRxBytes = 0;
            _totalSeries.SessionTxBytes = 0;
            _totalSeries.HasSpeed = false;
            RxHistory.Clear();
            TxHistory.Clear();
            RxRate = 0;
            TxRate = 0;
            HasSpeed = false;
        }

        public WanSeries GetTotalSeries()
        {
            return _totalSeries;
        }

        public WanSeries GetSeries(string id)
        {
            if (string.IsNullOrEmpty(id) || string.Equals(id, AllSeriesKey, StringComparison.OrdinalIgnoreCase))
                return _totalSeries;
            WanSeries ws;
            if (_series.TryGetValue(id, out ws)) return ws;
            return null;
        }

        public List<WanSeries> GetAllWanSeries()
        {
            List<WanSeries> list = new List<WanSeries>(_series.Values);
            list.Sort((a, b) =>
            {
                if (a.IsDefaultGw != b.IsDefaultGw) return a.IsDefaultGw ? -1 : 1;
                if (a.Connected != b.Connected) return a.Connected ? -1 : 1;
                return string.Compare(a.DisplayName ?? "", b.DisplayName ?? "", StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public void Update(List<WanInfo> wans, DateTime nowUtc)
        {
            if (wans == null || wans.Count == 0) return;

            bool gotSample = false;
            double defRx = 0, defTx = 0;
            bool hasDefault = false;
            double sumRx = 0, sumTx = 0;
            long sumDeltaRx = 0, sumDeltaTx = 0;

            bool gotHint = false;
            double defHintRx = 0, defHintTx = 0;
            bool hasDefaultHint = false;
            double sumHintRx = 0, sumHintTx = 0;

            foreach (WanInfo w in wans)
            {
                if (w == null || string.IsNullOrEmpty(w.Id)) continue;

                WanSeries ws;
                if (!_series.TryGetValue(w.Id, out ws))
                {
                    ws = new WanSeries { Id = w.Id, DisplayName = w.DisplayName };
                    _series[w.Id] = ws;
                }
                ws.DisplayName = w.DisplayName;
                ws.IsDefaultGw = w.IsDefaultGw;
                ws.Connected = w.Connected;

                if (!w.HasCounters && !w.HasSpeedHint) continue;

                double hrx = 0, htx = 0;
                bool wanHasHint = false;
                if (w.HasSpeedHint && w.Connected)
                {
                    // KeeneticOS rxspeed/txspeed are smoothed bits/sec; convert to bytes/sec for initial display
                    hrx = w.RxSpeedRaw / 8.0;
                    htx = w.TxSpeedRaw / 8.0;
                    wanHasHint = true;
                    sumHintRx += hrx;
                    sumHintTx += htx;
                    gotHint = true;
                    if (w.IsDefaultGw)
                    {
                        defHintRx = hrx;
                        defHintTx = htx;
                        hasDefaultHint = true;
                    }
                }

                if (!w.HasCounters)
                {
                    if (wanHasHint && !ws.HasSpeed)
                        ws.AddSample(nowUtc, hrx, htx);
                    continue;
                }

                bool wanGotSample = false;
                CounterSample old;
                if (_prev.TryGetValue(w.Id, out old))
                {
                    double dt = (nowUtc - old.TimestampUtc).TotalSeconds;
                    if (dt >= 0.8 && w.RxBytes >= old.RxBytes && w.TxBytes >= old.TxBytes)
                    {
                        long dRx = w.RxBytes - old.RxBytes;
                        long dTx = w.TxBytes - old.TxBytes;
                        double rx = dRx / dt;
                        double tx = dTx / dt;
                        if (w.Connected)
                        {
                            ws.SessionRxBytes += dRx;
                            ws.SessionTxBytes += dTx;
                            ws.AddSample(nowUtc, rx, tx);
                            wanGotSample = true;

                            sumRx += rx;
                            sumTx += tx;
                            sumDeltaRx += dRx;
                            sumDeltaTx += dTx;
                            gotSample = true;
                            if (w.IsDefaultGw)
                            {
                                defRx = rx;
                                defTx = tx;
                                hasDefault = true;
                            }
                        }
                    }
                }

                if (!wanGotSample && wanHasHint && !ws.HasSpeed)
                {
                    ws.AddSample(nowUtc, hrx, htx);
                }

                _prev[w.Id] = new CounterSample
                {
                    RxBytes = w.RxBytes,
                    TxBytes = w.TxBytes,
                    TimestampUtc = nowUtc
                };
            }

            if (gotSample)
            {
                _totalSeries.SessionRxBytes += sumDeltaRx;
                _totalSeries.SessionTxBytes += sumDeltaTx;
                _totalSeries.AddSample(nowUtc, sumRx, sumTx);

                RxRate = hasDefault ? defRx : sumRx;
                TxRate = hasDefault ? defTx : sumTx;
                HasSpeed = true;
                RxHistory.Add(RxRate);
                TxHistory.Add(TxRate);
                while (RxHistory.Count > MaxSamples) RxHistory.RemoveAt(0);
                while (TxHistory.Count > MaxSamples) TxHistory.RemoveAt(0);
            }
            else if (gotHint && !HasSpeed)
            {
                _totalSeries.AddSample(nowUtc, sumHintRx, sumHintTx);

                RxRate = hasDefaultHint ? defHintRx : sumHintRx;
                TxRate = hasDefaultHint ? defHintTx : sumHintTx;
                HasSpeed = true;
                RxHistory.Add(RxRate);
                TxHistory.Add(TxRate);
                while (RxHistory.Count > MaxSamples) RxHistory.RemoveAt(0);
                while (TxHistory.Count > MaxSamples) TxHistory.RemoveAt(0);
            }
        }

        public static string FormatBytes(long bytes)
        {
            return TelemetryFormat.FormatBytes(bytes);
        }

        public static string FormatSpeed(double bytesPerSec)
        {
            if (bytesPerSec < 0) bytesPerSec = 0;
            if (bytesPerSec < 1024)
            {
                return ((int)Math.Round(bytesPerSec)).ToString(CultureInfo.InvariantCulture) + L.T(" B/s", " Б/с");
            }
            double kb = bytesPerSec / 1024.0;
            if (kb < 1024.0)
            {
                return kb.ToString(kb < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + L.T(" KB/s", " КБ/с");
            }
            double mb = kb / 1024.0;
            return mb.ToString(mb < 10 ? "0.00" : "0.0", CultureInfo.InvariantCulture) + L.T(" MB/s", " МБ/с");
        }
    }

    public class SparklineControl : Control
    {
        private readonly ThemePalette _p;
        private List<double> _rx;
        private List<double> _tx;
        private double _rxNow;
        private double _txNow;
        private bool _hasSpeed;

        public SparklineControl(ThemePalette palette, List<double> rxHistory, List<double> txHistory, double rxNow, double txNow, bool hasSpeed)
        {
            _p = palette;
            _rx = rxHistory != null ? new List<double>(rxHistory) : new List<double>();
            _tx = txHistory != null ? new List<double>(txHistory) : new List<double>();
            _rxNow = rxNow;
            _txNow = txNow;
            _hasSpeed = hasSpeed;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = palette.Back;
            Font = ThemeHelper.MakeFont(8.0f, FontStyle.Regular);
        }

        public void UpdateData(List<double> rxHistory, List<double> txHistory, double rxNow, double txNow, bool hasSpeed)
        {
            _rx = rxHistory != null ? new List<double>(rxHistory) : new List<double>();
            _tx = txHistory != null ? new List<double>(txHistory) : new List<double>();
            _rxNow = rxNow;
            _txNow = txNow;
            _hasSpeed = hasSpeed;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Rectangle card = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(card, 7))
            using (Brush bg = new SolidBrush(_p.Surface))
            using (Pen bp = new Pen(_p.Border, 1f))
            {
                g.FillPath(bg, cp);
                g.DrawPath(bp, cp);
            }

            Color rxCol = Color.FromArgb(16, 185, 129);
            Color txCol = Color.FromArgb(59, 130, 246);

            // Top row: live down/up labels
            string rxText = _hasSpeed ? ("↓ " + SpeedTracker.FormatSpeed(_rxNow)) : ("↓ —");
            string txText = _hasSpeed ? ("↑ " + SpeedTracker.FormatSpeed(_txNow)) : ("↑ —");

            using (Font bold = ThemeHelper.MakeFont(8.1f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, rxText, bold, new Rectangle(10, 5, (Width / 2) - 10, 16), rxCol, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, txText, bold, new Rectangle(Width / 2, 5, (Width / 2) - 10, 16), txCol, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // Chart area
            Rectangle chart = new Rectangle(10, 24, Width - 20, Math.Max(14, Height - 30));

            // Subtle dashed midline
            using (Pen grid = new Pen(_p.Separator, 1f))
            {
                grid.DashStyle = DashStyle.Dot;
                int midY = chart.Top + chart.Height / 2;
                g.DrawLine(grid, chart.Left, midY, chart.Right, midY);
                g.DrawLine(grid, chart.Left, chart.Bottom, chart.Right, chart.Bottom);
            }

            int count = Math.Max(_rx.Count, _tx.Count);
            if (count < 2)
            {
                TextRenderer.DrawText(
                    g,
                    L.T("collecting samples...", "сбор статистики..."),
                    Font,
                    chart,
                    _p.MutedText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            double maxVal = 10240.0; // min scale 10 KB/s so idle noise stays flat
            for (int i = 0; i < _rx.Count; i++) if (_rx[i] > maxVal) maxVal = _rx[i];
            for (int i = 0; i < _tx.Count; i++) if (_tx[i] > maxVal) maxVal = _tx[i];
            maxVal *= 1.15;

            DrawSeries(g, chart, _tx, maxVal, txCol, 34);
            DrawSeries(g, chart, _rx, maxVal, rxCol, 48);
        }

        private static void DrawSeries(Graphics g, Rectangle chart, List<double> values, double maxVal, Color color, int fillAlpha)
        {
            if (values == null || values.Count < 2) return;
            PointF[] pts = new PointF[values.Count];
            float dx = (float)chart.Width / (float)(values.Count - 1);
            for (int i = 0; i < values.Count; i++)
            {
                double norm = values[i] / maxVal;
                if (norm < 0) norm = 0;
                if (norm > 1) norm = 1;
                float x = chart.Left + i * dx;
                float y = chart.Bottom - (float)(norm * (chart.Height - 2));
                pts[i] = new PointF(x, y);
            }

            using (GraphicsPath area = new GraphicsPath())
            {
                area.AddLine(pts[0].X, chart.Bottom, pts[0].X, pts[0].Y);
                area.AddLines(pts);
                area.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, pts[pts.Length - 1].X, chart.Bottom);
                area.CloseFigure();
                using (LinearGradientBrush fb = new LinearGradientBrush(
                    chart,
                    Color.FromArgb(fillAlpha, color.R, color.G, color.B),
                    Color.FromArgb(4, color.R, color.G, color.B),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(fb, area);
                }
            }

            using (Pen lp = new Pen(color, 1.6f))
            {
                lp.LineJoin = LineJoin.Round;
                lp.StartCap = LineCap.Round;
                lp.EndCap = LineCap.Round;
                g.DrawLines(lp, pts);
            }
        }
    }

    public static class PingMonitor
    {
        public static async Task<int> PingAsync(string host)
        {
            string target = string.IsNullOrWhiteSpace(host) ? "1.1.1.1" : host.Trim();
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = await ping.SendPingAsync(target, 2000);
                    if (reply != null && reply.Status == IPStatus.Success)
                    {
                        return (int)reply.RoundtripTime;
                    }
                    return -1;
                }
            }
            catch
            {
                return -1;
            }
        }

        public static Color LatencyColor(int ms, Color fallback)
        {
            if (ms == int.MinValue) return fallback;
            if (ms < 0) return Color.FromArgb(239, 68, 68);
            if (ms < 60) return Color.FromArgb(16, 185, 129);
            if (ms < 150) return Color.FromArgb(245, 158, 11);
            return Color.FromArgb(239, 68, 68);
        }

        public static string Format(int ms)
        {
            if (ms == int.MinValue) return "—";
            if (ms < 0) return L.T("timeout", "тайм-аут");
            return ms.ToString(CultureInfo.InvariantCulture) + L.T(" ms", " мс");
        }
    }

    public static class WakeOnLanHelper
    {
        public static bool SendMagicPacket(string mac, out string error)
        {
            error = "";
            byte[] macBytes = ParseMac(mac);
            if (macBytes == null)
            {
                error = L.T("Invalid MAC address.", "Неверный MAC-адрес.");
                return false;
            }

            byte[] packet = new byte[102];
            for (int i = 0; i < 6; i++) packet[i] = 0xFF;
            for (int i = 1; i <= 16; i++)
            {
                Buffer.BlockCopy(macBytes, 0, packet, i * 6, 6);
            }

            int sent = 0;
            try
            {
                using (UdpClient udp = new UdpClient())
                {
                    udp.EnableBroadcast = true;
                    udp.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 9));
                    sent++;

                    // Also try directed subnet broadcast on active IPv4 LAN interfaces
                    foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (nic.OperationalStatus != OperationalStatus.Up) continue;
                        if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                            nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                        IPInterfaceProperties props = nic.GetIPProperties();
                        foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                            if (ua.IPv4Mask == null) continue;
                            IPAddress bcast = GetBroadcastAddress(ua.Address, ua.IPv4Mask);
                            if (bcast != null && !bcast.Equals(IPAddress.Broadcast))
                            {
                                try
                                {
                                    udp.Send(packet, packet.Length, new IPEndPoint(bcast, 9));
                                    sent++;
                                }
                                catch { }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (sent == 0)
                {
                    error = ex.Message;
                    return false;
                }
            }
            return sent > 0;
        }

        private static byte[] ParseMac(string mac)
        {
            if (string.IsNullOrWhiteSpace(mac)) return null;
            string hex = mac.Trim().Replace(":", "").Replace("-", "").Replace(".", "");
            if (hex.Length != 12) return null;
            byte[] bytes = new byte[6];
            for (int i = 0; i < 6; i++)
            {
                byte b;
                if (!byte.TryParse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
                    return null;
                bytes[i] = b;
            }
            return bytes;
        }

        private static IPAddress GetBroadcastAddress(IPAddress ip, IPAddress mask)
        {
            try
            {
                byte[] ipBytes = ip.GetAddressBytes();
                byte[] maskBytes = mask.GetAddressBytes();
                byte[] res = new byte[4];
                for (int i = 0; i < 4; i++)
                    res[i] = (byte)(ipBytes[i] | (maskBytes[i] ^ 255));
                return new IPAddress(res);
            }
            catch
            {
                return null;
            }
        }
    }

    public static class HomeNetworkHelper
    {
        public static List<string> GetActiveGatewayIps()
        {
            List<string> list = new List<string>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string desc = ((nic.Name ?? "") + " " + (nic.Description ?? "")).ToLowerInvariant();
                    if (desc.Contains("hyper-v") || desc.Contains("vethernet") || desc.Contains("virtual") ||
                        desc.Contains("wsl") || desc.Contains("vmware") || desc.Contains("tap") || desc.Contains("vpn"))
                        continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    {
                        if (gw == null || gw.Address == null) continue;
                        if (gw.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = gw.Address.ToString();
                        if (ip == "0.0.0.0") continue;
                        if (!list.Contains(ip)) list.Add(ip);
                    }
                }
            }
            catch { }
            return list;
        }

        public static string DetectDefaultGatewayIp()
        {
            List<string> gws = GetActiveGatewayIps();
            foreach (string ip in gws)
            {
                if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                    return ip;
            }
            return gws.Count > 0 ? gws[0] : "";
        }

        public static bool IsAtHome(string expectedGatewayIp)
        {
            if (string.IsNullOrWhiteSpace(expectedGatewayIp)) return true;
            string exp = expectedGatewayIp.Trim();
            List<string> gws = GetActiveGatewayIps();
            for (int i = 0; i < gws.Count; i++)
            {
                if (string.Equals(gws[i], exp, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }

    public class ProfileExportData
    {
        public string Format { get; set; }
        public int Version { get; set; }
        public string ExportedAtUtc { get; set; }
        public string RouterUrl { get; set; }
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
    }

    public static class ProfileIo
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static void ExportToFile(string path, AppConfig cfg)
        {
            // Explicitly excludes AccessTokenEncrypted, PasswordEncrypted, and Login.
            ProfileExportData data = new ProfileExportData
            {
                Format = "NetcrazeProfilesSettings",
                Version = 1,
                ExportedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                RouterUrl = cfg.RouterUrl ?? "",
                TargetPolicy = cfg.TargetPolicy ?? "",
                TargetPolicyLabel = cfg.TargetPolicyLabel ?? "",
                SaveConfigOnRouter = cfg.SaveConfigOnRouter,
                AutoSwitchEnabled = cfg.AutoSwitchEnabled,
                NotifyOnSwitch = cfg.NotifyOnSwitch,
                WatchedProcesses = cfg.WatchedProcesses ?? "",
                PollIntervalSec = cfg.PollIntervalSec,
                Language = cfg.Language ?? "en",
                Hotkey = cfg.Hotkey ?? "",
                HotkeyCycleAll = cfg.HotkeyCycleAll,
                CheckUpdates = cfg.CheckUpdates,
                PinnedMacs = cfg.PinnedMacs != null ? new List<string>(cfg.PinnedMacs) : new List<string>(),
                PolicyStyles = cfg.PolicyStyles != null ? new List<PolicyStyle>(cfg.PolicyStyles) : new List<PolicyStyle>(),
                AutoRules = cfg.AutoRules != null ? new List<AutoRule>(cfg.AutoRules) : new List<AutoRule>(),
                ScheduleRules = cfg.ScheduleRules != null ? new List<ScheduleRule>(cfg.ScheduleRules) : new List<ScheduleRule>(),
                NotifyWanChanges = cfg.NotifyWanChanges,
                FailoverEnabled = cfg.FailoverEnabled,
                FailoverPolicy = cfg.FailoverPolicy ?? "",
                PingHost = string.IsNullOrWhiteSpace(cfg.PingHost) ? "1.1.1.1" : cfg.PingHost.Trim(),
                HomeNetworkOnly = cfg.HomeNetworkOnly,
                HomeGatewayIp = cfg.HomeGatewayIp ?? ""
            };
            string json = Json.Serialize(data);
            File.WriteAllText(path, json, Encoding.UTF8);
        }

        public static void ImportFromFile(string path, AppConfig cfg)
        {
            string raw = File.ReadAllText(path, Encoding.UTF8);
            ProfileExportData data = Json.Deserialize<ProfileExportData>(raw);
            if (data == null || !string.Equals(data.Format, "NetcrazeProfilesSettings", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(L.T(
                    "Invalid Netcraze Profiles export file.",
                    "Некорректный файл экспорта Netcraze Profiles."));
            }

            if (!string.IsNullOrWhiteSpace(data.RouterUrl)) cfg.RouterUrl = data.RouterUrl.Trim().TrimEnd('/');
            cfg.TargetPolicy = data.TargetPolicy ?? "";
            cfg.TargetPolicyLabel = data.TargetPolicyLabel ?? "";
            cfg.SaveConfigOnRouter = data.SaveConfigOnRouter;
            cfg.AutoSwitchEnabled = data.AutoSwitchEnabled;
            cfg.NotifyOnSwitch = data.NotifyOnSwitch;
            cfg.WatchedProcesses = data.WatchedProcesses ?? "";
            cfg.PollIntervalSec = Math.Max(2, Math.Min(60, data.PollIntervalSec > 0 ? data.PollIntervalSec : 5));
            cfg.Language = string.IsNullOrWhiteSpace(data.Language) ? "en" : data.Language.Trim().ToLowerInvariant();
            cfg.Hotkey = data.Hotkey ?? "";
            cfg.HotkeyCycleAll = data.HotkeyCycleAll;
            cfg.CheckUpdates = data.CheckUpdates;
            cfg.PinnedMacs = data.PinnedMacs != null ? new List<string>(data.PinnedMacs) : new List<string>();
            cfg.PolicyStyles = data.PolicyStyles != null ? new List<PolicyStyle>(data.PolicyStyles) : new List<PolicyStyle>();
            cfg.AutoRules = data.AutoRules != null ? new List<AutoRule>(data.AutoRules) : new List<AutoRule>();
            cfg.ScheduleRules = data.ScheduleRules != null ? new List<ScheduleRule>(data.ScheduleRules) : new List<ScheduleRule>();
            cfg.NotifyWanChanges = data.NotifyWanChanges;
            cfg.FailoverEnabled = data.FailoverEnabled;
            cfg.FailoverPolicy = data.FailoverPolicy ?? "";
            cfg.PingHost = string.IsNullOrWhiteSpace(data.PingHost) ? "1.1.1.1" : data.PingHost.Trim();
            cfg.HomeNetworkOnly = data.HomeNetworkOnly;
            cfg.HomeGatewayIp = data.HomeGatewayIp ?? "";
        }
    }

    public class DayPillButton : Control
    {
        private readonly ThemePalette _p;
        private bool _checked;
        private bool _hovered;

        public bool Checked
        {
            get { return _checked; }
            set { if (_checked != value) { _checked = value; Invalidate(); } }
        }

        public DayPillButton(ThemePalette palette, string label, bool isChecked)
        {
            _p = palette;
            Text = label;
            _checked = isChecked;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = ThemeHelper.MakeFont(7.8f, FontStyle.Bold);
            Width = 28;
            Height = 26;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Color fill = _checked
                ? (_hovered ? _p.AccentHover : _p.Accent)
                : (_hovered ? _p.HoverBack : _p.Surface);
            Color border = _checked ? fill : _p.Border;
            Color textCol = _checked ? _p.AccentText : _p.MutedText;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush fb = new SolidBrush(fill))
            using (Pen bp = new Pen(border, 1f))
            {
                g.FillPath(fb, path);
                if (!_checked) g.DrawPath(bp, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, textCol, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    public class ScheduleForm : Form
    {
        private readonly ThemePalette _p;
        private readonly List<PolicyInfo> _policies;
        private readonly Panel _rowsPanel;
        private readonly List<ScheduleRow> _rows = new List<ScheduleRow>();

        private class ScheduleRow
        {
            public ModernToggleSwitch Toggle;
            public TextBox TxtStart;
            public TextBox TxtEnd;
            public DayPillButton[] Days;
            public ModernSelect CmbPolicy;
            public ModernButton BtnRemove;
            public Control[] All;
        }

        public List<ScheduleRule> ResultRules { get; private set; }

        public ScheduleForm(List<ScheduleRule> currentRules, List<PolicyInfo> policies)
        {
            _p = ThemeHelper.GetPalette(false);
            _policies = policies ?? new List<PolicyInfo>();

            Text = L.T("Policy Schedule (Time & Days)", "Расписание политик (время и дни)");
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            ClientSize = new Size(712, 444);
            Padding = new Padding(1, 0, 1, 1);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            Controls.Add(new FluentTitleBar(this, _p, Text, FluentGlyphs.Calendar));

            Label hint = new Label
            {
                Text = L.T(
                    "First matching active rule wins. Overnight ranges (e.g. 23:00 – 07:00) are supported.",
                    "Срабатывает первое активное правило. Поддерживаются ночные интервалы (например, 23:00 – 07:00)."),
                Left = 20,
                Top = 44,
                Width = 672,
                Height = 20,
                ForeColor = _p.MutedText,
                BackColor = Color.Transparent,
                Font = ThemeHelper.MakeFont(8.4f, FontStyle.Regular)
            };
            Controls.Add(hint);

            FluentCard card = new FluentCard(_p)
            {
                Left = 18,
                Top = 70,
                Width = ClientSize.Width - 36,
                Height = 300,
                CornerRadius = 9
            };
            card.AddDivider(32);

            Font hdrFont = ThemeHelper.MakeFont(8.0f, FontStyle.Bold);
            card.Controls.Add(new Label { Text = L.T("Time (HH:mm)", "Время (ЧЧ:мм)"), Left = 60, Top = 8, Width = 136, Height = 18, ForeColor = _p.MutedText, BackColor = Color.Transparent, Font = hdrFont });
            card.Controls.Add(new Label { Text = L.T("Days of week", "Дни недели"), Left = 202, Top = 8, Width = 210, Height = 18, ForeColor = _p.MutedText, BackColor = Color.Transparent, Font = hdrFont });
            card.Controls.Add(new Label { Text = L.T("Target policy", "Политика"), Left = 428, Top = 8, Width = 186, Height = 18, ForeColor = _p.MutedText, BackColor = Color.Transparent, Font = hdrFont });

            _rowsPanel = new Panel
            {
                Left = 6,
                Top = 36,
                Width = card.Width - 12,
                Height = card.Height - 44,
                AutoScroll = true,
                BackColor = _p.Surface
            };
            card.Controls.Add(_rowsPanel);
            Controls.Add(card);

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = _p.Surface };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnAdd = new ModernButton(_p, false)
            {
                Text = L.T("+ Add schedule", "+ Добавить"),
                Left = 18,
                Top = 12,
                Width = 128,
                Height = 32
            };
            btnAdd.Click += (s, e) => AddRow(new ScheduleRule { StartTime = "23:00", EndTime = "07:00", DaysMask = 127, PolicyId = "", Enabled = true });

            ModernButton btnCancel = new ModernButton(_p, false)
            {
                Text = L.Cancel,
                Left = ClientSize.Width - 18 - 96,
                Top = 12,
                Width = 96,
                Height = 32,
                DialogResult = DialogResult.Cancel
            };
            ModernButton btnSave = new ModernButton(_p, true)
            {
                Text = L.Save,
                Left = btnCancel.Left - 10 - 104,
                Top = 12,
                Width = 104,
                Height = 32
            };
            btnSave.Click += OnSave;

            footer.Controls.Add(btnAdd);
            footer.Controls.Add(btnSave);
            footer.Controls.Add(btnCancel);
            Controls.Add(footer);
            AcceptButton = btnSave;
            CancelButton = btnCancel;

            if (currentRules != null)
            {
                foreach (ScheduleRule r in currentRules)
                {
                    if (r != null) AddRow(r);
                }
            }
            if (_rows.Count == 0)
            {
                AddRow(new ScheduleRule { StartTime = "23:00", EndTime = "07:00", DaysMask = 127, PolicyId = "", Enabled = true });
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            FluentNative.ScaleFormForDpi(this);
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen bp = new Pen(_p.Border, 1f))
                e.Graphics.DrawRectangle(bp, 0, 0, Width - 1, Height - 1);
        }

        private void AddRow(ScheduleRule rule)
        {
            string[] dayLabels = L.IsRu
                ? new string[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" }
                : new string[] { "M", "T", "W", "T", "F", "S", "S" };

            ScheduleRow row = new ScheduleRow();
            row.Toggle = new ModernToggleSwitch(_p) { Checked = rule.Enabled, Width = 42, Height = 28 };

            row.TxtStart = new TextBox { BorderStyle = BorderStyle.None, Text = rule.StartTime ?? "09:00", TextAlign = HorizontalAlignment.Center, MaxLength = 5 };
            ModernFieldHost hostStart = new ModernFieldHost(_p, row.TxtStart, 0, 0, 56, 29, new Padding(4, 6, 4, 5));

            Label dash = new Label { Text = "–", Width = 14, Height = 29, TextAlign = ContentAlignment.MiddleCenter, ForeColor = _p.MutedText, BackColor = Color.Transparent };

            row.TxtEnd = new TextBox { BorderStyle = BorderStyle.None, Text = rule.EndTime ?? "18:00", TextAlign = HorizontalAlignment.Center, MaxLength = 5 };
            ModernFieldHost hostEnd = new ModernFieldHost(_p, row.TxtEnd, 0, 0, 56, 29, new Padding(4, 6, 4, 5));

            row.Days = new DayPillButton[7];
            for (int i = 0; i < 7; i++)
            {
                bool on = (rule.DaysMask & (1 << i)) != 0;
                row.Days[i] = new DayPillButton(_p, dayLabels[i], on);
            }

            row.CmbPolicy = new ModernSelect(_p, false) { Width = 186, Height = 29, MinDropDownWidth = 186 };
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

            row.BtnRemove = new ModernButton(_p, false)
            {
                Text = ThemeHelper.HasIconFont ? "" : "×",
                IconGlyph = ThemeHelper.HasIconFont ? FluentGlyphs.Close : "",
                Width = 30,
                Height = 29,
                Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular)
            };
            row.BtnRemove.Click += (s, e) => RemoveRow(row);

            List<Control> all = new List<Control>();
            all.Add(row.Toggle);
            all.Add(hostStart);
            all.Add(dash);
            all.Add(hostEnd);
            for (int i = 0; i < 7; i++) all.Add(row.Days[i]);
            all.Add(row.CmbPolicy);
            all.Add(row.BtnRemove);
            row.All = all.ToArray();

            _rows.Add(row);
            foreach (Control c in row.All) _rowsPanel.Controls.Add(c);
            RelayoutRows();
        }

        private void RemoveRow(ScheduleRow row)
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
            int y = 6 - _rowsPanel.VerticalScroll.Value;
            foreach (ScheduleRow r in _rows)
            {
                r.Toggle.Left = 6; r.Toggle.Top = y + 1;
                r.All[1].Left = 54; r.All[1].Top = y;
                r.All[2].Left = 112; r.All[2].Top = y;
                r.All[3].Left = 128; r.All[3].Top = y;

                int dx = 196;
                for (int i = 0; i < 7; i++)
                {
                    r.Days[i].Left = dx;
                    r.Days[i].Top = y + 1;
                    dx += 31;
                }

                r.CmbPolicy.Left = 422; r.CmbPolicy.Top = y;
                r.BtnRemove.Left = 616; r.BtnRemove.Top = y;
                y += 38;
            }
        }

        private void OnSave(object sender, EventArgs e)
        {
            List<ScheduleRule> res = new List<ScheduleRule>();
            foreach (ScheduleRow r in _rows)
            {
                string st = r.TxtStart.Text.Trim();
                string en = r.TxtEnd.Text.Trim();
                if (string.IsNullOrEmpty(st) && string.IsNullOrEmpty(en)) continue;
                TimeSpan t1, t2;
                if (!ScheduleRule.TryParseTime(st, out t1) || !ScheduleRule.TryParseTime(en, out t2))
                {
                    MessageBox.Show(
                        L.T("Invalid time format. Use HH:mm (e.g. 23:00).", "Неверный формат времени. Используйте ЧЧ:мм (например, 23:00)."),
                        "Netcraze Profiles",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                int mask = 0;
                for (int i = 0; i < 7; i++)
                {
                    if (r.Days[i].Checked) mask |= (1 << i);
                }
                PolicyInfo pol = r.CmbPolicy.SelectedItem as PolicyInfo;
                res.Add(new ScheduleRule
                {
                    StartTime = t1.Hours.ToString("00") + ":" + t1.Minutes.ToString("00"),
                    EndTime = t2.Hours.ToString("00") + ":" + t2.Minutes.ToString("00"),
                    DaysMask = mask,
                    PolicyId = pol != null ? (pol.Id ?? "") : "",
                    Enabled = r.Toggle.Checked
                });
            }
            ResultRules = res;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
