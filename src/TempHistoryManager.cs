using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PCMonitor
{
    static class TempHistoryManager
    {
        private const int SampleIntervalSeconds = 300; // 5 minutes
        private const int MinStartupSkipMinutes = 4;
        private const int RecentRetentionHours = 24;    // Detailed 5-min samples kept 24 hours
        private const int MaxRecentSamples = 288;       // 24 hours * 12 samples/hour
        private const int RetentionDays = 730;          // 2 years of daily/weekly averages
        private const int RetentionMonths = 24;         // 2 years of monthly averages
        private const int DailyViewCount = 730;
        private const int WeeklyViewCount = 105;

        private static readonly object DataLock = new object();

        private static readonly string[] MonthNamesEs = new string[]
        {
            "Ene", "Feb", "Mar", "Abr", "May", "Jun",
            "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"
        };

        private class TierAccum
        {
            public double CpuSum = 0;
            public int CpuCnt = 0;
            public double CpuMax = -1;
            public double GpuSum = 0;
            public int GpuCnt = 0;
            public double GpuMax = -1;

            public bool HasAny
            {
                get { return CpuCnt > 0 || GpuCnt > 0; }
            }

            public void AddCpuSample(double cpuTemp)
            {
                if (IsValidTemp(cpuTemp))
                {
                    CpuSum += cpuTemp;
                    CpuCnt++;
                    if (cpuTemp > CpuMax) CpuMax = cpuTemp;
                }
            }

            public void AddGpuSample(double gpuTemp)
            {
                if (IsValidTemp(gpuTemp))
                {
                    GpuSum += gpuTemp;
                    GpuCnt++;
                    if (gpuTemp > GpuMax) GpuMax = gpuTemp;
                }
            }

            public void AddAggregateFromDay(TierAccum dayTier)
            {
                if (dayTier == null) return;
                if (dayTier.CpuCnt > 0)
                {
                    double avg = dayTier.CpuSum / dayTier.CpuCnt;
                    CpuSum += avg;
                    CpuCnt++;
                    if (dayTier.CpuMax > CpuMax) CpuMax = dayTier.CpuMax;
                }
                if (dayTier.GpuCnt > 0)
                {
                    double avg = dayTier.GpuSum / dayTier.GpuCnt;
                    GpuSum += avg;
                    GpuCnt++;
                    if (dayTier.GpuMax > GpuMax) GpuMax = dayTier.GpuMax;
                }
            }

            public void MergeArchive(TierAccum other)
            {
                if (other == null) return;
                if (other.CpuCnt > 0)
                {
                    CpuSum += other.CpuSum;
                    CpuCnt += other.CpuCnt;
                    if (other.CpuMax > CpuMax) CpuMax = other.CpuMax;
                }
                if (other.GpuCnt > 0)
                {
                    GpuSum += other.GpuSum;
                    GpuCnt += other.GpuCnt;
                    if (other.GpuMax > GpuMax) GpuMax = other.GpuMax;
                }
            }
        }

        private class DayRecord
        {
            public string DateKey = "";
            public TierAccum Idle = new TierAccum();
            public TierAccum Medium = new TierAccum();
            public TierAccum High = new TierAccum();

            public TierAccum GetTier(string tier)
            {
                if (tier == "idle") return Idle;
                if (tier == "high") return High;
                return Medium;
            }
        }

        private class MonthArchiveRecord
        {
            public string MonthKey = "";
            public TierAccum Idle = new TierAccum();
            public TierAccum Medium = new TierAccum();
            public TierAccum High = new TierAccum();

            public TierAccum GetTier(string tier)
            {
                if (tier == "idle") return Idle;
                if (tier == "high") return High;
                return Medium;
            }
        }

        private class RecentSample
        {
            public long Ts = 0;
            public string Date = "";
            public string Time = "";
            public string Tier = "medium";
            public string CpuTier = "medium";
            public string GpuTier = "medium";
            public double CpuTemp = -1;
            public double GpuTemp = -1;
            public double CpuLoad = -1;
            public double GpuLoad = -1;
        }

        private static readonly List<RecentSample> Recent = new List<RecentSample>();
        private static readonly Dictionary<string, DayRecord> Days = new Dictionary<string, DayRecord>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MonthArchiveRecord> Months = new Dictionary<string, MonthArchiveRecord>(StringComparer.Ordinal);
        private static long LastSampleTsMs = 0;
        private static DateTime NextSampleUtc = DateTime.UtcNow.AddSeconds(20);
        private static RecentSample LastLiveSample = null;
        private static bool Initialized = false;

        private static string HistoryPath
        {
            get
            {
                string baseDir = Program.BaseDir;
                if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "temp_history.json");
            }
        }

        private static bool IsValidTemp(double t)
        {
            return !double.IsNaN(t) && !double.IsInfinity(t) && t > 5.0 && t < 125.0;
        }

        private static long ToUnixMs(DateTime utc)
        {
            return (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        private static string ClassifyCpuTier(double cpuUsage)
        {
            double c = cpuUsage >= 0 ? cpuUsage : 0;
            if (c < 15.0) return "idle";
            if (c >= 55.0) return "high";
            return "medium";
        }

        private static string ClassifyGpuTier(double gpuUsage)
        {
            double g = gpuUsage >= 0 ? gpuUsage : 0;
            if (g < 15.0) return "idle";
            if (g >= 50.0) return "high";
            return "medium";
        }

        public static void Init()
        {
            lock (DataLock)
            {
                if (Initialized) return;
                Initialized = true;
                LoadLocked();
            }
        }

        public static void RunLoop()
        {
            Init();

            PerformanceCounter cpuCounter = null;
            try
            {
                cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                cpuCounter.NextValue();
            }
            catch { cpuCounter = null; }

            // Wait ~20 seconds after startup so drivers/Afterburner settle
            DateTime waitUntil = DateTime.UtcNow.AddSeconds(20);
            lock (DataLock)
            {
                NextSampleUtc = waitUntil;
            }
            if (!SleepUntil(waitUntil))
            {
                DisposeCounter(cpuCounter);
                return;
            }

            // Initial sample only if last sample was older than 4 min
            bool needInitial = true;
            lock (DataLock)
            {
                if (LastSampleTsMs > 0)
                {
                    long nowMs = ToUnixMs(DateTime.UtcNow);
                    long maxWaitMs = (long)SampleIntervalSeconds * 1000L;
                    if (nowMs >= LastSampleTsMs && (nowMs - LastSampleTsMs) < (long)MinStartupSkipMinutes * 60L * 1000L)
                    {
                        needInitial = false;
                        long targetMs = LastSampleTsMs + maxWaitMs;
                        long waitMs = targetMs - nowMs;
                        if (waitMs < 5000) waitMs = 5000;
                        if (waitMs > maxWaitMs) waitMs = maxWaitMs;
                        NextSampleUtc = DateTime.UtcNow.AddMilliseconds(waitMs);
                    }
                }
            }

            if (needInitial && Program.Running)
            {
                try
                {
                    CaptureAndRecord(true, cpuCounter);
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("TempHistoryManager.InitialSample", ex);
                }
                lock (DataLock)
                {
                    NextSampleUtc = DateTime.UtcNow.AddSeconds(SampleIntervalSeconds);
                }
            }

            while (Program.Running)
            {
                DateTime targetUtc;
                lock (DataLock)
                {
                    targetUtc = NextSampleUtc;
                }
                if (!SleepUntil(targetUtc)) break;

                try
                {
                    CaptureAndRecord(true, cpuCounter);
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("TempHistoryManager.LoopSample", ex);
                }

                lock (DataLock)
                {
                    NextSampleUtc = DateTime.UtcNow.AddSeconds(SampleIntervalSeconds);
                }
            }

            DisposeCounter(cpuCounter);
        }

        private static bool SleepUntil(DateTime targetUtc)
        {
            while (Program.Running)
            {
                TimeSpan rem = targetUtc - DateTime.UtcNow;
                if (rem.TotalMilliseconds <= 0) return true;
                int remMs = rem.TotalMilliseconds > int.MaxValue ? int.MaxValue : (int)Math.Ceiling(rem.TotalMilliseconds);
                if (remMs < 50) remMs = 50;
                if (Program.ShutdownEvent.WaitOne(remMs)) return false;
            }
            return false;
        }

        private static void DisposeCounter(PerformanceCounter pc)
        {
            if (pc != null)
            {
                try { pc.Dispose(); } catch { }
            }
        }

        private static RecentSample CaptureAndRecord(bool smoothed, PerformanceCounter cpuFallbackCounter)
        {
            int count = smoothed ? 3 : 1;
            double cpuTempSum = 0; int cpuTempCnt = 0;
            double gpuTempSum = 0; int gpuTempCnt = 0;
            double cpuLoadSum = 0; int cpuLoadCnt = 0;
            double gpuLoadSum = 0; int gpuLoadCnt = 0;

            for (int i = 0; i < count; i++)
            {
                if (!Program.Running && smoothed) break;

                double ct, cu, gt, gu;
                Program.ReadCurrentThermalSnapshot(out ct, out cu, out gt, out gu);

                if (cu < 0 && cpuFallbackCounter != null)
                {
                    try
                    {
                        float fv = cpuFallbackCounter.NextValue();
                        if (!float.IsNaN(fv) && !float.IsInfinity(fv) && fv >= 0 && fv <= 100)
                        {
                            cu = fv;
                        }
                    }
                    catch { }
                }

                if (IsValidTemp(ct)) { cpuTempSum += ct; cpuTempCnt++; }
                if (IsValidTemp(gt)) { gpuTempSum += gt; gpuTempCnt++; }
                if (cu >= 0 && cu <= 100) { cpuLoadSum += cu; cpuLoadCnt++; }
                if (gu >= 0 && gu <= 100) { gpuLoadSum += gu; gpuLoadCnt++; }

                if (i < count - 1)
                {
                    Thread.Sleep(2000);
                }
            }

            if (cpuTempCnt == 0 && gpuTempCnt == 0)
            {
                return null;
            }

            DateTime nowUtc = DateTime.UtcNow;
            DateTime nowLocal = DateTime.Now;
            double avgCpuTemp = cpuTempCnt > 0 ? Math.Round(cpuTempSum / cpuTempCnt, 1) : -1;
            double avgGpuTemp = gpuTempCnt > 0 ? Math.Round(gpuTempSum / gpuTempCnt, 1) : -1;
            double avgCpuLoad = cpuLoadCnt > 0 ? Math.Round(cpuLoadSum / cpuLoadCnt, 1) : -1;
            double avgGpuLoad = gpuLoadCnt > 0 ? Math.Round(gpuLoadSum / gpuLoadCnt, 1) : -1;
            string cpuTier = ClassifyCpuTier(avgCpuLoad);
            string gpuTier = ClassifyGpuTier(avgGpuLoad);

            RecentSample sample = new RecentSample();
            sample.Ts = ToUnixMs(nowUtc);
            sample.Date = nowLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            sample.Time = nowLocal.ToString("HH:mm", CultureInfo.InvariantCulture);
            sample.CpuTier = cpuTier;
            sample.GpuTier = gpuTier;
            sample.Tier = (cpuTier == "high" || gpuTier == "high") ? "high" : ((cpuTier == "medium" || gpuTier == "medium") ? "medium" : "idle");
            sample.CpuTemp = avgCpuTemp;
            sample.GpuTemp = avgGpuTemp;
            sample.CpuLoad = avgCpuLoad;
            sample.GpuLoad = avgGpuLoad;

            lock (DataLock)
            {
                Recent.Add(sample);

                DayRecord day;
                if (!Days.TryGetValue(sample.Date, out day))
                {
                    day = new DayRecord();
                    day.DateKey = sample.Date;
                    Days[sample.Date] = day;
                }
                if (IsValidTemp(avgCpuTemp)) day.GetTier(cpuTier).AddCpuSample(avgCpuTemp);
                if (IsValidTemp(avgGpuTemp)) day.GetTier(gpuTier).AddGpuSample(avgGpuTemp);

                PruneRetentionLocked(nowUtc, nowLocal);
                LastSampleTsMs = sample.Ts;
                LastLiveSample = sample;
                SaveLocked();
            }

            return sample;
        }

        private static bool PruneRetentionLocked(DateTime nowUtc, DateTime nowLocal)
        {
            bool changed = false;

            // 1. Detailed 5-min samples: drop older than 24 hours (cap at 288)
            long recentCutoffMs = ToUnixMs(nowUtc.AddHours(-RecentRetentionHours));
            for (int i = Recent.Count - 1; i >= 0; i--)
            {
                if (Recent[i].Ts < recentCutoffMs)
                {
                    Recent.RemoveAt(i);
                    changed = true;
                }
            }
            while (Recent.Count > MaxRecentSamples)
            {
                Recent.RemoveAt(0);
                changed = true;
            }

            // 2. Daily records (also feed weekly averages): drop older than 2 years (730 days)
            string cutoffDayKey = nowLocal.Date.AddDays(-RetentionDays).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            List<string> oldDays = new List<string>();
            foreach (KeyValuePair<string, DayRecord> kv in Days)
            {
                if (string.CompareOrdinal(kv.Key, cutoffDayKey) < 0)
                {
                    oldDays.Add(kv.Key);
                }
            }
            for (int i = 0; i < oldDays.Count; i++)
            {
                Days.Remove(oldDays[i]);
                changed = true;
            }

            // 3. Monthly archives: keep last 24 months (2 years)
            DateTime firstKeepMonth = new DateTime(nowLocal.Year, nowLocal.Month, 1).AddMonths(-(RetentionMonths - 1));
            string cutoffMonthKey = firstKeepMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            List<string> oldMonths = new List<string>();
            foreach (KeyValuePair<string, MonthArchiveRecord> kv in Months)
            {
                if (string.CompareOrdinal(kv.Key, cutoffMonthKey) < 0)
                {
                    oldMonths.Add(kv.Key);
                }
            }
            for (int i = 0; i < oldMonths.Count; i++)
            {
                Months.Remove(oldMonths[i]);
                changed = true;
            }

            return changed;
        }

        public static string TakeSampleNowJson()
        {
            Init();
            PerformanceCounter pc = null;
            try
            {
                try
                {
                    pc = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                    pc.NextValue();
                    Thread.Sleep(250);
                }
                catch { pc = null; }

                RecentSample sample = CaptureAndRecord(false, pc);
                if (sample == null)
                {
                    return "{\"ok\":false,\"error\":\"Sin lectura de temperatura disponible\"}";
                }
                return "{\"ok\":true,\"sample\":" + FormatSampleJson(sample) + "}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("TempHistoryManager.TakeSampleNowJson", ex);
                return "{\"ok\":false,\"error\":\"" + Program.Esc(ex.Message) + "\"}";
            }
            finally
            {
                DisposeCounter(pc);
            }
        }

        public static string ClearHistoryJson()
        {
            Init();
            lock (DataLock)
            {
                try
                {
                    Recent.Clear();
                    Days.Clear();
                    Months.Clear();
                    LastSampleTsMs = 0;
                    LastLiveSample = null;
                    SaveLocked();
                    return "{\"ok\":true}";
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("TempHistoryManager.ClearHistoryJson", ex);
                    return "{\"ok\":false,\"error\":\"" + Program.Esc(ex.Message) + "\"}";
                }
            }
        }

        private static string FmtNullable(double val, int decimals)
        {
            if (double.IsNaN(val) || double.IsInfinity(val) || val < 0) return "null";
            return Math.Round(val, decimals).ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static string FormatSampleJson(RecentSample s)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ts\":").Append(s.Ts.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"date\":\"").Append(Program.Esc(s.Date)).Append("\"");
            sb.Append(",\"time\":\"").Append(Program.Esc(s.Time)).Append("\"");
            sb.Append(",\"tier\":\"").Append(Program.Esc(s.Tier)).Append("\"");
            sb.Append(",\"cpuTier\":\"").Append(Program.Esc(s.CpuTier)).Append("\"");
            sb.Append(",\"gpuTier\":\"").Append(Program.Esc(s.GpuTier)).Append("\"");
            sb.Append(",\"cpuTemp\":").Append(FmtNullable(s.CpuTemp, 1));
            sb.Append(",\"gpuTemp\":").Append(FmtNullable(s.GpuTemp, 1));
            sb.Append(",\"cpuLoad\":").Append(FmtNullable(s.CpuLoad, 1));
            sb.Append(",\"gpuLoad\":").Append(FmtNullable(s.GpuLoad, 1));
            sb.Append("}");
            return sb.ToString();
        }

        private static string FormatTierViewJson(TierAccum t)
        {
            if (t == null || !t.HasAny)
            {
                return "{\"cpu\":null,\"gpu\":null,\"cpuMax\":null,\"gpuMax\":null,\"cnt\":0}";
            }
            int cnt = Math.Max(t.CpuCnt, t.GpuCnt);
            double cpuAvg = t.CpuCnt > 0 ? (t.CpuSum / t.CpuCnt) : -1;
            double gpuAvg = t.GpuCnt > 0 ? (t.GpuSum / t.GpuCnt) : -1;
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"cpu\":").Append(FmtNullable(cpuAvg, 1));
            sb.Append(",\"gpu\":").Append(FmtNullable(gpuAvg, 1));
            sb.Append(",\"cpuMax\":").Append(FmtNullable(t.CpuMax, 1));
            sb.Append(",\"gpuMax\":").Append(FmtNullable(t.GpuMax, 1));
            sb.Append(",\"cnt\":").Append(cnt.ToString(CultureInfo.InvariantCulture)).Append("}");
            return sb.ToString();
        }

        private static string FormatDayLabel(string dateKey)
        {
            DateTime dt;
            if (DateTime.TryParseExact(dateKey, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                return dt.ToString("dd/MM", CultureInfo.InvariantCulture);
            }
            return dateKey;
        }

        private static string FormatMonthLabel(string monthKey)
        {
            if (monthKey != null && monthKey.Length == 7)
            {
                int yr, mo;
                if (int.TryParse(monthKey.Substring(0, 4), out yr) &&
                    int.TryParse(monthKey.Substring(5, 2), out mo) &&
                    mo >= 1 && mo <= 12)
                {
                    return MonthNamesEs[mo - 1] + " " + (yr % 100).ToString("00", CultureInfo.InvariantCulture);
                }
            }
            return monthKey ?? "";
        }

        private static DateTime StartOfIsoWeek(DateTime dt)
        {
            int diff = (7 + (dt.DayOfWeek - DayOfWeek.Monday)) % 7;
            return dt.Date.AddDays(-1 * diff);
        }

        public static string GetHistoryJson()
        {
            Init();
            lock (DataLock)
            {
                if (PruneRetentionLocked(DateTime.UtcNow, DateTime.Now))
                {
                    try { SaveLocked(); } catch { }
                }
                List<string> dayKeys = new List<string>(Days.Keys);
                dayKeys.Sort(StringComparer.Ordinal);

                // Daily (last 30 days)
                int dStart = dayKeys.Count > DailyViewCount ? dayKeys.Count - DailyViewCount : 0;
                StringBuilder dailySb = new StringBuilder();
                dailySb.Append("[");
                for (int i = dStart; i < dayKeys.Count; i++)
                {
                    if (i > dStart) dailySb.Append(",");
                    DayRecord d = Days[dayKeys[i]];
                    dailySb.Append("{\"key\":\"").Append(Program.Esc(d.DateKey)).Append("\",");
                    dailySb.Append("\"label\":\"").Append(Program.Esc(FormatDayLabel(d.DateKey))).Append("\",");
                    dailySb.Append("\"idle\":").Append(FormatTierViewJson(d.Idle)).Append(",");
                    dailySb.Append("\"medium\":").Append(FormatTierViewJson(d.Medium)).Append(",");
                    dailySb.Append("\"high\":").Append(FormatTierViewJson(d.High)).Append("}");
                }
                dailySb.Append("]");

                // Weekly (last 16 ISO weeks, average of daily averages)
                Dictionary<string, MonthArchiveRecord> weekMap = new Dictionary<string, MonthArchiveRecord>(StringComparer.Ordinal);
                Dictionary<string, string> weekLabels = new Dictionary<string, string>(StringComparer.Ordinal);
                Calendar cal = CultureInfo.InvariantCulture.Calendar;
                for (int i = 0; i < dayKeys.Count; i++)
                {
                    DateTime dt;
                    if (!DateTime.TryParseExact(dayKeys[i], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)) continue;
                    DateTime mon = StartOfIsoWeek(dt);
                    DateTime sun = mon.AddDays(6);
                    DateTime thu = mon.AddDays(3);
                    int isoWeek = cal.GetWeekOfYear(thu, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
                    string wKey = thu.Year.ToString("0000", CultureInfo.InvariantCulture) + "-W" + isoWeek.ToString("00", CultureInfo.InvariantCulture);

                    MonthArchiveRecord wRec;
                    if (!weekMap.TryGetValue(wKey, out wRec))
                    {
                        wRec = new MonthArchiveRecord();
                        wRec.MonthKey = wKey;
                        weekMap[wKey] = wRec;
                        weekLabels[wKey] = mon.ToString("dd/MM", CultureInfo.InvariantCulture) + "\u2013" + sun.ToString("dd/MM", CultureInfo.InvariantCulture);
                    }
                    DayRecord d = Days[dayKeys[i]];
                    wRec.Idle.AddAggregateFromDay(d.Idle);
                    wRec.Medium.AddAggregateFromDay(d.Medium);
                    wRec.High.AddAggregateFromDay(d.High);
                }

                List<string> weekKeys = new List<string>(weekMap.Keys);
                weekKeys.Sort(StringComparer.Ordinal);
                int wStart = weekKeys.Count > WeeklyViewCount ? weekKeys.Count - WeeklyViewCount : 0;
                StringBuilder weeklySb = new StringBuilder();
                weeklySb.Append("[");
                for (int i = wStart; i < weekKeys.Count; i++)
                {
                    if (i > wStart) weeklySb.Append(",");
                    string wk = weekKeys[i];
                    MonthArchiveRecord w = weekMap[wk];
                    weeklySb.Append("{\"key\":\"").Append(Program.Esc(wk)).Append("\",");
                    weeklySb.Append("\"label\":\"").Append(Program.Esc(weekLabels[wk])).Append("\",");
                    weeklySb.Append("\"idle\":").Append(FormatTierViewJson(w.Idle)).Append(",");
                    weeklySb.Append("\"medium\":").Append(FormatTierViewJson(w.Medium)).Append(",");
                    weeklySb.Append("\"high\":").Append(FormatTierViewJson(w.High)).Append("}");
                }
                weeklySb.Append("]");

                // Monthly (archived months merged with active days, average of daily averages)
                Dictionary<string, MonthArchiveRecord> monthMap = new Dictionary<string, MonthArchiveRecord>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, MonthArchiveRecord> kv in Months)
                {
                    MonthArchiveRecord copy = new MonthArchiveRecord();
                    copy.MonthKey = kv.Key;
                    copy.Idle.MergeArchive(kv.Value.Idle);
                    copy.Medium.MergeArchive(kv.Value.Medium);
                    copy.High.MergeArchive(kv.Value.High);
                    monthMap[kv.Key] = copy;
                }
                for (int i = 0; i < dayKeys.Count; i++)
                {
                    string dk = dayKeys[i];
                    if (dk.Length < 7) continue;
                    string mk = dk.Substring(0, 7);
                    MonthArchiveRecord mRec;
                    if (!monthMap.TryGetValue(mk, out mRec))
                    {
                        mRec = new MonthArchiveRecord();
                        mRec.MonthKey = mk;
                        monthMap[mk] = mRec;
                    }
                    DayRecord d = Days[dk];
                    mRec.Idle.AddAggregateFromDay(d.Idle);
                    mRec.Medium.AddAggregateFromDay(d.Medium);
                    mRec.High.AddAggregateFromDay(d.High);
                }

                List<string> monthKeys = new List<string>(monthMap.Keys);
                monthKeys.Sort(StringComparer.Ordinal);
                int mStart = monthKeys.Count > RetentionMonths ? monthKeys.Count - RetentionMonths : 0;
                StringBuilder monthlySb = new StringBuilder();
                monthlySb.Append("[");
                for (int i = mStart; i < monthKeys.Count; i++)
                {
                    if (i > mStart) monthlySb.Append(",");
                    MonthArchiveRecord m = monthMap[monthKeys[i]];
                    monthlySb.Append("{\"key\":\"").Append(Program.Esc(m.MonthKey)).Append("\",");
                    monthlySb.Append("\"label\":\"").Append(Program.Esc(FormatMonthLabel(m.MonthKey))).Append("\",");
                    monthlySb.Append("\"idle\":").Append(FormatTierViewJson(m.Idle)).Append(",");
                    monthlySb.Append("\"medium\":").Append(FormatTierViewJson(m.Medium)).Append(",");
                    monthlySb.Append("\"high\":").Append(FormatTierViewJson(m.High)).Append("}");
                }
                monthlySb.Append("]");

                // Recent (newest first for table)
                StringBuilder recentSb = new StringBuilder();
                recentSb.Append("[");
                for (int i = Recent.Count - 1; i >= 0; i--)
                {
                    if (i < Recent.Count - 1) recentSb.Append(",");
                    recentSb.Append(FormatSampleJson(Recent[i]));
                }
                recentSb.Append("]");

                int nextSec = (int)Math.Max(0, Math.Round((NextSampleUtc - DateTime.UtcNow).TotalSeconds));

                StringBuilder sb = new StringBuilder();
                sb.Append("{\"ok\":true,");
                sb.Append("\"sampleIntervalMin\":5,");
                sb.Append("\"lastSampleTs\":").Append(LastSampleTsMs.ToString(CultureInfo.InvariantCulture)).Append(",");
                sb.Append("\"nextSampleInSec\":").Append(nextSec.ToString(CultureInfo.InvariantCulture)).Append(",");
                sb.Append("\"current\":").Append(LastLiveSample != null ? FormatSampleJson(LastLiveSample) : "null").Append(",");
                sb.Append("\"daily\":").Append(dailySb.ToString()).Append(",");
                sb.Append("\"weekly\":").Append(weeklySb.ToString()).Append(",");
                sb.Append("\"monthly\":").Append(monthlySb.ToString()).Append(",");
                sb.Append("\"recent\":").Append(recentSb.ToString());
                sb.Append("}");
                return sb.ToString();
            }
        }

        // ==================== PERSISTENCE ====================
        private static void SaveTierRaw(StringBuilder sb, TierAccum t)
        {
            sb.Append("{\"cs\":").Append(t.CpuSum.ToString("F2", CultureInfo.InvariantCulture));
            sb.Append(",\"cc\":").Append(t.CpuCnt.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"cx\":").Append(t.CpuMax.ToString("F1", CultureInfo.InvariantCulture));
            sb.Append(",\"gs\":").Append(t.GpuSum.ToString("F2", CultureInfo.InvariantCulture));
            sb.Append(",\"gc\":").Append(t.GpuCnt.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"gx\":").Append(t.GpuMax.ToString("F1", CultureInfo.InvariantCulture));
            sb.Append("}");
        }

        private static void SaveLocked()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n");
            sb.Append("  \"lastSampleTs\": ").Append(LastSampleTsMs.ToString(CultureInfo.InvariantCulture)).Append(",\r\n");

            sb.Append("  \"recent\": [\r\n");
            for (int i = 0; i < Recent.Count; i++)
            {
                sb.Append("    ").Append(FormatSampleJson(Recent[i]));
                if (i < Recent.Count - 1) sb.Append(",");
                sb.Append("\r\n");
            }
            sb.Append("  ],\r\n");

            List<string> dayKeys = new List<string>(Days.Keys);
            dayKeys.Sort(StringComparer.Ordinal);
            sb.Append("  \"days\": [\r\n");
            for (int i = 0; i < dayKeys.Count; i++)
            {
                DayRecord d = Days[dayKeys[i]];
                sb.Append("    {\"k\":\"").Append(Program.Esc(d.DateKey)).Append("\",\"i\":");
                SaveTierRaw(sb, d.Idle);
                sb.Append(",\"m\":");
                SaveTierRaw(sb, d.Medium);
                sb.Append(",\"h\":");
                SaveTierRaw(sb, d.High);
                sb.Append("}");
                if (i < dayKeys.Count - 1) sb.Append(",");
                sb.Append("\r\n");
            }
            sb.Append("  ],\r\n");

            List<string> monthKeys = new List<string>(Months.Keys);
            monthKeys.Sort(StringComparer.Ordinal);
            sb.Append("  \"months\": [\r\n");
            for (int i = 0; i < monthKeys.Count; i++)
            {
                MonthArchiveRecord m = Months[monthKeys[i]];
                sb.Append("    {\"k\":\"").Append(Program.Esc(m.MonthKey)).Append("\",\"i\":");
                SaveTierRaw(sb, m.Idle);
                sb.Append(",\"m\":");
                SaveTierRaw(sb, m.Medium);
                sb.Append(",\"h\":");
                SaveTierRaw(sb, m.High);
                sb.Append("}");
                if (i < monthKeys.Count - 1) sb.Append(",");
                sb.Append("\r\n");
            }
            sb.Append("  ]\r\n");
            sb.Append("}\r\n");

            string path = HistoryPath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            Program.WriteFileAtomically(path, sb.ToString());
        }

        private static int FindBalancedEnd(string s, int startIdx, char openCh, char closeCh)
        {
            if (startIdx < 0 || startIdx >= s.Length || s[startIdx] != openCh) return -1;
            int depth = 0;
            bool inStr = false;
            bool esc = false;
            for (int i = startIdx; i < s.Length; i++)
            {
                char ch = s[i];
                if (esc) { esc = false; continue; }
                if (ch == '\\' && inStr) { esc = true; continue; }
                if (ch == '"') { inStr = !inStr; continue; }
                if (!inStr)
                {
                    if (ch == openCh) depth++;
                    else if (ch == closeCh)
                    {
                        depth--;
                        if (depth == 0) return i;
                    }
                }
            }
            return -1;
        }

        private static List<string> ExtractArrayObjects(string json, string arrayKey)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(json)) return list;
            Match m = Regex.Match(json, "\"" + Regex.Escape(arrayKey) + "\"\\s*:\\s*\\[");
            if (!m.Success) return list;
            int arrStart = m.Index + m.Length - 1;
            int arrEnd = FindBalancedEnd(json, arrStart, '[', ']');
            if (arrEnd <= arrStart) return list;
            string inner = json.Substring(arrStart + 1, arrEnd - arrStart - 1);
            int pos = 0;
            while (pos < inner.Length)
            {
                int objStart = inner.IndexOf('{', pos);
                if (objStart < 0) break;
                int objEnd = FindBalancedEnd(inner, objStart, '{', '}');
                if (objEnd < 0) break;
                list.Add(inner.Substring(objStart, objEnd - objStart + 1));
                pos = objEnd + 1;
            }
            return list;
        }

        private static string ExtractSubObject(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "";
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\{");
            if (!m.Success) return "";
            int start = m.Index + m.Length - 1;
            int end = FindBalancedEnd(json, start, '{', '}');
            if (end <= start) return "";
            return json.Substring(start, end - start + 1);
        }

        private static double ExtractDouble(string json, string key, double defVal)
        {
            if (string.IsNullOrEmpty(json)) return defVal;
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            if (!m.Success) return defVal;
            double v;
            return double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : defVal;
        }

        private static long ExtractLong(string json, string key, long defVal)
        {
            if (string.IsNullOrEmpty(json)) return defVal;
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+)");
            if (!m.Success) return defVal;
            long v;
            return long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : defVal;
        }

        private static TierAccum ParseTierRaw(string obj)
        {
            TierAccum t = new TierAccum();
            if (string.IsNullOrEmpty(obj)) return t;
            t.CpuSum = ExtractDouble(obj, "cs", 0);
            t.CpuCnt = AppConfig.ExtractJsonInt(obj, "cc", 0);
            t.CpuMax = ExtractDouble(obj, "cx", -1);
            t.GpuSum = ExtractDouble(obj, "gs", 0);
            t.GpuCnt = AppConfig.ExtractJsonInt(obj, "gc", 0);
            t.GpuMax = ExtractDouble(obj, "gx", -1);
            if (t.CpuCnt < 0) t.CpuCnt = 0;
            if (t.GpuCnt < 0) t.GpuCnt = 0;
            return t;
        }

        private static void LoadLocked()
        {
            Recent.Clear();
            Days.Clear();
            Months.Clear();
            LastSampleTsMs = 0;
            LastLiveSample = null;

            try
            {
                string path = HistoryPath;
                if (!File.Exists(path)) return;
                string txt = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(txt)) return;

                LastSampleTsMs = ExtractLong(txt, "lastSampleTs", 0);

                List<string> recObjs = ExtractArrayObjects(txt, "recent");
                for (int i = 0; i < recObjs.Count; i++)
                {
                    string o = recObjs[i];
                    RecentSample s = new RecentSample();
                    s.Ts = ExtractLong(o, "ts", 0);
                    s.Date = AppConfig.ExtractJsonString(o, "date") ?? "";
                    s.Time = AppConfig.ExtractJsonString(o, "time") ?? "";
                    string tier = (AppConfig.ExtractJsonString(o, "tier") ?? "medium").ToLowerInvariant();
                    s.Tier = (tier == "idle" || tier == "high") ? tier : "medium";
                    string cTier = (AppConfig.ExtractJsonString(o, "cpuTier") ?? s.Tier).ToLowerInvariant();
                    s.CpuTier = (cTier == "idle" || cTier == "high") ? cTier : "medium";
                    string gTier = (AppConfig.ExtractJsonString(o, "gpuTier") ?? s.Tier).ToLowerInvariant();
                    s.GpuTier = (gTier == "idle" || gTier == "high") ? gTier : "medium";
                    s.CpuTemp = ExtractDouble(o, "cpuTemp", -1);
                    s.GpuTemp = ExtractDouble(o, "gpuTemp", -1);
                    s.CpuLoad = ExtractDouble(o, "cpuLoad", -1);
                    s.GpuLoad = ExtractDouble(o, "gpuLoad", -1);
                    if (s.Ts > 0) Recent.Add(s);
                }
                while (Recent.Count > MaxRecentSamples) Recent.RemoveAt(0);
                if (Recent.Count > 0)
                {
                    LastLiveSample = Recent[Recent.Count - 1];
                    if (LastSampleTsMs <= 0) LastSampleTsMs = LastLiveSample.Ts;
                }

                List<string> dayObjs = ExtractArrayObjects(txt, "days");
                for (int i = 0; i < dayObjs.Count; i++)
                {
                    string o = dayObjs[i];
                    string k = AppConfig.ExtractJsonString(o, "k") ?? "";
                    if (k.Length != 10) continue;
                    DayRecord d = new DayRecord();
                    d.DateKey = k;
                    d.Idle = ParseTierRaw(ExtractSubObject(o, "i"));
                    d.Medium = ParseTierRaw(ExtractSubObject(o, "m"));
                    d.High = ParseTierRaw(ExtractSubObject(o, "h"));
                    Days[k] = d;
                }

                List<string> monthObjs = ExtractArrayObjects(txt, "months");
                for (int i = 0; i < monthObjs.Count; i++)
                {
                    string o = monthObjs[i];
                    string k = AppConfig.ExtractJsonString(o, "k") ?? "";
                    if (k.Length != 7) continue;
                    MonthArchiveRecord m = new MonthArchiveRecord();
                    m.MonthKey = k;
                    m.Idle = ParseTierRaw(ExtractSubObject(o, "i"));
                    m.Medium = ParseTierRaw(ExtractSubObject(o, "m"));
                    m.High = ParseTierRaw(ExtractSubObject(o, "h"));
                    Months[k] = m;
                }

                bool pruned = PruneRetentionLocked(DateTime.UtcNow, DateTime.Now);
                if (Recent.Count > 0)
                {
                    LastLiveSample = Recent[Recent.Count - 1];
                    if (LastSampleTsMs <= 0) LastSampleTsMs = LastLiveSample.Ts;
                }
                if (pruned)
                {
                    try { SaveLocked(); } catch { }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("TempHistoryManager.LoadLocked", ex);
            }
        }
    }
}
