using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace NetcrazeProfiles
{
    public class RatePoint
    {
        public DateTime Utc;
        public double Rx;
        public double Tx;

        public RatePoint(DateTime utc, double rx, double tx)
        {
            Utc = utc;
            Rx = rx;
            Tx = tx;
        }
    }

    public class WanSeries
    {
        public const int MaxAgeSeconds = 900; // 15 minutes

        public string Id;
        public string DisplayName;
        public bool IsDefaultGw;
        public bool Connected;
        public double RxRate;
        public double TxRate;
        public double PeakRx;
        public double PeakTx;
        public long SessionRxBytes;
        public long SessionTxBytes;
        public bool HasSpeed;
        public List<RatePoint> History = new List<RatePoint>();

        public void AddSample(DateTime nowUtc, double rx, double tx)
        {
            if (rx < 0) rx = 0;
            if (tx < 0) tx = 0;
            RxRate = rx;
            TxRate = tx;
            if (rx > PeakRx) PeakRx = rx;
            if (tx > PeakTx) PeakTx = tx;
            HasSpeed = true;
            History.Add(new RatePoint(nowUtc, rx, tx));
            Prune(nowUtc);
        }

        public void Prune(DateTime nowUtc)
        {
            DateTime cutoff = nowUtc.AddSeconds(-MaxAgeSeconds);
            int removeCount = 0;
            while (removeCount < History.Count && History[removeCount].Utc < cutoff)
                removeCount++;
            if (removeCount > 0)
                History.RemoveRange(0, removeCount);
            if (History.Count > 1000)
                History.RemoveRange(0, History.Count - 1000);
        }

        public List<RatePoint> GetWindow(DateTime nowUtc, TimeSpan window)
        {
            DateTime cutoff = nowUtc - window;
            List<RatePoint> result = new List<RatePoint>();
            for (int i = 0; i < History.Count; i++)
            {
                if (History[i].Utc >= cutoff)
                    result.Add(History[i]);
            }
            return result;
        }

        public List<double> GetRecentRx(int maxCount)
        {
            List<double> list = new List<double>();
            int start = Math.Max(0, History.Count - maxCount);
            for (int i = start; i < History.Count; i++) list.Add(History[i].Rx);
            return list;
        }

        public List<double> GetRecentTx(int maxCount)
        {
            List<double> list = new List<double>();
            int start = Math.Max(0, History.Count - maxCount);
            for (int i = start; i < History.Count; i++) list.Add(History[i].Tx);
            return list;
        }

        public static double GetWindowPeak(List<RatePoint> pts)
        {
            double peak = 0;
            if (pts == null) return 0;
            for (int i = 0; i < pts.Count; i++)
            {
                if (pts[i].Rx > peak) peak = pts[i].Rx;
                if (pts[i].Tx > peak) peak = pts[i].Tx;
            }
            return peak;
        }
    }

    public class PingPoint
    {
        public DateTime Utc;
        public int Ms; // -1 = timeout/loss

        public PingPoint(DateTime utc, int ms)
        {
            Utc = utc;
            Ms = ms;
        }
    }

    public class PingStats
    {
        public int CurrentMs = int.MinValue;
        public int MinMs;
        public int AvgMs;
        public int MaxMs;
        public int JitterMs;
        public double LossPct;
        public int TotalSamples;
        public int LostSamples;
        public bool HasData;
    }

    public class PingTracker
    {
        public const int MaxAgeSeconds = 900; // 15 minutes
        private readonly List<PingPoint> _history = new List<PingPoint>();
        private int _lastMs = int.MinValue;

        public int CurrentMs { get { return _lastMs; } }
        public int Count { get { return _history.Count; } }

        public void Reset()
        {
            _history.Clear();
            _lastMs = int.MinValue;
        }

        public void Add(int ms, DateTime nowUtc)
        {
            _lastMs = ms;
            _history.Add(new PingPoint(nowUtc, ms));
            Prune(nowUtc);
        }

        private void Prune(DateTime nowUtc)
        {
            DateTime cutoff = nowUtc.AddSeconds(-MaxAgeSeconds);
            int removeCount = 0;
            while (removeCount < _history.Count && _history[removeCount].Utc < cutoff)
                removeCount++;
            if (removeCount > 0)
                _history.RemoveRange(0, removeCount);
            if (_history.Count > 1000)
                _history.RemoveRange(0, _history.Count - 1000);
        }

        public List<PingPoint> GetWindow(DateTime nowUtc, TimeSpan window)
        {
            DateTime cutoff = nowUtc - window;
            List<PingPoint> result = new List<PingPoint>();
            for (int i = 0; i < _history.Count; i++)
            {
                if (_history[i].Utc >= cutoff)
                    result.Add(_history[i]);
            }
            return result;
        }

        public List<PingPoint> GetRecent(int maxCount)
        {
            List<PingPoint> result = new List<PingPoint>();
            int start = Math.Max(0, _history.Count - maxCount);
            for (int i = start; i < _history.Count; i++)
                result.Add(_history[i]);
            return result;
        }

        public PingStats GetStats(DateTime nowUtc, TimeSpan window)
        {
            return ComputeStats(GetWindow(nowUtc, window), _lastMs);
        }

        public static PingStats ComputeStats(List<PingPoint> pts, int currentMs)
        {
            PingStats st = new PingStats();
            st.CurrentMs = currentMs;
            if (pts == null || pts.Count == 0) return st;

            st.TotalSamples = pts.Count;
            int min = int.MaxValue;
            int max = 0;
            long sum = 0;
            int ok = 0;
            int lost = 0;
            int prevOk = -1;
            long jitterSum = 0;
            int jitterCount = 0;

            for (int i = 0; i < pts.Count; i++)
            {
                int v = pts[i].Ms;
                if (v < 0)
                {
                    lost++;
                }
                else
                {
                    ok++;
                    sum += v;
                    if (v < min) min = v;
                    if (v > max) max = v;
                    if (prevOk >= 0)
                    {
                        jitterSum += Math.Abs(v - prevOk);
                        jitterCount++;
                    }
                    prevOk = v;
                }
            }

            st.LostSamples = lost;
            st.LossPct = pts.Count > 0 ? (lost * 100.0 / pts.Count) : 0.0;
            if (jitterCount > 0)
                st.JitterMs = (int)Math.Round((double)jitterSum / jitterCount);
            if (ok > 0)
            {
                st.MinMs = min;
                st.MaxMs = max;
                st.AvgMs = (int)Math.Round((double)sum / ok);
                st.HasData = true;
            }
            else if (lost > 0)
            {
                st.HasData = true;
            }
            return st;
        }
    }

    public class PolicyEvent
    {
        public DateTime Utc;
        public string Label;
        public int ColorArgb;

        public PolicyEvent(DateTime utc, string label, int colorArgb)
        {
            Utc = utc;
            Label = label ?? "";
            ColorArgb = colorArgb;
        }
    }

    public class PolicyEventTracker
    {
        public const int MaxAgeSeconds = 900;
        private readonly List<PolicyEvent> _events = new List<PolicyEvent>();

        public void Clear()
        {
            _events.Clear();
        }

        public void Add(DateTime utc, string label, int colorArgb)
        {
            if (string.IsNullOrWhiteSpace(label)) return;
            _events.Add(new PolicyEvent(utc, label.Trim(), colorArgb));
            Prune(utc);
        }

        private void Prune(DateTime nowUtc)
        {
            DateTime cutoff = nowUtc.AddSeconds(-MaxAgeSeconds);
            int remove = 0;
            while (remove < _events.Count && _events[remove].Utc < cutoff)
                remove++;
            if (remove > 0) _events.RemoveRange(0, remove);
            if (_events.Count > 100) _events.RemoveRange(0, _events.Count - 100);
        }

        public List<PolicyEvent> GetWindow(DateTime nowUtc, TimeSpan window)
        {
            DateTime cutoff = nowUtc - window;
            List<PolicyEvent> outList = new List<PolicyEvent>();
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i].Utc >= cutoff)
                    outList.Add(_events[i]);
            }
            return outList;
        }
    }

    public class SceneDeviceTarget
    {
        public string Mac { get; set; }
        public string Name { get; set; }
        public string Policy { get; set; }

        public SceneDeviceTarget()
        {
            Mac = "";
            Name = "";
            Policy = "";
        }
    }

    public class SceneRule
    {
        public string Name { get; set; }
        public List<SceneDeviceTarget> Targets { get; set; }

        public SceneRule()
        {
            Name = "";
            Targets = new List<SceneDeviceTarget>();
        }
    }

    public class RouterSystemStats
    {
        public double CpuPct;
        public double RamPct;
        public long MemUsedBytes;
        public long MemTotalBytes;
        public long UptimeSec;
        public string Model = "";
        public string Hostname = "";
        public bool Valid;
    }

    public class SysPoint
    {
        public DateTime Utc;
        public double CpuPct;
        public double RamPct;

        public SysPoint(DateTime utc, double cpuPct, double ramPct)
        {
            Utc = utc;
            CpuPct = cpuPct;
            RamPct = ramPct;
        }
    }

    public class SystemStatsTracker
    {
        public const int MaxAgeSeconds = 900; // 15 minutes
        private readonly List<SysPoint> _history = new List<SysPoint>();

        public bool HasData { get; private set; }
        public double CpuPct { get; private set; }
        public double RamPct { get; private set; }
        public long MemUsedBytes { get; private set; }
        public long MemTotalBytes { get; private set; }
        public long UptimeSec { get; private set; }
        public string Model { get; private set; }
        public string Hostname { get; private set; }
        public int Count { get { return _history.Count; } }

        public SystemStatsTracker()
        {
            Model = "";
            Hostname = "";
        }

        public void Reset()
        {
            _history.Clear();
            HasData = false;
            CpuPct = 0;
            RamPct = 0;
            MemUsedBytes = 0;
            MemTotalBytes = 0;
            UptimeSec = 0;
            Model = "";
            Hostname = "";
        }

        public void Add(RouterSystemStats stats, DateTime nowUtc)
        {
            if (stats == null || !stats.Valid) return;
            CpuPct = ClampPct(stats.CpuPct);
            RamPct = ClampPct(stats.RamPct);
            MemUsedBytes = stats.MemUsedBytes;
            MemTotalBytes = stats.MemTotalBytes;
            if (stats.UptimeSec > 0) UptimeSec = stats.UptimeSec;
            if (!string.IsNullOrWhiteSpace(stats.Model)) Model = stats.Model.Trim();
            if (!string.IsNullOrWhiteSpace(stats.Hostname)) Hostname = stats.Hostname.Trim();
            HasData = true;
            _history.Add(new SysPoint(nowUtc, CpuPct, RamPct));
            Prune(nowUtc);
        }

        private void Prune(DateTime nowUtc)
        {
            DateTime cutoff = nowUtc.AddSeconds(-MaxAgeSeconds);
            int removeCount = 0;
            while (removeCount < _history.Count && _history[removeCount].Utc < cutoff)
                removeCount++;
            if (removeCount > 0)
                _history.RemoveRange(0, removeCount);
            if (_history.Count > 1000)
                _history.RemoveRange(0, _history.Count - 1000);
        }

        public List<SysPoint> GetWindow(DateTime nowUtc, TimeSpan window)
        {
            DateTime cutoff = nowUtc - window;
            List<SysPoint> result = new List<SysPoint>();
            for (int i = 0; i < _history.Count; i++)
            {
                if (_history[i].Utc >= cutoff)
                    result.Add(_history[i]);
            }
            return result;
        }

        public List<double> GetRecentCpu(int maxCount)
        {
            List<double> list = new List<double>();
            int start = Math.Max(0, _history.Count - maxCount);
            for (int i = start; i < _history.Count; i++) list.Add(_history[i].CpuPct);
            return list;
        }

        public List<double> GetRecentRam(int maxCount)
        {
            List<double> list = new List<double>();
            int start = Math.Max(0, _history.Count - maxCount);
            for (int i = start; i < _history.Count; i++) list.Add(_history[i].RamPct);
            return list;
        }

        private static double ClampPct(double v)
        {
            if (v < 0) return 0;
            if (v > 100) return 100;
            return v;
        }

        [ThreadStatic]
        private static JavaScriptSerializer _threadJson;

        public static RouterSystemStats ParseJson(string raw)
        {
            RouterSystemStats st = new RouterSystemStats();
            if (string.IsNullOrWhiteSpace(raw)) return st;
            try
            {
                JavaScriptSerializer js = _threadJson;
                if (js == null)
                {
                    js = new JavaScriptSerializer();
                    _threadJson = js;
                }
                Dictionary<string, object> d = js.Deserialize<Dictionary<string, object>>(raw);
                if (d == null || d.ContainsKey("status")) return st;

                bool hasCpu = false;
                double cpu = TryGetDouble(d, "cpuload", out hasCpu);
                if (hasCpu) st.CpuPct = ClampPct(cpu);

                bool hasRam = false;
                long memTotal = 0;
                long memUsed = 0;

                // Format 1: KeeneticOS "memory": "used/total" (usually in KB)
                string memStr = TryGetString(d, "memory");
                if (!string.IsNullOrEmpty(memStr) && memStr.Contains("/"))
                {
                    string[] parts = memStr.Split('/');
                    if (parts.Length == 2)
                    {
                        long pUsed, pTotal;
                        if (long.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out pUsed) &&
                            long.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out pTotal) &&
                            pTotal > 0)
                        {
                            long scale = pTotal < 16777216L ? 1024L : 1L;
                            memUsed = pUsed * scale;
                            memTotal = pTotal * scale;
                            hasRam = true;
                        }
                    }
                }

                // Format 2: KeeneticOS memtotal / memfree / memcache / membuffers (usually in KB)
                if (!hasRam)
                {
                    bool hasTot, hasFree, hasCache, hasBuf;
                    long tot = TryGetLong(d, "memtotal", out hasTot);
                    long free = TryGetLong(d, "memfree", out hasFree);
                    long cache = TryGetLong(d, "memcache", out hasCache);
                    long buf = TryGetLong(d, "membuffers", out hasBuf);
                    if (hasTot && tot > 0 && hasFree)
                    {
                        long used = tot - free - (hasCache ? cache : 0) - (hasBuf ? buf : 0);
                        if (used < 0) used = tot - free;
                        if (used < 0) used = 0;
                        if (used > tot) used = tot;
                        long scale = tot < 16777216L ? 1024L : 1L;
                        memUsed = used * scale;
                        memTotal = tot * scale;
                        hasRam = true;
                    }
                }

                if (hasRam && memTotal > 0)
                {
                    st.MemUsedBytes = memUsed;
                    st.MemTotalBytes = memTotal;
                    st.RamPct = ClampPct((double)memUsed * 100.0 / (double)memTotal);
                }

                bool hasUp;
                long up = TryGetLong(d, "uptime", out hasUp);
                if (hasUp && up > 0) st.UptimeSec = up;

                st.Model = TryGetString(d, "model");
                if (string.IsNullOrEmpty(st.Model)) st.Model = TryGetString(d, "description");
                st.Hostname = TryGetString(d, "hostname");

                st.Valid = hasCpu || hasRam;
            }
            catch
            {
            }
            return st;
        }

        private static string TryGetString(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return d[key].ToString().Trim();
        }

        private static long TryGetLong(Dictionary<string, object> d, string key, out bool ok)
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
                long p;
                if (long.TryParse(d[key].ToString().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out p))
                {
                    ok = true;
                    return p;
                }
                return 0;
            }
        }

        private static double TryGetDouble(Dictionary<string, object> d, string key, out bool ok)
        {
            ok = false;
            if (d == null || !d.ContainsKey(key) || d[key] == null) return 0;
            try
            {
                double v = Convert.ToDouble(d[key], CultureInfo.InvariantCulture);
                ok = true;
                return v;
            }
            catch
            {
                double p;
                if (double.TryParse(d[key].ToString().Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out p))
                {
                    ok = true;
                    return p;
                }
                return 0;
            }
        }
    }

    public static class TelemetryFormat
    {
        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024L)
                return bytes.ToString(CultureInfo.InvariantCulture) + L.T(" B", " Б");
            double kb = bytes / 1024.0;
            if (kb < 1024.0)
                return kb.ToString(kb < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + L.T(" KB", " КБ");
            double mb = kb / 1024.0;
            if (mb < 1024.0)
                return mb.ToString(mb < 10 ? "0.00" : (mb < 100 ? "0.0" : "0"), CultureInfo.InvariantCulture) + L.T(" MB", " МБ");
            double gb = mb / 1024.0;
            return gb.ToString(gb < 10 ? "0.00" : "0.0", CultureInfo.InvariantCulture) + L.T(" GB", " ГБ");
        }

        public static string FormatUptime(long uptimeSec)
        {
            if (uptimeSec <= 0) return "—";
            long days = uptimeSec / 86400;
            long hours = (uptimeSec % 86400) / 3600;
            long mins = (uptimeSec % 3600) / 60;
            if (days > 0)
                return days + L.T("d ", "д ") + hours + L.T("h ", "ч ") + mins + L.T("m", "м");
            if (hours > 0)
                return hours + L.T("h ", "ч ") + mins + L.T("m", "м");
            return Math.Max(1, mins) + L.T("m", "м");
        }

        public static string ShortWanName(string displayName, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return "WAN";
            string s = displayName.Trim();
            if (s.Length <= maxLen) return s;
            return s.Substring(0, Math.Max(1, maxLen - 1)) + "…";
        }
    }
}
