using System;
using System.IO;
using System.Text;

namespace PCMonitor
{
    static class PrefsBackupManager
    {
        private static readonly object FileLock = new object();
        private const int MaxBackupBytes = 262144; // 256 KB

        private static string BackupPath
        {
            get
            {
                string baseDir = Program.BaseDir;
                if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "phone_prefs_backup.json");
            }
        }

        private static long NowUnixMs()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        public static string GetBackupJson()
        {
            lock (FileLock)
            {
                try
                {
                    string path = BackupPath;
                    if (!File.Exists(path)) return "{\"exists\":false}";
                    string txt = File.ReadAllText(path, Encoding.UTF8);
                    if (string.IsNullOrEmpty(txt)) return "{\"exists\":false}";
                    string trimmed = txt.Trim();
                    if (!trimmed.StartsWith("{", StringComparison.Ordinal)) return "{\"exists\":false}";
                    return trimmed;
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("PrefsBackupManager.GetBackupJson", ex);
                    return "{\"exists\":false}";
                }
            }
        }

        public static string SaveBackupJson(string rawJson)
        {
            try
            {
                if (rawJson == null)
                {
                    return "{\"ok\":false,\"error\":\"Body vacio\"}";
                }
                string trimmed = rawJson.Trim();
                if (trimmed.Length == 0 || trimmed[0] != '{')
                {
                    return "{\"ok\":false,\"error\":\"JSON invalido (debe iniciar con '{')\"}";
                }
                byte[] bytes = new UTF8Encoding(false).GetBytes(trimmed);
                if (bytes.Length >= MaxBackupBytes)
                {
                    return "{\"ok\":false,\"error\":\"Tamano excede 256 KB\"}";
                }

                long savedAt = NowUnixMs();
                lock (FileLock)
                {
                    string path = BackupPath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    string tmpPath = path + ".tmp";
                    File.WriteAllBytes(tmpPath, bytes);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmpPath, path);
                }
                return "{\"ok\":true,\"savedAt\":" + savedAt + "}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("PrefsBackupManager.SaveBackupJson", ex);
                return "{\"ok\":false,\"error\":\"" + Program.Esc(ex.Message) + "\"}";
            }
        }
    }
}
