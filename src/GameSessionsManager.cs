using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PCMonitor
{
    static class GameSessionsManager
    {
        private static readonly object FileLock = new object();
        private const int MaxSessions = 20;
        private const int MaxBodyBytes = 8192;

        private static string SessionsPath
        {
            get
            {
                string baseDir = Program.BaseDir;
                if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "game_sessions.json");
            }
        }

        private static long NowUnixMs()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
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

        private static List<string> LoadRawSessionObjectsLocked()
        {
            List<string> list = new List<string>();
            try
            {
                string path = SessionsPath;
                if (!File.Exists(path)) return list;
                string txt = File.ReadAllText(path, Encoding.UTF8);
                int arrStart = txt.IndexOf('[');
                if (arrStart < 0) return list;
                int arrEnd = FindBalancedEnd(txt, arrStart, '[', ']');
                if (arrEnd <= arrStart) return list;
                string arr = txt.Substring(arrStart + 1, arrEnd - arrStart - 1);
                int pos = 0;
                while (pos < arr.Length)
                {
                    int objStart = arr.IndexOf('{', pos);
                    if (objStart < 0) break;
                    int objEnd = FindBalancedEnd(arr, objStart, '{', '}');
                    if (objEnd < 0) break;
                    list.Add(arr.Substring(objStart, objEnd - objStart + 1));
                    pos = objEnd + 1;
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("GameSessionsManager.LoadRaw", ex);
            }
            return list;
        }

        private static void SaveRawSessionObjectsLocked(List<string> list)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[\r\n");
            for (int i = 0; i < list.Count; i++)
            {
                sb.Append("  ").Append(list[i]);
                if (i < list.Count - 1) sb.Append(",");
                sb.Append("\r\n");
            }
            sb.Append("]\r\n");

            string path = SessionsPath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            Program.WriteFileAtomically(path, sb.ToString());
        }

        private static long ExtractLong(string json, string key, long defaultValue)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return defaultValue;
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+)");
            if (!m.Success) return defaultValue;
            long val;
            return long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out val) ? val : defaultValue;
        }

        private static string ExtractNumJson(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return "null";
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            if (!m.Success) return "null";
            return m.Groups[1].Value;
        }

        public static string GetSessionsJson()
        {
            lock (FileLock)
            {
                List<string> list = LoadRawSessionObjectsLocked();
                StringBuilder sb = new StringBuilder();
                sb.Append("{\"ok\":true,\"sessions\":[");
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(list[i]);
                }
                sb.Append("]}");
                return sb.ToString();
            }
        }

        public static string AddSessionJson(string rawJson)
        {
            if (DemoSimulator.Enabled)
            {
                return "{\"ok\":true,\"skipped\":true}";
            }
            try
            {
                if (string.IsNullOrEmpty(rawJson))
                {
                    return "{\"ok\":false,\"error\":\"Body vacio\"}";
                }
                string trimmed = rawJson.Trim();
                if (trimmed.Length == 0 || trimmed[0] != '{')
                {
                    return "{\"ok\":false,\"error\":\"JSON invalido\"}";
                }
                byte[] bytes = new UTF8Encoding(false).GetBytes(trimmed);
                if (bytes.Length >= MaxBodyBytes)
                {
                    return "{\"ok\":false,\"error\":\"Tamano excede 8 KB\"}";
                }

                string game = (AppConfig.ExtractJsonString(trimmed, "game") ?? "").Trim();
                if (game.Length == 0) game = "Juego";
                long endedAt = ExtractLong(trimmed, "endedAt", NowUnixMs());
                int durationSec = AppConfig.ExtractJsonInt(trimmed, "durationSec", 0);
                if (durationSec < 0) durationSec = 0;

                StringBuilder entry = new StringBuilder();
                entry.Append("{\"game\":\"").Append(Program.Esc(game)).Append("\",");
                entry.Append("\"endedAt\":").Append(endedAt.ToString(CultureInfo.InvariantCulture)).Append(",");
                entry.Append("\"durationSec\":").Append(durationSec.ToString(CultureInfo.InvariantCulture)).Append(",");
                entry.Append("\"avgFps\":").Append(ExtractNumJson(trimmed, "avgFps")).Append(",");
                entry.Append("\"maxFps\":").Append(ExtractNumJson(trimmed, "maxFps")).Append(",");
                entry.Append("\"low1Fps\":").Append(ExtractNumJson(trimmed, "low1Fps")).Append(",");
                entry.Append("\"peakGpuTemp\":").Append(ExtractNumJson(trimmed, "peakGpuTemp")).Append(",");
                entry.Append("\"peakCpuTemp\":").Append(ExtractNumJson(trimmed, "peakCpuTemp")).Append(",");
                entry.Append("\"avgGpuUsage\":").Append(ExtractNumJson(trimmed, "avgGpuUsage"));
                entry.Append("}");

                int count;
                lock (FileLock)
                {
                    List<string> list = LoadRawSessionObjectsLocked();
                    list.Insert(0, entry.ToString());
                    while (list.Count > MaxSessions) list.RemoveAt(list.Count - 1);
                    SaveRawSessionObjectsLocked(list);
                    count = list.Count;
                }
                return "{\"ok\":true,\"count\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("GameSessionsManager.AddSessionJson", ex);
                return "{\"ok\":false,\"error\":\"" + Program.Esc(ex.Message) + "\"}";
            }
        }

        public static string DeleteSession(long endedAt, string game)
        {
            lock (FileLock)
            {
                try
                {
                    List<string> list = LoadRawSessionObjectsLocked();
                    int idx = -1;
                    string gClean = (game ?? "").Trim();
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (endedAt > 0 && ExtractLong(list[i], "endedAt", -1) == endedAt)
                        {
                            idx = i;
                            break;
                        }
                    }
                    if (idx < 0 && endedAt <= 0 && gClean.Length > 0)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            string entryGame = (AppConfig.ExtractJsonString(list[i], "game") ?? "").Trim();
                            if (string.Equals(entryGame, gClean, StringComparison.OrdinalIgnoreCase))
                            {
                                idx = i;
                                break;
                            }
                        }
                    }
                    if (idx < 0)
                    {
                        return "{\"ok\":false,\"error\":\"Sesión no encontrada\"}";
                    }
                    list.RemoveAt(idx);
                    SaveRawSessionObjectsLocked(list);
                    return "{\"ok\":true,\"removed\":true,\"count\":" + list.Count.ToString(CultureInfo.InvariantCulture) + "}";
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("GameSessionsManager.DeleteSession", ex);
                    return "{\"ok\":false,\"error\":\"" + Program.Esc(ex.Message) + "\"}";
                }
            }
        }

        public static string ClearSessions()
        {
            lock (FileLock)
            {
                try
                {
                    SaveRawSessionObjectsLocked(new List<string>());
                    return "{\"ok\":true}";
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("GameSessionsManager.ClearSessions", ex);
                    return "{\"ok\":false,\"error\":\"" + Program.Esc(ex.Message) + "\"}";
                }
            }
        }
    }
}
