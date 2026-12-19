using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace PCMonitor
{
    static class AppConfig
    {
        public static int Port = 8080;
        public static string SteamPath = @"C:\Program Files (x86)\Steam\steam.exe";
        public static string StremioPath = @"C:\Users\Guiie\AppData\Local\Programs\LNV\Stremio-4\stremio.exe";
        public static string SwgohPath = @"E:\Program Files\EA Games\SWGoH\SWGoH.exe";
        public static string StremioAudioDevice = "Altavoces 2.1";
        public static string ApiToken = "";
        public static int IdleTimeoutSeconds = 20;

        public static void Load(string baseDir)
        {
            try
            {
                string path = Path.Combine(baseDir, "config.json");
                if (!File.Exists(path)) return;
                string json = File.ReadAllText(path, Encoding.UTF8);

                int p = ExtractJsonInt(json, "port", Port);
                if (p > 0 && p < 65536) Port = p;

                string s;
                s = ExtractJsonString(json, "steamPath");
                if (!string.IsNullOrEmpty(s)) SteamPath = s;

                s = ExtractJsonString(json, "stremioPath");
                if (!string.IsNullOrEmpty(s)) StremioPath = s;

                s = ExtractJsonString(json, "swgohPath");
                if (!string.IsNullOrEmpty(s)) SwgohPath = s;

                s = ExtractJsonString(json, "stremioAudioDevice");
                if (!string.IsNullOrEmpty(s)) StremioAudioDevice = s;

                s = ExtractJsonString(json, "apiToken");
                if (s != null) ApiToken = s.Trim();

                int idleSec = ExtractJsonInt(json, "idleTimeoutSeconds", IdleTimeoutSeconds);
                if (idleSec >= 5 && idleSec <= 600) IdleTimeoutSeconds = idleSec;
            }
            catch (Exception ex)
            {
                AppLogger.LogError("AppConfig.Load", ex);
            }
        }

        private static int FindKeyValueStart(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return -1;
            string needle = "\"" + key + "\"";
            int idx = 0;
            while (idx < json.Length)
            {
                int pos = json.IndexOf(needle, idx, StringComparison.OrdinalIgnoreCase);
                if (pos < 0) return -1;
                int p = pos + needle.Length;
                while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                if (p < json.Length && json[p] == ':')
                {
                    p++;
                    while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                    return p;
                }
                idx = pos + needle.Length;
            }
            return -1;
        }

        public static string ExtractJsonString(string json, string key)
        {
            int p = FindKeyValueStart(json, key);
            if (p < 0 || p >= json.Length || json[p] != '"') return null;
            p++;
            StringBuilder sb = new StringBuilder();
            while (p < json.Length)
            {
                char ch = json[p++];
                if (ch == '"') break;
                if (ch == '\\' && p < json.Length)
                {
                    char esc = json[p++];
                    if (esc == '"' || esc == '\\' || esc == '/') sb.Append(esc);
                    else if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else if (esc == 'b') sb.Append('\b');
                    else if (esc == 'f') sb.Append('\f');
                    else if (esc == 'u' && p + 4 <= json.Length)
                    {
                        int code;
                        if (int.TryParse(json.Substring(p, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                        }
                        p += 4;
                    }
                    else sb.Append(esc);
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        public static int ExtractJsonInt(string json, string key, int defaultValue)
        {
            int p = FindKeyValueStart(json, key);
            if (p < 0 || p >= json.Length) return defaultValue;
            int start = p;
            if (json[p] == '-') p++;
            while (p < json.Length && char.IsDigit(json[p])) p++;
            if (p <= start) return defaultValue;
            int val;
            return int.TryParse(json.Substring(start, p - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out val) ? val : defaultValue;
        }
    }

    static class AppLogger
    {
        private static readonly object LogLock = new object();
        private static readonly List<string> RecentErrors = new List<string>();
        private static string LogPath = "";
        private const long MaxLogBytes = 262144;
        private const int MaxMemoryErrors = 30;

        public static void Init(string baseDir)
        {
            lock (LogLock)
            {
                LogPath = Path.Combine(baseDir, "pcmonitor.log");
            }
        }

        public static void LogError(string context, Exception ex)
        {
            string msg = ex != null ? (ex.GetType().Name + ": " + ex.Message) : "Error desconocido";
            LogError(context, msg);
        }

        public static void LogError(string context, string message)
        {
            string entry = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " [" + (context ?? "app") + "] " + (message ?? "");
            lock (LogLock)
            {
                RecentErrors.Add(entry);
                while (RecentErrors.Count > MaxMemoryErrors) RecentErrors.RemoveAt(0);
                if (string.IsNullOrEmpty(LogPath)) return;
                try
                {
                    if (File.Exists(LogPath))
                    {
                        FileInfo fi = new FileInfo(LogPath);
                        if (fi.Length > MaxLogBytes)
                        {
                            string prev = File.ReadAllText(LogPath, Encoding.UTF8);
                            int cut = Math.Max(0, prev.Length - (int)(MaxLogBytes / 2));
                            File.WriteAllText(LogPath, prev.Substring(cut), Encoding.UTF8);
                        }
                    }
                    File.AppendAllText(LogPath, entry + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }

        public static string BuildDiagJson(double uptimeSec, bool clientActive, bool nvidiaRunning, long cacheHits, long cacheMisses, long processSnapshots)
        {
            double wsMB = 0;
            double privMB = 0;
            int handles = 0;
            int threads = 0;
            try
            {
                using (Process cur = Process.GetCurrentProcess())
                {
                    wsMB = cur.WorkingSet64 / (1024.0 * 1024.0);
                    privMB = cur.PrivateMemorySize64 / (1024.0 * 1024.0);
                    handles = cur.HandleCount;
                    threads = cur.Threads.Count;
                }
            }
            catch { }

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"uptimeSec\":").Append(uptimeSec.ToString("F1", CultureInfo.InvariantCulture)).Append(",");
            sb.Append("\"clientActive\":").Append(clientActive ? "true" : "false").Append(",");
            sb.Append("\"nvidiaRunning\":").Append(nvidiaRunning ? "true" : "false").Append(",");
            sb.Append("\"authEnabled\":").Append(!string.IsNullOrEmpty(AppConfig.ApiToken) ? "true" : "false").Append(",");
            sb.Append("\"statsCacheHits\":").Append(cacheHits).Append(",");
            sb.Append("\"statsCacheMisses\":").Append(cacheMisses).Append(",");
            sb.Append("\"processSnapshots\":").Append(processSnapshots).Append(",");
            sb.Append("\"workingSetMB\":").Append(wsMB.ToString("F2", CultureInfo.InvariantCulture)).Append(",");
            sb.Append("\"privateMB\":").Append(privMB.ToString("F2", CultureInfo.InvariantCulture)).Append(",");
            sb.Append("\"handles\":").Append(handles).Append(",");
            sb.Append("\"threads\":").Append(threads).Append(",");
            sb.Append("\"recentErrors\":[");
            lock (LogLock)
            {
                for (int i = 0; i < RecentErrors.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append("\"").Append(Program.Esc(RecentErrors[i])).Append("\"");
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }
    }
}
