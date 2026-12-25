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

        // Customization & USB Fixed-IP settings
        public static bool WeatherAuto = true;
        public static string WeatherCity = "Tucumán";
        public static string WeatherLat = "-26.816";
        public static string WeatherLon = "-65.2154";
        public static string FavoriteTeams = "Boca Juniors,San Martín de Tucumán,Argentina";
        public static bool AutoUsbAdb = true;
        public static string AdbPath = @"C:\Android\Sdk\platform-tools\adb.exe";
        public static int DisconnectSleepSeconds = 20;
        public static bool DemoMode = false;

        // Explicit special rules (user-requested defaults, all configurable/removable)
        // Regla especial pedida: cambiar salida a Altavoces 2.1 al abrir Stremio y restaurar al cerrar
        public static bool StremioAutoAudio = true;
        // Regla especial pedida: abrir Stremio en monitor 2 y presionar F para pantalla completa
        public static bool StremioMonitor2Fullscreen = true;
        // Regla especial pedida: ocultar ventana de EA Desktop al cerrar SWGoH
        public static bool SwgohHideEaApp = true;
        public static bool DiscordDeckMigrated = false;

        // 15-feature round preferences & hardware alerts
        public static bool AutoStadiumFavorites = false;
        public static bool FavAutoAlerts = true;
        public static bool FavAlertGoals = true;
        public static bool FavAlertKickoff = true;
        public static bool FavAlertRedCards = true;
        public static bool FavAlertYellowCards = true;
        public static bool FavFinalOverlay = true;
        public static bool FavChampionOverlay = true;
        public static bool FavGoalJumpScreen = true;
        public static bool FavAlertVibration = true;
        public static string AlertTeams = "Boca Juniors,San Martín de Tucumán,Argentina";
        public static bool HwAlertsEnabled = true;
        public static int CpuTempAlertC = 85;
        public static int GpuTempAlertC = 85;
        public static int DiskLowAlertGB = 15;

        public class CustomButtonConfig
        {
            public string Id;
            public string Label;
            public string Kind;     // "builtin" | "app" | "url" | "free" | "macro"
            public string Target;
            public bool Enabled;
            public string Icon;
            public string Monitor;  // "auto" | "primary" | "secondary"
            public string Color;    // Optional "#RRGGBB" tint
            public bool CollapsedOnly;

            public CustomButtonConfig()
            {
                Id = "";
                Label = "";
                Kind = "builtin";
                Target = "";
                Enabled = true;
                Icon = "";
                Monitor = "auto";
                Color = "";
                CollapsedOnly = false;
            }

            public CustomButtonConfig(string id, string label, string kind, string target, bool enabled, string icon, string monitor)
                : this(id, label, kind, target, enabled, icon, monitor, "", false)
            {
            }

            public CustomButtonConfig(string id, string label, string kind, string target, bool enabled, string icon, string monitor, string color)
                : this(id, label, kind, target, enabled, icon, monitor, color, false)
            {
            }

            public CustomButtonConfig(string id, string label, string kind, string target, bool enabled, string icon, string monitor, string color, bool collapsedOnly)
            {
                Id = id ?? "";
                Label = label ?? "";
                Kind = string.IsNullOrEmpty(kind) ? "builtin" : kind;
                Target = target ?? "";
                Enabled = enabled;
                Icon = icon ?? "";
                Monitor = string.IsNullOrEmpty(monitor) ? "auto" : monitor;
                Color = color ?? "";
                CollapsedOnly = collapsedOnly;
            }

            public CustomButtonConfig Clone()
            {
                return new CustomButtonConfig(Id, Label, Kind, Target, Enabled, Icon, Monitor, Color, CollapsedOnly);
            }
        }

        private static readonly object ButtonsLock = new object();
        private static readonly object SaveLock = new object();
        public static List<CustomButtonConfig> CustomButtons = CreateDefaultButtons();

        private static string LastBaseDir = "";

        private static List<CustomButtonConfig> CreateDefaultButtons()
        {
            List<CustomButtonConfig> list = new List<CustomButtonConfig>();
            // Fila 1: Entretenimiento & Pantalla
            list.Add(new CustomButtonConfig("games", "Juegos", "builtin", "", true, "games", "auto", "", false));
            list.Add(new CustomButtonConfig("stremio", "Stremio", "builtin", "", true, "stremio", "primary", "", false));
            list.Add(new CustomButtonConfig("ytmusic", "YT Music", "builtin", "", true, "ytmusic", "auto", "", false));
            list.Add(new CustomButtonConfig("screenshot", "Captura", "builtin", "", true, "screenshot", "auto", "", false));
            list.Add(new CustomButtonConfig("pip", "Vista Cine", "builtin", "", true, "pip", "auto", "", true));
            list.Add(new CustomButtonConfig("phone_dim", "Modo Noche", "builtin", "", true, "phone_dim", "auto", "", true));
            // Fila 2: Comunicación, Audio & Captura
            list.Add(new CustomButtonConfig("discord", "Discord", "builtin", "", true, "discord", "auto", "", false));
            list.Add(new CustomButtonConfig("mutemic", "Mute Mic", "builtin", "", true, "mutemic", "auto", "", false));
            list.Add(new CustomButtonConfig("audiohub", "Audio", "builtin", "", true, "audiohub", "auto", "", false));
            list.Add(new CustomButtonConfig("clipboard", "Portapapeles", "builtin", "", true, "clipboard", "auto", "", false));
            list.Add(new CustomButtonConfig("switchaudio", "Cambiar Audio", "builtin", "", true, "switchaudio", "auto", "", true));
            list.Add(new CustomButtonConfig("snip", "Recorte", "builtin", "", true, "snip", "auto", "", true));
            // Fila 3: Sistema, Celular & Energía
            list.Add(new CustomButtonConfig("phone_usbtether", "USB Internet", "builtin", "", true, "phone_usbtether", "auto", "", false));
            list.Add(new CustomButtonConfig("settings", "Ajustes Win", "builtin", "", true, "settings", "auto", "", false));
            list.Add(new CustomButtonConfig("taskmgr", "Tareas", "builtin", "", true, "taskmgr", "auto", "", false));
            list.Add(new CustomButtonConfig("power", "Energía", "builtin", "", true, "power", "auto", "", false));
            list.Add(new CustomButtonConfig("desktop", "Escritorio", "builtin", "", true, "desktop", "auto", "", true));
            list.Add(new CustomButtonConfig("phone_flashlight", "Linterna", "builtin", "", true, "phone_flashlight", "auto", "", true));
            return list;
        }

        public static void ResetDefaultButtons()
        {
            lock (ButtonsLock)
            {
                CustomButtons = CreateDefaultButtons();
            }
        }

        public static List<CustomButtonConfig> GetCustomButtonsSnapshot()
        {
            lock (ButtonsLock)
            {
                List<CustomButtonConfig> copy = new List<CustomButtonConfig>(CustomButtons.Count);
                for (int i = 0; i < CustomButtons.Count; i++)
                {
                    if (CustomButtons[i] != null) copy.Add(CustomButtons[i].Clone());
                }
                return copy;
            }
        }

        public static void SetCustomButtons(List<CustomButtonConfig> list)
        {
            lock (ButtonsLock)
            {
                List<CustomButtonConfig> copy = new List<CustomButtonConfig>();
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] != null) copy.Add(list[i].Clone());
                    }
                }
                CustomButtons = copy;
            }
        }

        public static CustomButtonConfig FindCustomButton(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (ButtonsLock)
            {
                for (int i = 0; i < CustomButtons.Count; i++)
                {
                    CustomButtonConfig b = CustomButtons[i];
                    if (b != null && string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        return b.Clone();
                    }
                }
            }
            return null;
        }

        private static string SanitizeKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return "builtin";
            string k = kind.Trim().ToLowerInvariant();
            if (k == "app" || k == "url" || k == "builtin" || k == "free" || k == "macro") return k;
            return "builtin";
        }

        private static string SanitizeMonitor(string mon)
        {
            if (string.IsNullOrEmpty(mon)) return "auto";
            string m = mon.Trim().ToLowerInvariant();
            if (m == "primary" || m == "secondary" || m == "auto") return m;
            return "auto";
        }

        private static List<CustomButtonConfig> ExtractCustomButtons(string json)
        {
            int p = FindKeyValueStart(json, "customButtons");
            if (p < 0 || p >= json.Length || json[p] != '[') return null;

            List<CustomButtonConfig> list = new List<CustomButtonConfig>();
            int pos = p + 1;
            while (pos < json.Length)
            {
                while (pos < json.Length && (char.IsWhiteSpace(json[pos]) || json[pos] == ',')) pos++;
                if (pos >= json.Length || json[pos] == ']') break;
                if (json[pos] != '{')
                {
                    pos++;
                    continue;
                }
                int objStart = pos;
                int depth = 0;
                int objEnd = -1;
                bool inStr = false;
                bool esc = false;
                for (int i = objStart; i < json.Length; i++)
                {
                    char ch = json[i];
                    if (esc) { esc = false; continue; }
                    if (ch == '\\' && inStr) { esc = true; continue; }
                    if (ch == '"') { inStr = !inStr; continue; }
                    if (!inStr)
                    {
                        if (ch == '{') depth++;
                        else if (ch == '}')
                        {
                            depth--;
                            if (depth == 0) { objEnd = i; break; }
                        }
                    }
                }
                if (objEnd < 0) break;
                string obj = json.Substring(objStart, objEnd - objStart + 1);
                pos = objEnd + 1;

                string id = ExtractJsonString(obj, "id");
                if (string.IsNullOrEmpty(id)) continue;
                string label = ExtractJsonString(obj, "label") ?? id;
                string kind = SanitizeKind(ExtractJsonString(obj, "kind"));
                string target = ExtractJsonString(obj, "target") ?? "";
                bool enabled = ExtractJsonBool(obj, "enabled", true);
                string icon = ExtractJsonString(obj, "icon") ?? id;
                string monitor = SanitizeMonitor(ExtractJsonString(obj, "monitor"));
                string color = ExtractJsonString(obj, "color") ?? "";
                bool collapsedOnly = ExtractJsonBool(obj, "collapsedOnly", false);
                list.Add(new CustomButtonConfig(id.Trim(), label.Trim(), kind, target.Trim(), enabled, icon.Trim(), monitor, color.Trim(), collapsedOnly));
            }
            return list.Count > 0 ? list : null;
        }

        public static void Load(string baseDir)
        {
            LastBaseDir = baseDir ?? "";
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

                WeatherAuto = ExtractJsonBool(json, "weatherAuto", WeatherAuto);

                s = ExtractJsonString(json, "weatherCity");
                if (!string.IsNullOrEmpty(s)) WeatherCity = s.Trim();

                s = ExtractJsonString(json, "weatherLat");
                if (!string.IsNullOrEmpty(s)) WeatherLat = s.Trim();

                s = ExtractJsonString(json, "weatherLon");
                if (!string.IsNullOrEmpty(s)) WeatherLon = s.Trim();

                s = ExtractJsonString(json, "favoriteTeams");
                if (s != null) FavoriteTeams = s.Trim();

                AutoUsbAdb = ExtractJsonBool(json, "autoUsbAdb", AutoUsbAdb);

                s = ExtractJsonString(json, "adbPath");
                if (!string.IsNullOrEmpty(s)) AdbPath = s.Trim();

                int dSleep = ExtractJsonInt(json, "disconnectSleepSeconds", DisconnectSleepSeconds);
                if (dSleep >= 5 && dSleep <= 300) DisconnectSleepSeconds = dSleep;

                DemoMode = ExtractJsonBool(json, "demoMode", DemoMode);

                StremioAutoAudio = ExtractJsonBool(json, "stremioAutoAudio", StremioAutoAudio);
                StremioMonitor2Fullscreen = ExtractJsonBool(json, "stremioMonitor2Fullscreen", StremioMonitor2Fullscreen);
                SwgohHideEaApp = ExtractJsonBool(json, "swgohHideEaApp", SwgohHideEaApp);
                DiscordDeckMigrated = ExtractJsonBool(json, "discordDeckMigrated", false);

                AutoStadiumFavorites = ExtractJsonBool(json, "autoStadiumFavorites", AutoStadiumFavorites);
                FavAutoAlerts = ExtractJsonBool(json, "favAutoAlerts", FavAutoAlerts);
                FavAlertGoals = ExtractJsonBool(json, "favAlertGoals", FavAlertGoals);
                FavAlertKickoff = ExtractJsonBool(json, "favAlertKickoff", FavAlertKickoff);
                FavAlertRedCards = ExtractJsonBool(json, "favAlertRedCards", FavAlertRedCards);
                FavAlertYellowCards = ExtractJsonBool(json, "favAlertYellowCards", FavAlertYellowCards);
                FavFinalOverlay = ExtractJsonBool(json, "favFinalOverlay", FavFinalOverlay);
                FavChampionOverlay = ExtractJsonBool(json, "favChampionOverlay", FavChampionOverlay);
                FavGoalJumpScreen = ExtractJsonBool(json, "favGoalJumpScreen", FavGoalJumpScreen);
                FavAlertVibration = ExtractJsonBool(json, "favAlertVibration", FavAlertVibration);
                s = ExtractJsonString(json, "alertTeams");
                if (s != null) AlertTeams = s.Trim();
                HwAlertsEnabled = ExtractJsonBool(json, "hwAlertsEnabled", HwAlertsEnabled);
                int cAlert = ExtractJsonInt(json, "cpuTempAlertC", CpuTempAlertC);
                if (cAlert >= 50 && cAlert <= 110) CpuTempAlertC = cAlert;
                int gAlert = ExtractJsonInt(json, "gpuTempAlertC", GpuTempAlertC);
                if (gAlert >= 50 && gAlert <= 110) GpuTempAlertC = gAlert;
                int dAlert = ExtractJsonInt(json, "diskLowAlertGB", DiskLowAlertGB);
                if (dAlert >= 1 && dAlert <= 500) DiskLowAlertGB = dAlert;

                List<CustomButtonConfig> parsedButtons = ExtractCustomButtons(json);
                if (parsedButtons != null && parsedButtons.Count > 0)
                {
                    lock (ButtonsLock) { CustomButtons = parsedButtons; }
                }
                else
                {
                    ResetDefaultButtons();
                }

                if (!DiscordDeckMigrated)
                {
                    lock (ButtonsLock)
                    {
                        for (int i = 0; i < CustomButtons.Count; i++)
                        {
                            CustomButtonConfig b = CustomButtons[i];
                            if (b == null) continue;
                            if (string.Equals(b.Id, "discordmute", StringComparison.OrdinalIgnoreCase))
                            {
                                b.Id = "free_1";
                                b.Label = "Libre";
                                b.Kind = "free";
                                b.Target = "";
                                b.Icon = "free";
                                b.Monitor = "auto";
                                b.Enabled = true;
                            }
                            else if (string.Equals(b.Id, "discorddeafen", StringComparison.OrdinalIgnoreCase))
                            {
                                b.Id = "free_2";
                                b.Label = "Libre";
                                b.Kind = "free";
                                b.Target = "";
                                b.Icon = "free";
                                b.Monitor = "auto";
                                b.Enabled = true;
                            }
                        }
                    }
                    DiscordDeckMigrated = true;
                    Save(baseDir);
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("AppConfig.Load", ex);
            }
        }

        public static bool Save(string baseDir)
        {
            if (string.IsNullOrEmpty(baseDir)) baseDir = LastBaseDir;
            if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
            bool ok = false;
            lock (SaveLock)
            {
                try
                {
                    string path = Path.Combine(baseDir, "config.json");
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("{");
                    sb.AppendLine("  \"port\": " + Port + ",");
                    sb.AppendLine("  \"steamPath\": \"" + Program.Esc(SteamPath) + "\",");
                    sb.AppendLine("  \"stremioPath\": \"" + Program.Esc(StremioPath) + "\",");
                    sb.AppendLine("  \"swgohPath\": \"" + Program.Esc(SwgohPath) + "\",");
                    sb.AppendLine("  \"stremioAudioDevice\": \"" + Program.Esc(StremioAudioDevice) + "\",");
                    sb.AppendLine("  \"apiToken\": \"" + Program.Esc(ApiToken) + "\",");
                    sb.AppendLine("  \"idleTimeoutSeconds\": " + IdleTimeoutSeconds + ",");
                    sb.AppendLine("  \"weatherAuto\": " + (WeatherAuto ? "true" : "false") + ",");
                    sb.AppendLine("  \"weatherCity\": \"" + Program.Esc(WeatherCity) + "\",");
                    sb.AppendLine("  \"weatherLat\": \"" + Program.Esc(WeatherLat) + "\",");
                    sb.AppendLine("  \"weatherLon\": \"" + Program.Esc(WeatherLon) + "\",");
                    sb.AppendLine("  \"favoriteTeams\": \"" + Program.Esc(FavoriteTeams) + "\",");
                    sb.AppendLine("  \"autoUsbAdb\": " + (AutoUsbAdb ? "true" : "false") + ",");
                    sb.AppendLine("  \"adbPath\": \"" + Program.Esc(AdbPath) + "\",");
                    sb.AppendLine("  \"disconnectSleepSeconds\": " + DisconnectSleepSeconds + ",");
                    sb.AppendLine("  \"demoMode\": " + (DemoMode ? "true" : "false") + ",");
                    sb.AppendLine("  \"discordDeckMigrated\": " + (DiscordDeckMigrated ? "true" : "false") + ",");
                    sb.AppendLine("  \"autoStadiumFavorites\": " + (AutoStadiumFavorites ? "true" : "false") + ",");
                    sb.AppendLine("  \"alertTeams\": \"" + Program.Esc(FavoriteTeams) + "\",");
                    sb.AppendLine("  \"favFootballRules\": {");
                    sb.AppendLine("    \"favAutoAlerts\": " + (FavAutoAlerts ? "true" : "false") + ",");
                    sb.AppendLine("    \"favAlertGoals\": " + (FavAlertGoals ? "true" : "false") + ",");
                    sb.AppendLine("    \"favAlertKickoff\": " + (FavAlertKickoff ? "true" : "false") + ",");
                    sb.AppendLine("    \"favAlertRedCards\": " + (FavAlertRedCards ? "true" : "false") + ",");
                    sb.AppendLine("    \"favAlertYellowCards\": " + (FavAlertYellowCards ? "true" : "false") + ",");
                    sb.AppendLine("    \"favFinalOverlay\": " + (FavFinalOverlay ? "true" : "false") + ",");
                    sb.AppendLine("    \"favChampionOverlay\": " + (FavChampionOverlay ? "true" : "false") + ",");
                    sb.AppendLine("    \"favGoalJumpScreen\": " + (FavGoalJumpScreen ? "true" : "false") + ",");
                    sb.AppendLine("    \"favAlertVibration\": " + (FavAlertVibration ? "true" : "false"));
                    sb.AppendLine("  },");
                    sb.AppendLine("  \"hwAlertsEnabled\": " + (HwAlertsEnabled ? "true" : "false") + ",");
                    sb.AppendLine("  \"cpuTempAlertC\": " + CpuTempAlertC + ",");
                    sb.AppendLine("  \"gpuTempAlertC\": " + GpuTempAlertC + ",");
                    sb.AppendLine("  \"diskLowAlertGB\": " + DiskLowAlertGB + ",");
                    sb.AppendLine("  \"specialRules\": {");
                    sb.AppendLine("    \"stremioAutoAudio\": " + (StremioAutoAudio ? "true" : "false") + ",");
                    sb.AppendLine("    \"stremioMonitor2Fullscreen\": " + (StremioMonitor2Fullscreen ? "true" : "false") + ",");
                    sb.AppendLine("    \"swgohHideEaApp\": " + (SwgohHideEaApp ? "true" : "false"));
                    sb.AppendLine("  },");
                    sb.AppendLine("  \"customButtons\": [");
                    List<CustomButtonConfig> btns = GetCustomButtonsSnapshot();
                    if (btns.Count == 0)
                    {
                        btns = CreateDefaultButtons();
                    }
                    for (int i = 0; i < btns.Count; i++)
                    {
                        CustomButtonConfig b = btns[i];
                        sb.Append("    {\"id\":\"").Append(Program.Esc(b.Id))
                          .Append("\",\"label\":\"").Append(Program.Esc(b.Label))
                          .Append("\",\"kind\":\"").Append(Program.Esc(SanitizeKind(b.Kind)))
                          .Append("\",\"target\":\"").Append(Program.Esc(b.Target))
                          .Append("\",\"enabled\":").Append(b.Enabled ? "true" : "false")
                          .Append(",\"icon\":\"").Append(Program.Esc(b.Icon))
                          .Append("\",\"monitor\":\"").Append(Program.Esc(SanitizeMonitor(b.Monitor)))
                          .Append("\",\"color\":\"").Append(Program.Esc(b.Color ?? ""))
                          .Append("\",\"collapsedOnly\":").Append(b.CollapsedOnly ? "true" : "false")
                          .Append("}");
                        if (i < btns.Count - 1) sb.Append(",");
                        sb.AppendLine();
                    }
                    sb.AppendLine("  ]");
                    sb.AppendLine("}");
                    Program.WriteFileAtomically(path, sb.ToString());
                    ok = true;
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("AppConfig.Save", ex);
                    ok = false;
                }
            }
            if (ok) Program.InvalidateStatsCache();
            return ok;
        }

        public static string[] SplitTeamsList(string rawText)
        {
            if (string.IsNullOrEmpty(rawText)) return new string[0];
            string[] raw = rawText.Split(new char[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> list = new List<string>();
            for (int i = 0; i < raw.Length; i++)
            {
                string t = raw[i].Trim();
                if (t.Length == 0) continue;
                bool exists = false;
                for (int j = 0; j < list.Count; j++)
                {
                    if (string.Equals(list[j], t, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                }
                if (!exists) list.Add(t);
            }
            return list.ToArray();
        }

        public static string[] GetFavoriteTeamsList()
        {
            return SplitTeamsList(FavoriteTeams);
        }

        public static string[] GetAlertTeamsList()
        {
            return FavAutoAlerts ? GetFavoriteTeamsList() : new string[0];
        }

        public static string BuildClientConfigJson()
        {
            string[] teams = GetFavoriteTeamsList();
            string[] alertTeams = GetAlertTeamsList();
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"weatherCity\":\"").Append(Program.Esc(WeatherCity)).Append("\",");
            sb.Append("\"weatherLat\":\"").Append(Program.Esc(WeatherLat)).Append("\",");
            sb.Append("\"weatherLon\":\"").Append(Program.Esc(WeatherLon)).Append("\",");
            sb.Append("\"weatherAuto\":").Append(WeatherAuto ? "true" : "false").Append(",");
            sb.Append("\"disconnectSleepSeconds\":").Append(DisconnectSleepSeconds).Append(",");
            sb.Append("\"autoStadiumFavorites\":").Append(AutoStadiumFavorites ? "true" : "false").Append(",");
            sb.Append("\"favFootballRules\":{");
            sb.Append("\"autoAlerts\":").Append(FavAutoAlerts ? "true" : "false").Append(",");
            sb.Append("\"goals\":").Append(FavAlertGoals ? "true" : "false").Append(",");
            sb.Append("\"kickoff\":").Append(FavAlertKickoff ? "true" : "false").Append(",");
            sb.Append("\"redCards\":").Append(FavAlertRedCards ? "true" : "false").Append(",");
            sb.Append("\"yellowCards\":").Append(FavAlertYellowCards ? "true" : "false").Append(",");
            sb.Append("\"finalOverlay\":").Append(FavFinalOverlay ? "true" : "false").Append(",");
            sb.Append("\"championOverlay\":").Append(FavChampionOverlay ? "true" : "false").Append(",");
            sb.Append("\"goalJumpScreen\":").Append(FavGoalJumpScreen ? "true" : "false").Append(",");
            sb.Append("\"vibration\":").Append(FavAlertVibration ? "true" : "false").Append(",");
            sb.Append("\"autoStadium\":").Append(AutoStadiumFavorites ? "true" : "false");
            sb.Append("},");
            sb.Append("\"favoriteTeams\":[");
            for (int i = 0; i < teams.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("\"").Append(Program.Esc(teams[i])).Append("\"");
            }
            sb.Append("],");
            sb.Append("\"alertTeams\":[");
            for (int i = 0; i < alertTeams.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("\"").Append(Program.Esc(alertTeams[i])).Append("\"");
            }
            sb.Append("],");
            sb.Append("\"hwAlerts\":{");
            sb.Append("\"enabled\":").Append(HwAlertsEnabled ? "true" : "false").Append(",");
            sb.Append("\"cpuTempC\":").Append(CpuTempAlertC).Append(",");
            sb.Append("\"gpuTempC\":").Append(GpuTempAlertC).Append(",");
            sb.Append("\"diskLowGB\":").Append(DiskLowAlertGB);
            sb.Append("},");
            sb.Append("\"demoMode\":").Append(DemoSimulator.Enabled ? "true" : "false").Append(",");
            sb.Append("\"specialRules\":{");
            sb.Append("\"stremioAutoAudio\":").Append(StremioAutoAudio ? "true" : "false").Append(",");
            sb.Append("\"stremioMonitor2Fullscreen\":").Append(StremioMonitor2Fullscreen ? "true" : "false").Append(",");
            sb.Append("\"swgohHideEaApp\":").Append(SwgohHideEaApp ? "true" : "false");
            sb.Append("},");
            sb.Append("\"customButtons\":[");
            List<CustomButtonConfig> btns = GetCustomButtonsSnapshot();
            for (int i = 0; i < btns.Count; i++)
            {
                if (i > 0) sb.Append(",");
                CustomButtonConfig b = btns[i];
                sb.Append("{\"id\":\"").Append(Program.Esc(b.Id))
                  .Append("\",\"label\":\"").Append(Program.Esc(b.Label))
                  .Append("\",\"kind\":\"").Append(Program.Esc(SanitizeKind(b.Kind)))
                  .Append("\",\"target\":\"").Append(Program.Esc(b.Target))
                  .Append("\",\"enabled\":").Append(b.Enabled ? "true" : "false")
                  .Append(",\"icon\":\"").Append(Program.Esc(b.Icon))
                  .Append("\",\"monitor\":\"").Append(Program.Esc(SanitizeMonitor(b.Monitor)))
                  .Append("\",\"color\":\"").Append(Program.Esc(b.Color ?? ""))
                  .Append("\",\"collapsedOnly\":").Append(b.CollapsedOnly ? "true" : "false")
                  .Append("}");
            }
            sb.Append("]}");
            return sb.ToString();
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

        public static bool ExtractJsonBool(string json, string key, bool defaultValue)
        {
            int p = FindKeyValueStart(json, key);
            if (p < 0 || p >= json.Length) return defaultValue;
            if (string.Compare(json, p, "true", 0, 4, StringComparison.OrdinalIgnoreCase) == 0) return true;
            if (string.Compare(json, p, "false", 0, 5, StringComparison.OrdinalIgnoreCase) == 0) return false;
            return defaultValue;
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

        public static string BuildDiagJson(double uptimeSec, bool clientActive, bool nvidiaRunning, long cacheHits, long cacheMisses, long processSnapshots, bool usbConnected, string usbSerial)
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
            sb.Append("\"usbConnected\":").Append(usbConnected ? "true" : "false").Append(",");
            sb.Append("\"usbSerial\":\"").Append(Program.Esc(usbSerial ?? "")).Append("\",");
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
