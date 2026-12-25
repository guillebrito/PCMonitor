using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace PCMonitor
{
    static class GameLauncherManager
    {
        private class GameEntry
        {
            public string Id = "";
            public string Title = "";
            public string Platform = "";     // "steam" | "xbox" | "epic" | "ea"
            public string AppId = "";        // Steam AppId or Epic AppName
            public string InstallDir = "";
            public string ExePath = "";      // Direct exe path (or gamelaunchhelper.exe for Xbox launch)
            public string IconExePath = "";  // Real game exe for icon extraction
            public string LaunchUri = "";    // steam:// or com.epicgames.launcher://
            public string CoverPath = "";    // Local cover image path
            public string RemoteCover = "";  // Remote fallback URL (Steam CDN)
            public long SizeBytes = 0;
            public long LastPlayed = 0;      // Unix seconds (Steam LastPlayed or recent_games.json)
            public string NormalizedDirPrefix = "";
            public string CleanExeName = "";
        }

        public class RunningGameInfo
        {
            public string Id = "";
            public string Platform = "";
        }

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static readonly HashSet<string> IgnoredRunningProcNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "System", "Registry", "smss", "csrss", "wininit", "services", "lsass",
            "svchost", "fontdrvhost", "winlogon", "dwm", "sihost", "taskhostw", "explorer",
            "SearchHost", "SearchIndexer", "StartMenuExperienceHost", "ShellExperienceHost",
            "TextInputHost", "LockApp", "RuntimeBroker", "ApplicationFrameHost", "ctfmon",
            "conhost", "dllhost", "spoolsv", "WmiPrvSE", "audiodg", "SecurityHealthService",
            "SecurityHealthSystray", "MsMpEng", "NisSrv", "TabTip", "msedgewebview2",
            "chrome", "msedge", "firefox", "brave", "opera", "Discord", "stremio",
            "stremio-shell", "stremio-runtime", "steam", "steamwebhelper", "SteamService",
            "EADesktop", "EABackgroundService", "EALaunchHelper", "EALocalHostSvc",
            "EACefSubProcess", "EpicGamesLauncher", "XboxPcApp", "XboxPcAppFT",
            "XboxPcTray", "XboxService", "upc", "UbisoftConnect", "UplayWebCore",
            "PCMonitor", "RTSS", "RTSSHooksLoader64", "EncoderServer", "MSIAfterburner",
            "NVIDIA Overlay", "nvcontainer", "NVDisplay.Container", "EarTrumpet",
            "Antigravity", "flux", "Taskmgr", "SystemSettings", "PowerToys.QuickAccess",
            "powershell", "pwsh", "cmd", "adb", "nvidia-smi"
        };

        private static readonly object LibraryLock = new object();
        private static readonly object RefreshLock = new object();
        private static readonly object RunningLock = new object();
        private static int AsyncInitialScanStarted = 0;
        private static List<GameEntry> CachedGames = new List<GameEntry>();
        private static Dictionary<string, GameEntry> GamesById = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> RunningGameIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static DateTime LastLibraryScanUtc = DateTime.MinValue;
        private const int LibraryCacheSeconds = 60;

        private static readonly object RecentLock = new object();
        private static Dictionary<string, long> RecentLaunched = null;

        private static readonly object IconCacheLock = new object();
        private static readonly Dictionary<string, byte[]> ExtractedIconCache = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        private static readonly object PidPathCacheLock = new object();
        private static readonly Dictionary<uint, string> PidPathCache = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> PidProcNameCache = new Dictionary<uint, string>();

        private static string RecentGamesPath
        {
            get
            {
                string baseDir = Program.BaseDir;
                if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "recent_games.json");
            }
        }

        private static long NowUnixSeconds()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private static Dictionary<string, long> LoadRecentGamesLocked()
        {
            if (RecentLaunched != null) return RecentLaunched;
            RecentLaunched = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = RecentGamesPath;
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    MatchCollection mc = Regex.Matches(json, "\"([^\"]+)\"\\s*:\\s*(\\d+)");
                    for (int i = 0; i < mc.Count; i++)
                    {
                        string id = mc[i].Groups[1].Value;
                        long ts;
                        if (long.TryParse(mc[i].Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out ts) && ts > 0)
                        {
                            RecentLaunched[id] = ts;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("GameLauncherManager.LoadRecentGames", ex);
            }
            return RecentLaunched;
        }

        private static void RecordRecentLaunch(string id, long unixSec)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (RecentLock)
            {
                try
                {
                    Dictionary<string, long> map = LoadRecentGamesLocked();
                    map[id] = unixSec;

                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\r\n");
                    int idx = 0;
                    foreach (KeyValuePair<string, long> kv in map)
                    {
                        if (idx > 0) sb.Append(",\r\n");
                        sb.Append("  \"").Append(Program.Esc(kv.Key)).Append("\": ").Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                        idx++;
                    }
                    sb.Append("\r\n}\r\n");

                    string path = RecentGamesPath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    Program.WriteFileAtomically(path, sb.ToString());
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("GameLauncherManager.RecordRecentLaunch", ex);
                }
            }
        }

        private static long GetRecentLaunchTs(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            lock (RecentLock)
            {
                Dictionary<string, long> map = LoadRecentGamesLocked();
                long ts;
                return map.TryGetValue(id, out ts) ? ts : 0;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern uint PrivateExtractIcons(string szFileName, int nIconIndex, int cxIcon, int cyIcon, IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static string GetSteamDir()
        {
            try
            {
                if (!string.IsNullOrEmpty(AppConfig.SteamPath))
                {
                    string d = Path.GetDirectoryName(AppConfig.SteamPath);
                    if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) return d;
                }
            }
            catch { }
            string def = @"C:\Program Files (x86)\Steam";
            return Directory.Exists(def) ? def : "";
        }

        private static string UnescapeVdf(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\\\", "\\").Replace("\\\"", "\"");
        }

        private static string MakeSafeId(string prefix, string raw)
        {
            if (string.IsNullOrEmpty(raw)) raw = "game";
            StringBuilder sb = new StringBuilder();
            sb.Append(prefix).Append("_");
            string low = raw.ToLowerInvariant();
            for (int i = 0; i < low.Length && sb.Length < 48; i++)
            {
                char ch = low[i];
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            string res = sb.ToString().TrimEnd('_');
            if (res.Length <= prefix.Length + 1)
            {
                res = prefix + "_" + unchecked((uint)raw.GetHashCode()).ToString();
            }
            return res;
        }

        private static bool IsJunkExeName(string fileName)
        {
            string low = (fileName ?? "").ToLowerInvariant();
            if (!low.EndsWith(".exe")) return true;
            if (low == "gamelaunchhelper.exe") return true;
            if (low.Contains("crashhandler") || low.Contains("crashreport") || low.Contains("crashsender")) return true;
            if (low.Contains("unins") || low.Contains("cleanup") || low.Contains("touchup")) return true;
            if (low.Contains("vc_redist") || low.Contains("vcredist") || low.Contains("dxsetup") || low.Contains("directx")) return true;
            if (low.Contains("psflauncher") || low.Contains("psfrundll")) return true;
            if (low.Contains("ue4prereq") || low.Contains("ueprereq") || low.Contains("prereqsetup")) return true;
            if (low.Contains("easyanticheat") || low.Contains("battleye") || low.Contains("beclient")) return true;
            if (low.Contains("eaappinstaller") || low.Contains("ealaunchhelper") || low.Contains("eadesktop")) return true;
            if (low.Contains("activationui") || low.Contains("support") || low.Contains("benchmark")) return true;
            return false;
        }

        private static bool IsSkippedSteamTitle(string appId, string name)
        {
            if (appId == "228980") return true; // Steamworks Common Redistributables
            if (string.IsNullOrEmpty(name)) return true;
            string low = name.ToLowerInvariant();
            if (low.Contains("steamworks") && low.Contains("redist")) return true;
            if (low.Contains("soundtrack")) return true;
            if (low.Contains("proton ")) return true;
            if (low.Contains("steam linux runtime")) return true;
            if (low.Contains("dedicated server")) return true;
            if (low.Contains("redistributable")) return true;
            if (low.Contains("vulkan shader")) return true;
            if (low.EndsWith(" sdk") || low.Contains(" authoring tool") || low.Contains(" modding tool")) return true;
            return false;
        }

        private static string FindSteamCoverPath(string steamDir, string appId)
        {
            if (string.IsNullOrEmpty(steamDir) || string.IsNullOrEmpty(appId)) return "";
            string cacheDir = Path.Combine(steamDir, "appcache", "librarycache", appId);
            if (!Directory.Exists(cacheDir)) return "";

            string[] preferred = new string[]
            {
                "library_600x900.jpg",
                "library_600x900.png",
                "library_capsule.jpg",
                "library_capsule.png",
                "header.jpg",
                "header.png"
            };
            for (int i = 0; i < preferred.Length; i++)
            {
                string p = Path.Combine(cacheDir, preferred[i]);
                if (File.Exists(p)) return p;
            }
            try
            {
                string[] hits = Directory.GetFiles(cacheDir, "*library_600x900*", SearchOption.AllDirectories);
                if (hits.Length > 0) return hits[0];
                hits = Directory.GetFiles(cacheDir, "*library_capsule*", SearchOption.AllDirectories);
                if (hits.Length > 0) return hits[0];
                hits = Directory.GetFiles(cacheDir, "*header.jpg", SearchOption.AllDirectories);
                if (hits.Length > 0) return hits[0];
            }
            catch { }
            return "";
        }

        private static void ScanSteamGames(List<GameEntry> target)
        {
            try
            {
                string steamDir = GetSteamDir();
                HashSet<string> vdfFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string defVdf = @"C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf";
                if (File.Exists(defVdf)) vdfFiles.Add(defVdf);
                if (!string.IsNullOrEmpty(steamDir))
                {
                    string cfgVdf = Path.Combine(steamDir, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(cfgVdf)) vdfFiles.Add(cfgVdf);
                }

                HashSet<string> libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrEmpty(steamDir) && Directory.Exists(Path.Combine(steamDir, "steamapps")))
                {
                    libraries.Add(steamDir);
                }

                foreach (string vdfPath in vdfFiles)
                {
                    try
                    {
                        string content = File.ReadAllText(vdfPath, Encoding.UTF8);
                        MatchCollection mc = Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"");
                        for (int i = 0; i < mc.Count; i++)
                        {
                            string libPath = UnescapeVdf(mc[i].Groups[1].Value);
                            if (Directory.Exists(Path.Combine(libPath, "steamapps")))
                            {
                                libraries.Add(libPath);
                            }
                        }
                    }
                    catch { }
                }

                HashSet<string> seenAppIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (string lib in libraries)
                {
                    string appsDir = Path.Combine(lib, "steamapps");
                    string[] manifests;
                    try { manifests = Directory.GetFiles(appsDir, "appmanifest_*.acf"); }
                    catch { continue; }

                    for (int i = 0; i < manifests.Length; i++)
                    {
                        try
                        {
                            string acf = File.ReadAllText(manifests[i], Encoding.UTF8);
                            Match mId = Regex.Match(acf, "\"appid\"\\s+\"(\\d+)\"");
                            Match mName = Regex.Match(acf, "\"name\"\\s+\"([^\"]+)\"");
                            Match mDir = Regex.Match(acf, "\"installdir\"\\s+\"([^\"]+)\"");
                            Match mSize = Regex.Match(acf, "\"SizeOnDisk\"\\s+\"(\\d+)\"");
                            Match mLastPlayed = Regex.Match(acf, "\"LastPlayed\"\\s+\"(\\d+)\"");
                            if (!mId.Success || !mName.Success) continue;

                            string appId = mId.Groups[1].Value;
                            string name = UnescapeVdf(mName.Groups[1].Value).Trim();
                            if (seenAppIds.Contains(appId)) continue;
                            if (IsSkippedSteamTitle(appId, name)) continue;
                            seenAppIds.Add(appId);

                            string installDir = mDir.Success ? Path.Combine(appsDir, "common", UnescapeVdf(mDir.Groups[1].Value)) : "";
                            long sizeBytes = 0;
                            if (mSize.Success) long.TryParse(mSize.Groups[1].Value, out sizeBytes);
                            long lastPlayed = 0;
                            if (mLastPlayed.Success) long.TryParse(mLastPlayed.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out lastPlayed);

                            GameEntry g = new GameEntry();
                            g.Id = "steam_" + appId;
                            g.Title = name;
                            g.Platform = "steam";
                            g.AppId = appId;
                            g.InstallDir = installDir;
                            g.LaunchUri = "steam://rungameid/" + appId;
                            g.CoverPath = FindSteamCoverPath(steamDir, appId);
                            g.RemoteCover = "https://cdn.cloudflare.steamstatic.com/steam/apps/" + appId + "/library_600x900.jpg";
                            g.SizeBytes = sizeBytes;
                            g.LastPlayed = lastPlayed;
                            target.Add(g);
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("GameLauncherManager.ScanSteamGames", ex);
            }
        }

        private static string FindXboxCover(string contentDir, params string[] relCandidates)
        {
            for (int i = 0; i < relCandidates.Length; i++)
            {
                string rel = relCandidates[i];
                if (string.IsNullOrEmpty(rel)) continue;
                try
                {
                    string full = Path.Combine(contentDir, rel.Replace('/', '\\'));
                    if (File.Exists(full)) return full;
                }
                catch { }
            }
            string[] fallbackRel = new string[]
            {
                @"Images\Square480x480Logo.png",
                @"Resources\Square480x480Logo.png",
                @"Images\Square150x150Logo.png",
                @"Resources\Logo.png",
                @"Images\StoreLogo.png",
                @"Resources\StoreLogo.png",
                @"Images\SplashScreen.png",
                @"Resources\SplashScreen.png",
                @"Square480x480Logo.png",
                @"Logo.png"
            };
            for (int i = 0; i < fallbackRel.Length; i++)
            {
                try
                {
                    string full = Path.Combine(contentDir, fallbackRel[i]);
                    if (File.Exists(full)) return full;
                }
                catch { }
            }
            return "";
        }

        private static string FindFirstGameExe(string dir, string preferNameContains)
        {
            try
            {
                string[] topExes = Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly);
                string best = "";
                long bestSize = -1;
                for (int i = 0; i < topExes.Length; i++)
                {
                    string fn = Path.GetFileName(topExes[i]);
                    if (IsJunkExeName(fn)) continue;
                    if (!string.IsNullOrEmpty(preferNameContains) &&
                        fn.IndexOf(preferNameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return topExes[i];
                    }
                    long sz = 0;
                    try { sz = new FileInfo(topExes[i]).Length; } catch { }
                    if (sz > bestSize) { bestSize = sz; best = topExes[i]; }
                }
                return best;
            }
            catch { return ""; }
        }

        private static void ScanXboxGames(List<GameEntry> target)
        {
            string[] roots = new string[] { @"C:\XboxGames", @"E:\XboxGames" };
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int r = 0; r < roots.Length; r++)
            {
                string root = roots[r];
                if (!Directory.Exists(root)) continue;
                string[] dirs;
                try { dirs = Directory.GetDirectories(root); }
                catch { continue; }

                for (int i = 0; i < dirs.Length; i++)
                {
                    string gameDir = dirs[i];
                    string folderName = Path.GetFileName(gameDir);
                    if (string.Equals(folderName, "GameSave", StringComparison.OrdinalIgnoreCase)) continue;

                    string contentDir = Path.Combine(gameDir, "Content");
                    if (!Directory.Exists(contentDir)) continue;

                    string title = "";
                    string declaredExe = "";
                    string coverPath = "";
                    bool isDlc = false;
                    string logo480 = "", logo150 = "", storeLogo = "", splash = "";

                    string mgCfg = Path.Combine(contentDir, "MicrosoftGame.config");
                    if (File.Exists(mgCfg))
                    {
                        try
                        {
                            XmlDocument doc = new XmlDocument();
                            doc.XmlResolver = null;
                            doc.Load(mgCfg);
                            XmlNode depNode = doc.SelectSingleNode("//MainPackageDependency");
                            if (depNode != null) isDlc = true;

                            XmlNode vis = doc.SelectSingleNode("//ShellVisuals");
                            if (vis != null && vis.Attributes != null)
                            {
                                XmlAttribute aTitle = vis.Attributes["DefaultDisplayName"];
                                if (aTitle != null) title = aTitle.Value;
                                XmlAttribute a480 = vis.Attributes["Square480x480Logo"];
                                if (a480 != null) logo480 = a480.Value;
                                XmlAttribute a150 = vis.Attributes["Square150x150Logo"];
                                if (a150 != null) logo150 = a150.Value;
                                XmlAttribute aStore = vis.Attributes["StoreLogo"];
                                if (aStore != null) storeLogo = aStore.Value;
                                XmlAttribute aSplash = vis.Attributes["SplashScreenImage"];
                                if (aSplash != null) splash = aSplash.Value;
                            }

                            XmlNodeList exeNodes = doc.SelectNodes("//ExecutableList/Executable");
                            if (exeNodes != null)
                            {
                                for (int e = 0; e < exeNodes.Count; e++)
                                {
                                    XmlNode en = exeNodes[e];
                                    if (en.Attributes == null) continue;
                                    XmlAttribute aDev = en.Attributes["IsDevOnly"];
                                    if (aDev != null && string.Equals(aDev.Value, "true", StringComparison.OrdinalIgnoreCase)) continue;
                                    XmlAttribute aName = en.Attributes["Name"];
                                    if (aName != null && !string.IsNullOrEmpty(aName.Value))
                                    {
                                        string candidate = Path.Combine(contentDir, aName.Value.Replace('/', '\\'));
                                        if (File.Exists(candidate))
                                        {
                                            declaredExe = candidate;
                                            break;
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    }

                    if (isDlc) continue;

                    string appxPath = Path.Combine(contentDir, "AppxManifest.xml");
                    if (string.IsNullOrEmpty(declaredExe) && File.Exists(appxPath))
                    {
                        try
                        {
                            string xml = File.ReadAllText(appxPath, Encoding.UTF8);
                            if (string.IsNullOrEmpty(title))
                            {
                                Match mDisp = Regex.Match(xml, "<DisplayName>([^<]+)</DisplayName>");
                                if (mDisp.Success) title = mDisp.Groups[1].Value;
                            }
                            MatchCollection mApps = Regex.Matches(xml, "<Application[^>]+Executable=\"([^\"]+)\"");
                            for (int e = 0; e < mApps.Count; e++)
                            {
                                string rel = mApps[e].Groups[1].Value;
                                if (IsJunkExeName(Path.GetFileName(rel))) continue;
                                string candidate = Path.Combine(contentDir, rel.Replace('/', '\\'));
                                if (File.Exists(candidate))
                                {
                                    declaredExe = candidate;
                                    break;
                                }
                            }
                        }
                        catch { }
                    }

                    // Fallback: check top-level Content\ for a non-helper .exe
                    if (string.IsNullOrEmpty(declaredExe))
                    {
                        declaredExe = FindFirstGameExe(contentDir, folderName);
                    }

                    // MUST actually have a real game .exe (excludes DLC / graphics packs)
                    if (string.IsNullOrEmpty(declaredExe) || !File.Exists(declaredExe)) continue;

                    if (string.IsNullOrEmpty(title) || title.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                    {
                        title = folderName.Replace("- ", ": ");
                    }

                    string helperExe = Path.Combine(contentDir, "gamelaunchhelper.exe");
                    string launchExe = File.Exists(helperExe) ? helperExe : declaredExe;
                    coverPath = FindXboxCover(contentDir, logo480, logo150, storeLogo, splash);

                    string id = MakeSafeId("xbox", folderName);
                    if (seenIds.Contains(id)) continue;
                    seenIds.Add(id);

                    GameEntry g = new GameEntry();
                    g.Id = id;
                    g.Title = title.Trim();
                    g.Platform = "xbox";
                    g.InstallDir = contentDir;
                    g.ExePath = launchExe;
                    g.IconExePath = declaredExe;
                    g.CoverPath = coverPath;
                    target.Add(g);
                }
            }
        }

        private static void ScanEpicGames(List<GameEntry> target)
        {
            string manifestDir = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
            if (!Directory.Exists(manifestDir)) return;
            string[] items;
            try { items = Directory.GetFiles(manifestDir, "*.item"); }
            catch { return; }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < items.Length; i++)
            {
                try
                {
                    string json = File.ReadAllText(items[i], Encoding.UTF8);
                    string displayName = AppConfig.ExtractJsonString(json, "DisplayName");
                    string appName = AppConfig.ExtractJsonString(json, "AppName");
                    string installLoc = AppConfig.ExtractJsonString(json, "InstallLocation");
                    string launchExe = AppConfig.ExtractJsonString(json, "LaunchExecutable");

                    if (string.IsNullOrEmpty(displayName) || string.IsNullOrEmpty(appName)) continue;
                    if (seen.Contains(appName)) continue;
                    if (string.IsNullOrEmpty(installLoc) || !Directory.Exists(installLoc)) continue;
                    seen.Add(appName);

                    string fullExe = "";
                    if (!string.IsNullOrEmpty(launchExe))
                    {
                        string cand = Path.Combine(installLoc, launchExe.Replace('/', '\\'));
                        if (File.Exists(cand)) fullExe = cand;
                    }

                    GameEntry g = new GameEntry();
                    g.Id = MakeSafeId("epic", appName);
                    g.Title = displayName.Trim();
                    g.Platform = "epic";
                    g.AppId = appName;
                    g.InstallDir = installLoc;
                    g.ExePath = fullExe;
                    g.IconExePath = fullExe;
                    g.LaunchUri = "com.epicgames.launcher://apps/" + Uri.EscapeDataString(appName) + "?action=launch&silent=true";
                    target.Add(g);
                }
                catch { }
            }
        }

        private static void ScanEaGames(List<GameEntry> target)
        {
            string[] roots = new string[] { @"E:\Program Files\EA Games", @"C:\Program Files\EA Games" };
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int r = 0; r < roots.Length; r++)
            {
                string root = roots[r];
                if (!Directory.Exists(root)) continue;
                string[] dirs;
                try { dirs = Directory.GetDirectories(root); }
                catch { continue; }

                for (int i = 0; i < dirs.Length; i++)
                {
                    string gameDir = dirs[i];
                    string folderName = Path.GetFileName(gameDir);
                    string exe = FindFirstGameExe(gameDir, folderName);
                    if (string.IsNullOrEmpty(exe))
                    {
                        string binDir = Path.Combine(gameDir, "Bin");
                        if (Directory.Exists(binDir)) exe = FindFirstGameExe(binDir, folderName);
                    }
                    if (string.IsNullOrEmpty(exe)) continue;

                    string id = MakeSafeId("ea", folderName);
                    if (seenIds.Contains(id)) continue;
                    seenIds.Add(id);

                    GameEntry g = new GameEntry();
                    g.Id = id;
                    g.Title = folderName;
                    g.Platform = "ea";
                    g.InstallDir = gameDir;
                    g.ExePath = exe;
                    g.IconExePath = exe;
                    target.Add(g);
                }
            }
        }

        private static void ScanUbisoftGames(List<GameEntry> target)
        {
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey installsKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs"))
                {
                    if (installsKey == null) return;
                    string[] subNames = installsKey.GetSubKeyNames();
                    for (int i = 0; i < subNames.Length; i++)
                    {
                        string uplayId = subNames[i];
                        if (string.IsNullOrEmpty(uplayId)) continue;
                        string installDir = "";
                        try
                        {
                            using (RegistryKey gameKey = installsKey.OpenSubKey(uplayId))
                            {
                                if (gameKey == null) continue;
                                object val = gameKey.GetValue("InstallDir");
                                if (val != null) installDir = val.ToString().Trim().TrimEnd('\\', '/');
                            }
                        }
                        catch { continue; }
                        if (string.IsNullOrEmpty(installDir) || !Directory.Exists(installDir)) continue;

                        string folderName = Path.GetFileName(installDir);
                        if (string.IsNullOrEmpty(folderName)) folderName = "Ubisoft " + uplayId;
                        string id = MakeSafeId("ubisoft", uplayId);
                        if (seenIds.Contains(id)) continue;
                        seenIds.Add(id);

                        string exe = FindFirstGameExe(installDir, folderName);
                        GameEntry g = new GameEntry();
                        g.Id = id;
                        g.Title = folderName;
                        g.Platform = "ubisoft";
                        g.InstallDir = installDir;
                        g.LaunchUri = "uplay://launch/" + uplayId + "/0";
                        g.ExePath = exe ?? "";
                        g.IconExePath = exe ?? "";
                        target.Add(g);
                    }
                }
            }
            catch { }
        }

        private static void EnsureLibraryFresh()
        {
            lock (LibraryLock)
            {
                if (LastLibraryScanUtc != DateTime.MinValue &&
                    (DateTime.UtcNow - LastLibraryScanUtc).TotalSeconds < LibraryCacheSeconds)
                {
                    return;
                }
            }
            lock (RefreshLock)
            {
                lock (LibraryLock)
                {
                    if (LastLibraryScanUtc != DateTime.MinValue &&
                        (DateTime.UtcNow - LastLibraryScanUtc).TotalSeconds < LibraryCacheSeconds)
                    {
                        return;
                    }
                }
                RefreshLibraryCore();
            }
        }

        private static void RefreshLibraryCore()
        {
            List<GameEntry> list = new List<GameEntry>();
            ScanSteamGames(list);
            ScanXboxGames(list);
            ScanEpicGames(list);
            ScanEaGames(list);
            ScanUbisoftGames(list);

            list.Sort(delegate(GameEntry a, GameEntry b)
            {
                return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });

            Dictionary<string, GameEntry> map = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                GameEntry g = list[i];
                g.NormalizedDirPrefix = "";
                g.CleanExeName = "";
                if (!string.IsNullOrEmpty(g.InstallDir))
                {
                    string norm = g.InstallDir.Replace('/', '\\').TrimEnd('\\');
                    if (norm.Length > 3) g.NormalizedDirPrefix = norm + "\\";
                }
                if (!string.IsNullOrEmpty(g.ExePath))
                {
                    try
                    {
                        string fn = Path.GetFileName(g.ExePath);
                        if (!string.IsNullOrEmpty(fn) && !IsJunkExeName(fn))
                        {
                            g.CleanExeName = Path.GetFileNameWithoutExtension(g.ExePath);
                        }
                    }
                    catch { }
                }
                if (!map.ContainsKey(g.Id)) map[g.Id] = g;
            }

            lock (LibraryLock)
            {
                CachedGames = list;
                GamesById = map;
                LastLibraryScanUtc = DateTime.UtcNow;
            }
        }

        private static string TryGetProcessImagePath(uint pid)
        {
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc == IntPtr.Zero) return "";
                StringBuilder sb = new StringBuilder(1024);
                int cap = sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref cap) && cap > 0)
                {
                    return sb.ToString(0, cap);
                }
            }
            catch { }
            finally
            {
                if (hProc != IntPtr.Zero)
                {
                    try { CloseHandle(hProc); } catch { }
                }
            }
            return "";
        }

        public static List<RunningGameInfo> DetectRunningGames(Dictionary<uint, string> candidateProcs)
        {
            List<GameEntry> games;
            lock (LibraryLock)
            {
                if (LastLibraryScanUtc == DateTime.MinValue)
                {
                    if (Interlocked.CompareExchange(ref AsyncInitialScanStarted, 1, 0) == 0)
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try { EnsureLibraryFresh(); } catch { }
                        });
                    }
                    return new List<RunningGameInfo>();
                }
                games = new List<GameEntry>(CachedGames);
            }

            List<RunningGameInfo> found = new List<RunningGameInfo>();
            HashSet<string> foundIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (candidateProcs != null && candidateProcs.Count > 0 && games.Count > 0)
            {
                // Prune vanished PIDs from PidPathCache to prevent unbounded growth and stale PID reuse
                lock (PidPathCacheLock)
                {
                    List<uint> deadPids = null;
                    foreach (KeyValuePair<uint, string> entry in PidProcNameCache)
                    {
                        string curName;
                        if (!candidateProcs.TryGetValue(entry.Key, out curName) ||
                            !string.Equals(curName, entry.Value, StringComparison.OrdinalIgnoreCase))
                        {
                            if (deadPids == null) deadPids = new List<uint>();
                            deadPids.Add(entry.Key);
                        }
                    }
                    if (deadPids != null)
                    {
                        for (int i = 0; i < deadPids.Count; i++)
                        {
                            PidPathCache.Remove(deadPids[i]);
                            PidProcNameCache.Remove(deadPids[i]);
                        }
                    }
                }

                foreach (KeyValuePair<uint, string> kv in candidateProcs)
                {
                    string procName = kv.Value;
                    if (string.IsNullOrEmpty(procName) || IgnoredRunningProcNames.Contains(procName)) continue;
                    if (IsJunkExeName(procName + ".exe")) continue;

                    string imgPath;
                    bool cacheHit = false;
                    lock (PidPathCacheLock)
                    {
                        string cachedName;
                        if (PidProcNameCache.TryGetValue(kv.Key, out cachedName) &&
                            string.Equals(cachedName, procName, StringComparison.OrdinalIgnoreCase) &&
                            PidPathCache.TryGetValue(kv.Key, out imgPath))
                        {
                            cacheHit = true;
                        }
                        else
                        {
                            imgPath = null;
                        }
                    }
                    if (!cacheHit)
                    {
                        imgPath = TryGetProcessImagePath(kv.Key);
                        lock (PidPathCacheLock)
                        {
                            PidPathCache[kv.Key] = imgPath;
                            PidProcNameCache[kv.Key] = procName;
                        }
                    }

                    string matchedId = null;
                    string matchedPlat = null;

                    if (!string.IsNullOrEmpty(imgPath))
                    {
                        string imgFile = "";
                        try { imgFile = Path.GetFileName(imgPath); } catch { }
                        if (!string.IsNullOrEmpty(imgFile) && IsJunkExeName(imgFile)) continue;

                        for (int g = 0; g < games.Count; g++)
                        {
                            string pfx = games[g].NormalizedDirPrefix;
                            if (!string.IsNullOrEmpty(pfx) && imgPath.StartsWith(pfx, StringComparison.OrdinalIgnoreCase))
                            {
                                matchedId = games[g].Id;
                                matchedPlat = games[g].Platform;
                                break;
                            }
                        }
                    }

                    if (matchedId == null)
                    {
                        for (int g = 0; g < games.Count; g++)
                        {
                            string exName = games[g].CleanExeName;
                            if (!string.IsNullOrEmpty(exName) && string.Equals(exName, procName, StringComparison.OrdinalIgnoreCase))
                            {
                                matchedId = games[g].Id;
                                matchedPlat = games[g].Platform;
                                break;
                            }
                        }
                    }

                    if (matchedId != null && !foundIds.Contains(matchedId))
                    {
                        foundIds.Add(matchedId);
                        RunningGameInfo info = new RunningGameInfo();
                        info.Id = matchedId;
                        info.Platform = matchedPlat ?? "";
                        found.Add(info);
                    }
                }
            }
            else
            {
                lock (PidPathCacheLock)
                {
                    if (PidPathCache.Count > 0) PidPathCache.Clear();
                    if (PidProcNameCache.Count > 0) PidProcNameCache.Clear();
                }
            }

            lock (RunningLock)
            {
                RunningGameIds = foundIds;
            }
            return found;
        }

        public static bool IsGameRunning(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            lock (RunningLock)
            {
                return RunningGameIds.Contains(id);
            }
        }

        public static string GetLibraryJson()
        {
            EnsureLibraryFresh();

            List<GameEntry> games;
            lock (LibraryLock)
            {
                games = new List<GameEntry>(CachedGames);
            }

            Dictionary<string, long> recentSnap;
            lock (RecentLock)
            {
                recentSnap = new Dictionary<string, long>(LoadRecentGamesLocked(), StringComparer.OrdinalIgnoreCase);
            }

            HashSet<string> runningSnap;
            lock (RunningLock)
            {
                runningSnap = new HashSet<string>(RunningGameIds, StringComparer.OrdinalIgnoreCase);
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,");
            sb.Append("\"games\":[");
            for (int i = 0; i < games.Count; i++)
            {
                GameEntry g = games[i];
                if (i > 0) sb.Append(",");
                bool hasLocalCover = !string.IsNullOrEmpty(g.CoverPath) || !string.IsNullOrEmpty(g.IconExePath);
                long recentTs = 0;
                if (!string.IsNullOrEmpty(g.Id)) recentSnap.TryGetValue(g.Id, out recentTs);
                long lastPlayed = Math.Max(g.LastPlayed, recentTs);
                bool isRun = !string.IsNullOrEmpty(g.Id) && runningSnap.Contains(g.Id);
                sb.Append("{\"id\":\"").Append(Program.Esc(g.Id))
                  .Append("\",\"title\":\"").Append(Program.Esc(g.Title))
                  .Append("\",\"platform\":\"").Append(Program.Esc(g.Platform))
                  .Append("\",\"appId\":\"").Append(Program.Esc(g.AppId))
                  .Append("\",\"hasLocalCover\":").Append(hasLocalCover ? "true" : "false")
                  .Append(",\"running\":").Append(isRun ? "true" : "false")
                  .Append(",\"coverUrl\":\"").Append(Program.Esc(g.RemoteCover))
                  .Append("\",\"sizeMB\":").Append((g.SizeBytes / (1024L * 1024L)).ToString())
                  .Append(",\"lastPlayed\":").Append(lastPlayed.ToString(CultureInfo.InvariantCulture))
                  .Append("}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string GetMimeForPath(string path)
        {
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            if (ext == ".png") return "image/png";
            if (ext == ".webp") return "image/webp";
            if (ext == ".gif") return "image/gif";
            return "image/jpeg";
        }

        private static byte[] ExtractExeIconPng(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return null;
            lock (IconCacheLock)
            {
                byte[] cached;
                if (ExtractedIconCache.TryGetValue(exePath, out cached)) return cached;
            }
            byte[] png = null;
            try
            {
                IntPtr[] hIcons = new IntPtr[1];
                uint[] iconIds = new uint[1];
                uint extracted = PrivateExtractIcons(exePath, 0, 256, 256, hIcons, iconIds, 1, 0);
                if (extracted > 0 && hIcons[0] != IntPtr.Zero)
                {
                    try
                    {
                        using (Icon ic = Icon.FromHandle(hIcons[0]))
                        using (Bitmap bmp = ic.ToBitmap())
                        using (MemoryStream ms = new MemoryStream())
                        {
                            bmp.Save(ms, ImageFormat.Png);
                            png = ms.ToArray();
                        }
                    }
                    finally
                    {
                        DestroyIcon(hIcons[0]);
                    }
                }
                if (png == null)
                {
                    using (Icon ic = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ic != null)
                        {
                            using (Bitmap bmp = ic.ToBitmap())
                            using (MemoryStream ms = new MemoryStream())
                            {
                                bmp.Save(ms, ImageFormat.Png);
                                png = ms.ToArray();
                            }
                        }
                    }
                }
            }
            catch { }

            if (png != null)
            {
                lock (IconCacheLock)
                {
                    if (ExtractedIconCache.Count > 64) ExtractedIconCache.Clear();
                    ExtractedIconCache[exePath] = png;
                }
            }
            return png;
        }

        public static byte[] GetCoverBytes(string id, out string mime)
        {
            mime = "image/jpeg";
            if (string.IsNullOrEmpty(id)) return null;
            EnsureLibraryFresh();

            GameEntry g = null;
            lock (LibraryLock)
            {
                GamesById.TryGetValue(id, out g);
            }
            if (g == null) return null;

            if (!string.IsNullOrEmpty(g.CoverPath) && File.Exists(g.CoverPath))
            {
                try
                {
                    mime = GetMimeForPath(g.CoverPath);
                    return File.ReadAllBytes(g.CoverPath);
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(g.IconExePath) && File.Exists(g.IconExePath))
            {
                byte[] png = ExtractExeIconPng(g.IconExePath);
                if (png != null && png.Length > 0)
                {
                    mime = "image/png";
                    return png;
                }
            }

            return null;
        }

        public static string LaunchGame(string id)
        {
            if (string.IsNullOrEmpty(id)) return "{\"ok\":false,\"message\":\"ID de juego vacio\"}";
            EnsureLibraryFresh();

            GameEntry g = null;
            lock (LibraryLock)
            {
                GamesById.TryGetValue(id, out g);
            }
            if (g == null) return "{\"ok\":false,\"message\":\"Juego no encontrado\"}";

            try
            {
                if (!string.IsNullOrEmpty(g.LaunchUri))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(g.LaunchUri);
                    psi.UseShellExecute = true;
                    Program.StartDetached(psi);
                    long nowSec = NowUnixSeconds();
                    RecordRecentLaunch(g.Id, nowSec);
                    return "{\"ok\":true,\"title\":\"" + Program.Esc(g.Title) + "\",\"lastPlayed\":" + nowSec.ToString(CultureInfo.InvariantCulture) + ",\"message\":\"Iniciando " + Program.Esc(g.Title) + "\"}";
                }
                if (!string.IsNullOrEmpty(g.ExePath) && File.Exists(g.ExePath))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(g.ExePath);
                    psi.WorkingDirectory = Path.GetDirectoryName(g.ExePath);
                    psi.UseShellExecute = true;
                    Program.StartDetached(psi);
                    long nowSec = NowUnixSeconds();
                    RecordRecentLaunch(g.Id, nowSec);
                    return "{\"ok\":true,\"title\":\"" + Program.Esc(g.Title) + "\",\"lastPlayed\":" + nowSec.ToString(CultureInfo.InvariantCulture) + ",\"message\":\"Iniciando " + Program.Esc(g.Title) + "\"}";
                }
                return "{\"ok\":false,\"message\":\"Ejecutable no encontrado para " + Program.Esc(g.Title) + "\"}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("GameLauncherManager.LaunchGame", ex);
                return "{\"ok\":false,\"message\":\"" + Program.Esc(ex.Message) + "\"}";
            }
        }
    }
}
