using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.Media.Control;
using Windows.Storage.Streams;


namespace PCMonitor
{
    // ==================== LIVE WIDGETS MANAGER (WEATHER, FUTBOL) ====================
    static class WidgetManager
    {
        private class FavScheduleSpec
        {
            public string LeagueSlug;
            public string TeamId;
            public FavScheduleSpec(string leagueSlug, string teamId)
            {
                LeagueSlug = leagueSlug;
                TeamId = teamId;
            }
        }

        private static string NormalizeFavTeamKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string formD = s.ToLowerInvariant().Trim().Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(formD.Length);
            for (int i = 0; i < formD.Length; i++)
            {
                char ch = formD[i];
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static void AddFavSpec(List<FavScheduleSpec> list, HashSet<string> seenIds, string leagueSlug, string teamId)
        {
            if (seenIds.Add(teamId))
            {
                list.Add(new FavScheduleSpec(leagueSlug, teamId));
            }
        }

        private static List<FavScheduleSpec> ResolveExtraFavTeamSchedules(string[] favTeams)
        {
            List<FavScheduleSpec> list = new List<FavScheduleSpec>();
            if (favTeams == null || favTeams.Length == 0) return list;
            HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < favTeams.Length; i++)
            {
                string key = NormalizeFavTeamKey(favTeams[i]);
                if (key.Length < 3) continue;
                // Boca (5) & San Martin de Tucuman (17814) already have dedicated fetches
                if (key.Contains("boca") || (key.Contains("san martin") && key.Contains("tucum"))) continue;

                if (key.Contains("inter miami")) AddFavSpec(list, seenIds, "usa.1", "20232");
                else if (key.Contains("river")) AddFavSpec(list, seenIds, "arg.1", "16");
                else if (key.Contains("independiente")) AddFavSpec(list, seenIds, "arg.1", "11");
                else if (key.Contains("racing")) AddFavSpec(list, seenIds, "arg.1", "15");
                else if (key.Contains("san lorenzo")) AddFavSpec(list, seenIds, "arg.1", "18");
                else if (key.Contains("atletico tucuman") || key.Contains("atl tucuman")) AddFavSpec(list, seenIds, "arg.1", "10481");
                else if (key.Contains("real madrid")) AddFavSpec(list, seenIds, "esp.1", "86");
                else if (key.Contains("barcelona")) AddFavSpec(list, seenIds, "esp.1", "83");
                else if (key == "argentina") AddFavSpec(list, seenIds, "all", "202");
                else if (key == "brasil" || key == "brazil") AddFavSpec(list, seenIds, "all", "205");
                else if (key == "espana" || key == "spain") AddFavSpec(list, seenIds, "all", "164");
            }
            return list;
        }

        private static readonly object LockObj = new object();
        private static readonly object GeoLock = new object();
        private static bool HasReady = false;
        private static byte[] CachedJsonBytes = Encoding.UTF8.GetBytes("{\"ready\":false}");
        private static byte[] CachedJsonGzipBytes = null;
        private static bool CachedJsonGzipUsed = false;
        private static string City = "Tucumán";
        private static string Lat = "-26.816";
        private static string Lon = "-65.2154";
        private static bool GeoLoaded = false;
        private static volatile bool WeatherDirty = false;

        private static byte[] GzipIfSmaller(byte[] raw, out bool usedGzip)
        {
            usedGzip = false;
            if (raw == null || raw.Length < 1024) return null;
            using (MemoryStream gzMs = new MemoryStream())
            {
                using (GZipStream gz = new GZipStream(gzMs, CompressionMode.Compress, true))
                {
                    gz.Write(raw, 0, raw.Length);
                }
                byte[] compressed = gzMs.ToArray();
                if (compressed.Length > 0 && compressed.Length < raw.Length)
                {
                    usedGzip = true;
                    return compressed;
                }
            }
            return null;
        }

        public class CityOption
        {
            public string Name;
            public string Display;
            public string Lat;
            public string Lon;
            public override string ToString() { return Display ?? Name ?? ""; }
        }

        public static void ForceWeatherRefresh()
        {
            lock (GeoLock)
            {
                GeoLoaded = false;
            }
            WeatherDirty = true;
            Program.TouchClient();
        }

        public static List<CityOption> SearchCities(string query)
        {
            List<CityOption> list = new List<CityOption>();
            if (string.IsNullOrEmpty(query) || query.Trim().Length < 2) return list;
            try
            {
                string url = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(query.Trim()) + "&count=6&language=es&format=json";
                string json = FetchUrl(url);
                if (!IsPlausibleJsonObject(json)) return list;

                int arrStart = JsonMini.FindTopLevelKeyValueStart(json, "results");
                if (arrStart < 0 || arrStart >= json.Length || json[arrStart] != '[') return list;
                int arrEnd = JsonMini.FindBalancedEnd(json, arrStart, '[', ']');
                if (arrEnd <= arrStart) return list;

                int pos = arrStart + 1;
                while (pos < arrEnd && list.Count < 6)
                {
                    while (pos < arrEnd && (char.IsWhiteSpace(json[pos]) || json[pos] == ',')) pos++;
                    if (pos >= arrEnd || json[pos] == ']') break;
                    if (json[pos] != '{')
                    {
                        pos++;
                        continue;
                    }
                    int objEnd = JsonMini.FindBalancedEnd(json, pos, '{', '}');
                    if (objEnd < 0 || objEnd > arrEnd) break;
                    string obj = json.Substring(pos, objEnd - pos + 1);
                    pos = objEnd + 1;

                    string name = JsonMini.ExtractString(obj, "name");
                    string admin1 = JsonMini.ExtractString(obj, "admin1");
                    string country = JsonMini.ExtractString(obj, "country");
                    Match mLat = Regex.Match(obj, "\"latitude\"\\s*:\\s*([-0-9.]+)");
                    Match mLon = Regex.Match(obj, "\"longitude\"\\s*:\\s*([-0-9.]+)");
                    if (!string.IsNullOrEmpty(name) && mLat.Success && mLon.Success)
                    {
                        StringBuilder disp = new StringBuilder();
                        disp.Append(name);
                        if (!string.IsNullOrEmpty(admin1) && !string.Equals(admin1, name, StringComparison.OrdinalIgnoreCase))
                        {
                            disp.Append(", ").Append(admin1);
                        }
                        if (!string.IsNullOrEmpty(country))
                        {
                            disp.Append(" (").Append(country).Append(")");
                        }
                        CityOption opt = new CityOption();
                        opt.Name = name;
                        opt.Display = disp.ToString();
                        opt.Lat = mLat.Groups[1].Value;
                        opt.Lon = mLon.Groups[1].Value;
                        list.Add(opt);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("WidgetManager.SearchCities", ex);
            }
            return list;
        }

        private static bool IsPlausibleJsonObject(string s)
        {
            return JsonMini.IsPlausibleJsonObject(s);
        }

        private static string FetchUrl(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = "PCMonitor/1.0";
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.AutomaticDecompression = DecompressionMethods.GZip;
                req.Headers["Cache-Control"] = "no-cache";
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream st = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(st, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch { return null; }
        }

        private static void FetchScoreboardsParallel(string[] slugs, string[] data, bool[] liveFlags, bool onlyLive)
        {
            System.Threading.Tasks.ParallelOptions opts = new System.Threading.Tasks.ParallelOptions();
            opts.MaxDegreeOfParallelism = 6;
            System.Threading.Tasks.Parallel.For(0, slugs.Length, opts, delegate(int c)
            {
                if (onlyLive && !liveFlags[c]) return;
                string f = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slugs[c] + "/scoreboard");
                if (IsPlausibleJsonObject(f)) data[c] = f;
                liveFlags[c] = (data[c] != null && data[c].IndexOf("\"state\":\"in\"", StringComparison.OrdinalIgnoreCase) >= 0);
            });
        }

        private static string[] FetchUrlsParallel(IList<string> urls, int maxParallel)
        {
            int count = (urls != null) ? urls.Count : 0;
            string[] results = new string[count];
            if (count == 0) return results;
            if (count == 1)
            {
                results[0] = FetchUrl(urls[0]);
                return results;
            }
            System.Threading.Tasks.ParallelOptions opts = new System.Threading.Tasks.ParallelOptions();
            opts.MaxDegreeOfParallelism = maxParallel > 0 ? maxParallel : 6;
            System.Threading.Tasks.Parallel.For(0, count, opts, delegate(int i)
            {
                results[i] = FetchUrl(urls[i]);
            });
            return results;
        }

        private static bool IsTeamLiveInScoreboard(string json, string teamId)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(teamId)) return false;
            int evKeyIdx = json.IndexOf("\"events\"", StringComparison.Ordinal);
            if (evKeyIdx < 0) return false;
            int arrStart = json.IndexOf('[', evKeyIdx);
            if (arrStart < 0) return false;

            string idPattern = "\"" + teamId + "\"";
            int pos = arrStart + 1;
            int len = json.Length;
            while (pos < len)
            {
                while (pos < len && (json[pos] == ' ' || json[pos] == '\t' || json[pos] == '\r' || json[pos] == '\n' || json[pos] == ',')) pos++;
                if (pos >= len || json[pos] == ']') break;
                if (json[pos] != '{') break;

                int objStart = pos;
                int depth = 0;
                bool inStr = false;
                bool esc = false;
                int objEnd = -1;
                for (int i = objStart; i < len; i++)
                {
                    char ch = json[i];
                    if (inStr)
                    {
                        if (esc) esc = false;
                        else if (ch == '\\') esc = true;
                        else if (ch == '"') inStr = false;
                    }
                    else
                    {
                        if (ch == '"') inStr = true;
                        else if (ch == '{') depth++;
                        else if (ch == '}')
                        {
                            depth--;
                            if (depth == 0) { objEnd = i; break; }
                        }
                    }
                }
                if (objEnd < 0) break;
                string evObj = json.Substring(objStart, objEnd - objStart + 1);
                pos = objEnd + 1;

                if (evObj.IndexOf(idPattern, StringComparison.Ordinal) >= 0 &&
                    Regex.IsMatch(evObj, "\"state\"\\s*:\\s*\"in\"", RegexOptions.IgnoreCase) &&
                    Regex.IsMatch(evObj, "\"id\"\\s*:\\s*\"" + Regex.Escape(teamId) + "\""))
                {
                    return true;
                }
            }
            return false;
        }

        private static void EnsureGeo()
        {
            if (!AppConfig.WeatherAuto)
            {
                lock (GeoLock)
                {
                    City = string.IsNullOrEmpty(AppConfig.WeatherCity) ? "Tucumán" : AppConfig.WeatherCity;
                    Lat = string.IsNullOrEmpty(AppConfig.WeatherLat) ? "-26.816" : AppConfig.WeatherLat;
                    Lon = string.IsNullOrEmpty(AppConfig.WeatherLon) ? "-65.2154" : AppConfig.WeatherLon;
                    GeoLoaded = true;
                }
                return;
            }
            lock (GeoLock)
            {
                if (GeoLoaded) return;
            }
            string geo = FetchUrl("http://ip-api.com/json/?fields=city,lat,lon");
            if (IsPlausibleJsonObject(geo))
            {
                string city = JsonMini.ExtractString(geo, "city");
                Match mla = Regex.Match(geo, "\"lat\"\\s*:\\s*([-0-9.]+)");
                Match mlo = Regex.Match(geo, "\"lon\"\\s*:\\s*([-0-9.]+)");
                lock (GeoLock)
                {
                    if (!string.IsNullOrEmpty(city)) City = city;
                    if (mla.Success) Lat = mla.Groups[1].Value;
                    if (mlo.Success) Lon = mlo.Groups[1].Value;
                    GeoLoaded = true;
                }
            }
        }

        private static List<string> ExtractRecentCalendarDates(string json, int maxPastDates, int maxFutureDates)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(json)) return result;
            try
            {
                Match calMatch = Regex.Match(json, "\"calendar\"\\s*:\\s*\\[([^\\]]+)\\]");
                if (!calMatch.Success) return result;
                MatchCollection dates = Regex.Matches(calMatch.Groups[1].Value, "\"(\\d{4})-(\\d{2})-(\\d{2})T");
                List<string> past = new List<string>();
                List<string> future = new List<string>();
                string todayKey = DateTime.Now.ToString("yyyyMMdd");

                for (int i = 0; i < dates.Count; i++)
                {
                    string d = dates[i].Groups[1].Value + dates[i].Groups[2].Value + dates[i].Groups[3].Value;
                    if (string.CompareOrdinal(d, todayKey) < 0)
                    {
                        if (!past.Contains(d)) past.Add(d);
                    }
                    else
                    {
                        if (!future.Contains(d)) future.Add(d);
                    }
                }

                // Take most recent past dates
                int pStart = Math.Max(0, past.Count - maxPastDates);
                for (int i = pStart; i < past.Count; i++) result.Add(past[i]);

                // Take soonest future dates
                int fEnd = Math.Min(future.Count, maxFutureDates);
                for (int i = 0; i < fEnd; i++) result.Add(future[i]);
            }
            catch { }
            return result;
        }

        public static void RunLoop()
        {
            string lastWeather = "null";

            // 1) ARG + CONMEBOL + all Argentine domestic cups & friendlies involving Primera División clubs
            string[] argSlugs = new string[] {
                "arg.1", "arg.copa", "arg.trofeo_de_la_campeones", "arg.supercopa", "arg.supercopa.internacional",
                "arg.copa_lpf", "conmebol.libertadores", "conmebol.sudamericana", "conmebol.recopa", "fifa.cwc"
            };
            string[] argTags  = new string[] {
                "LPF", "COPA ARG.", "TROFEO CAMP.", "SUPERCOPA", "SUPERCOPA INT.",
                "COPA LPF", "LIBERTADORES", "SUDAMERICANA", "RECOPA", "MUNDIAL CL."
            };
            string[] argData  = new string[argSlugs.Length];
            for (int i = 0; i < argData.Length; i++) argData[i] = "null";
            List<string> argHistory = new List<string>();

            // Dynamic ARG.* cup discovery & Primera División roster (refreshed every 6h)
            List<string> arg1TeamIds = new List<string>();
            List<string> dynamicArgSlugs = new List<string>();
            List<string> dynamicArgTags = new List<string>();
            List<string> dynamicArgData = new List<string>();
            DateTime lastArgMetaUtc = DateTime.MinValue;

            // Club friendlies + today/tomorrow all/scoreboard catch-all (filtered to Primera División clubs)
            string clubFriendlyData = "null";
            List<string> clubFriendlyHistory = new List<string>();
            string allTodayData = "null";
            string allTomorrowData = "null";
            bool clubFriendlyLive = false;

            // 2) BOCA JUNIORS + SAN MARTÍN DE TUCUMÁN extra schedules (team 5 & team 17814) + dynamic favorites
            string bocaLpfSchedule = "null";
            string bocaAllFixtures = "null";
            string smtArg2Schedule = "null";
            string smtAllFixtures = "null";
            string arg2Board = "null";
            Dictionary<string, List<string>> extraFavByTeam = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            List<string> extraFavSchedules = new List<string>();
            string lastFavScheduleSig = null;
            DateTime lastFavScheduleUtc = DateTime.MinValue;
            DateTime lastFavScheduleAttemptUtc = DateTime.MinValue;

            // 3) SELECCIONES (World Cup, Copa America, Qualifiers, Euro, Nations, Friendlies)
            string[] selSlugs = new string[] { "fifa.world", "conmebol.america", "fifa.worldq.conmebol", "fifa.worldq.uefa", "uefa.nations", "uefa.euro", "fifa.friendly" };
            string[] selTags  = new string[] { "MUNDIAL", "COPA AMÉRICA", "ELIM. SUD.", "ELIM. UEFA", "NATIONS", "EUROCOPA", "AMISTOSO" };
            string[] selData  = new string[] { "null", "null", "null", "null", "null", "null", "null" };
            List<string> selHistory = new List<string>();

            // 4) EUROPA (Champions, Europa League, Top 4 Leagues)
            string[] eurSlugs = new string[] { "uefa.champions", "uefa.europa", "eng.1", "esp.1", "ita.1", "ger.1" };
            string[] eurTags  = new string[] { "CHAMPIONS", "EUROPA LG", "PREMIER", "LALIGA", "SERIE A", "BUNDESLIGA" };
            string[] eurData  = new string[] { "null", "null", "null", "null", "null", "null" };
            List<string> eurHistory = new List<string>();

            // 5) OTROS (Option A curated external leagues & cups: Brasileirao, FA Cup, Copa del Rey, Coppa Italia, MLS, Portugal, Saudi)
            string[] otrosSlugs = new string[] { "bra.1", "eng.fa", "esp.copa_del_rey", "ita.coppa_italia", "usa.1", "por.1", "ksa.1" };
            string[] otrosTags  = new string[] { "BRASILEIRÃO", "FA CUP", "COPA REY", "COPPA ITA", "MLS", "PORTUGAL", "SAUDÍ" };
            string[] otrosData  = new string[] { "null", "null", "null", "null", "null", "null", "null" };
            List<string> otrosHistory = new List<string>();

            ServicePointManager.DefaultConnectionLimit = 16;

            bool[] argLive = new bool[argSlugs.Length];
            bool arg2Live = false;
            bool[] selLive = new bool[selSlugs.Length];
            bool[] eurLive = new bool[eurSlugs.Length];
            bool[] otrosLive = new bool[otrosSlugs.Length];

            DateTime lastWeatherUtc = DateTime.MinValue;
            DateTime lastHistoryUtc = DateTime.MinValue;
            DateTime lastHistoryAttemptUtc = DateTime.MinValue;
            DateTime lastArg1AttemptUtc = DateTime.MinValue;
            DateTime lastFullSweepUtc = DateTime.MinValue;

            while (Program.Running)
            {
                bool hasReady;
                lock (LockObj) { hasReady = HasReady; }
                bool forceWeatherNow = WeatherDirty;
                if (forceWeatherNow) WeatherDirty = false;
                if (hasReady && !forceWeatherNow && !Program.IsClientActive(120))
                {
                    Program.WaitIdleOrWake(5000);
                    continue;
                }

                bool hasLiveMatch = false;
                try
                {
                    EnsureGeo();
                    string curCity, curLat, curLon;
                    lock (GeoLock)
                    {
                        curCity = City;
                        curLat = Lat;
                        curLon = Lon;
                    }

                    bool doFullSweep = (lastFullSweepUtc == DateTime.MinValue || (DateTime.UtcNow - lastFullSweepUtc).TotalSeconds >= 90);
                    bool onlyLive = !doFullSweep;

                    // Refresh weather every 10 minutes or when forced by user customization
                    if (forceWeatherNow || (DateTime.UtcNow - lastWeatherUtc).TotalSeconds >= 600 || lastWeather == "null")
                    {
                        string wUrl = "https://api.open-meteo.com/v1/forecast?latitude=" + curLat +
                                      "&longitude=" + curLon +
                                      "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day" +
                                      "&hourly=temperature_2m,precipitation_probability,weather_code,is_day" +
                                      "&daily=weather_code,temperature_2m_max,temperature_2m_min,apparent_temperature_max,apparent_temperature_min,precipitation_probability_max,precipitation_sum,wind_speed_10m_max,uv_index_max,sunrise,sunset&timezone=auto&forecast_days=7";
                        string w = FetchUrl(wUrl);
                        if (IsPlausibleJsonObject(w))
                        {
                            lastWeather = w;
                            lastWeatherUtc = DateTime.UtcNow;
                        }
                    }

                    bool skipMatchesForWeatherOnly = (forceWeatherNow && hasReady);
                    if (!skipMatchesForWeatherOnly)
                    {
                        // Fetch current scoreboards in parallel (all leagues every 90s, LIVE-only leagues every 5s)
                        FetchScoreboardsParallel(argSlugs, argData, argLive, onlyLive);

                        // Fetch live Primera Nacional scoreboard (filtered for San Martin de Tucuman id=17814)
                        if (!onlyLive || arg2Live)
                        {
                            string fArg2 = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/arg.2/scoreboard");
                            if (IsPlausibleJsonObject(fArg2)) arg2Board = fArg2;
                            arg2Live = IsTeamLiveInScoreboard(arg2Board, "17814");
                        }

                        // Refresh Primera División team IDs & dynamic arg.* cup slugs every 6 hours (with 60s retry backoff)
                        if ((DateTime.UtcNow - lastArgMetaUtc).TotalSeconds >= 21600 || (arg1TeamIds.Count == 0 && (DateTime.UtcNow - lastArg1AttemptUtc).TotalSeconds >= 60))
                        {
                            lastArg1AttemptUtc = DateTime.UtcNow;
                            string tJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/arg.1/teams?limit=50");
                            if (IsPlausibleJsonObject(tJson))
                            {
                                List<string> newTeamIds = new List<string>();
                                MatchCollection tMatches = Regex.Matches(tJson, "\"team\"\\s*:\\s*\\{[^{}]*\"id\"\\s*:\\s*\"(\\d+)\"");
                                for (int i = 0; i < tMatches.Count; i++)
                                {
                                    string tid = tMatches[i].Groups[1].Value;
                                    if (!newTeamIds.Contains(tid)) newTeamIds.Add(tid);
                                }
                                if (newTeamIds.Count > 0) arg1TeamIds = newTeamIds;
                            }

                            string lJson = FetchUrl("https://sports.core.api.espn.com/v2/sports/soccer/leagues?limit=300");
                            if (IsPlausibleJsonObject(lJson))
                            {
                                HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                for (int i = 0; i < argSlugs.Length; i++) known.Add(argSlugs[i]);
                                known.Add("arg.2");
                                known.Add("arg.3");
                                known.Add("arg.4");
                                known.Add("arg.5");
                                known.Add("arg.copa_de_la_superliga");

                                List<string> dynS = new List<string>();
                                List<string> dynT = new List<string>();
                                MatchCollection lMatches = Regex.Matches(lJson, "/leagues/(arg\\.[a-z0-9._-]+)");
                                for (int i = 0; i < lMatches.Count; i++)
                                {
                                    string slug = lMatches[i].Groups[1].Value.ToLowerInvariant();
                                    if (known.Contains(slug) || dynS.Contains(slug)) continue;
                                    if (slug.StartsWith("arg.w.", StringComparison.OrdinalIgnoreCase)) continue;
                                    string pretty = slug.Substring(4).Replace('.', ' ').Replace('_', ' ').ToUpperInvariant();
                                    if (pretty.Length > 14) pretty = pretty.Substring(0, 14).Trim();
                                    dynS.Add(slug);
                                    dynT.Add(pretty);
                                }
                                dynamicArgSlugs = dynS;
                                dynamicArgTags = dynT;
                                dynamicArgData = new List<string>();
                                for (int i = 0; i < dynS.Count; i++) dynamicArgData.Add("null");
                            }
                            lastArgMetaUtc = DateTime.UtcNow;
                        }

                        // Fetch dynamic arg.* cups discovered from ESPN core API
                        if (!onlyLive && dynamicArgSlugs.Count > 0)
                        {
                            List<string> dynUrls = new List<string>(dynamicArgSlugs.Count);
                            for (int i = 0; i < dynamicArgSlugs.Count; i++)
                            {
                                dynUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + dynamicArgSlugs[i] + "/scoreboard");
                            }
                            string[] dynRes = FetchUrlsParallel(dynUrls, 6);
                            for (int i = 0; i < dynRes.Length; i++)
                            {
                                if (IsPlausibleJsonObject(dynRes[i])) dynamicArgData[i] = dynRes[i];
                            }
                        }

                        // Fetch club friendlies scoreboard (filtered client-side by arg1TeamIds)
                        if (!onlyLive || clubFriendlyLive)
                        {
                            string cf = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/club.friendly/scoreboard");
                            if (IsPlausibleJsonObject(cf)) clubFriendlyData = cf;
                            clubFriendlyLive = (clubFriendlyData.IndexOf("\"state\":\"in\"", StringComparison.OrdinalIgnoreCase) >= 0);
                        }

                        // Fetch today + tomorrow all/scoreboard catch-all on full sweeps
                        if (doFullSweep)
                        {
                            DateTime todayDt = DateTime.Now;
                            string[] allUrls = new string[]
                            {
                                "https://site.api.espn.com/apis/site/v2/sports/soccer/all/scoreboard?dates=" + todayDt.ToString("yyyyMMdd"),
                                "https://site.api.espn.com/apis/site/v2/sports/soccer/all/scoreboard?dates=" + todayDt.AddDays(1).ToString("yyyyMMdd")
                            };
                            string[] allRes = FetchUrlsParallel(allUrls, 2);
                            if (IsPlausibleJsonObject(allRes[0])) allTodayData = allRes[0];
                            if (IsPlausibleJsonObject(allRes[1])) allTomorrowData = allRes[1];
                        }

                        FetchScoreboardsParallel(selSlugs, selData, selLive, onlyLive);
                        FetchScoreboardsParallel(eurSlugs, eurData, eurLive, onlyLive);
                        FetchScoreboardsParallel(otrosSlugs, otrosData, otrosLive, onlyLive);

                        if (doFullSweep) lastFullSweepUtc = DateTime.UtcNow;
                    }

                    if (arg2Live) hasLiveMatch = true;
                    for (int c = 0; c < argLive.Length; c++) if (argLive[c]) hasLiveMatch = true;
                    for (int c = 0; c < selLive.Length; c++) if (selLive[c]) hasLiveMatch = true;
                    for (int c = 0; c < eurLive.Length; c++) if (eurLive[c]) hasLiveMatch = true;
                    for (int c = 0; c < otrosLive.Length; c++) if (otrosLive[c]) hasLiveMatch = true;

                    // Refresh dedicated schedules for extra favorite teams (e.g., Inter Miami, River, Real Madrid, etc.)
                    string[] favTeamsNow = AppConfig.GetFavoriteTeamsList();
                    string curFavSig = string.Join("|", favTeamsNow).ToLowerInvariant();
                    bool favChanged = (curFavSig != lastFavScheduleSig);
                    bool favRetryOk = (lastFavScheduleAttemptUtc == DateTime.MinValue || (DateTime.UtcNow - lastFavScheduleAttemptUtc).TotalSeconds >= 60);
                    if ((favChanged && favRetryOk) || (!skipMatchesForWeatherOnly && (DateTime.UtcNow - lastFavScheduleUtc).TotalSeconds >= 900))
                    {
                        lastFavScheduleAttemptUtc = DateTime.UtcNow;
                        List<FavScheduleSpec> favSpecs = ResolveExtraFavTeamSchedules(favTeamsNow);
                        if (favSpecs.Count == 0)
                        {
                            extraFavByTeam.Clear();
                            extraFavSchedules = new List<string>();
                            lastFavScheduleSig = curFavSig;
                            lastFavScheduleUtc = DateTime.UtcNow;
                        }
                        else
                        {
                            HashSet<string> activeIds = new HashSet<string>(StringComparer.Ordinal);
                            List<string> favUrls = new List<string>();
                            List<string> favUrlTeamIds = new List<string>();
                            for (int f = 0; f < favSpecs.Count; f++)
                            {
                                FavScheduleSpec spec = favSpecs[f];
                                activeIds.Add(spec.TeamId);
                                favUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/" + spec.TeamId + "/schedule?fixture=true");
                                favUrlTeamIds.Add(spec.TeamId);
                                if (!string.IsNullOrEmpty(spec.LeagueSlug) && spec.LeagueSlug != "all")
                                {
                                    favUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + spec.LeagueSlug + "/teams/" + spec.TeamId + "/schedule");
                                    favUrlTeamIds.Add(spec.TeamId);
                                }
                            }

                            List<string> staleIds = new List<string>();
                            foreach (string existingId in extraFavByTeam.Keys)
                            {
                                if (!activeIds.Contains(existingId)) staleIds.Add(existingId);
                            }
                            for (int s = 0; s < staleIds.Count; s++) extraFavByTeam.Remove(staleIds[s]);

                            string[] favRes = FetchUrlsParallel(favUrls, 6);
                            Dictionary<string, List<string>> fetchedByTeam = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                            for (int i = 0; i < favRes.Length; i++)
                            {
                                if (IsPlausibleJsonObject(favRes[i]))
                                {
                                    string tid = favUrlTeamIds[i];
                                    List<string> bucket;
                                    if (!fetchedByTeam.TryGetValue(tid, out bucket))
                                    {
                                        bucket = new List<string>();
                                        fetchedByTeam[tid] = bucket;
                                    }
                                    bucket.Add("{\"tag\":\"FAV\",\"data\":" + favRes[i] + "}");
                                }
                            }
                            foreach (KeyValuePair<string, List<string>> kv in fetchedByTeam)
                            {
                                extraFavByTeam[kv.Key] = kv.Value;
                            }

                            List<string> rebuilt = new List<string>();
                            bool allPresent = true;
                            for (int f = 0; f < favSpecs.Count; f++)
                            {
                                List<string> teamEntries;
                                if (extraFavByTeam.TryGetValue(favSpecs[f].TeamId, out teamEntries))
                                {
                                    rebuilt.AddRange(teamEntries);
                                }
                                else
                                {
                                    allPresent = false;
                                }
                            }
                            extraFavSchedules = rebuilt;
                            if (allPresent)
                            {
                                lastFavScheduleSig = curFavSig;
                                lastFavScheduleUtc = DateTime.UtcNow;
                            }
                        }
                    }

                    // Fetch deeper history & Boca / San Martin (T) full schedules every 15 minutes (with 60s retry backoff)
                    if ((DateTime.UtcNow - lastHistoryUtc).TotalSeconds >= 900 || (argHistory.Count == 0 && (DateTime.UtcNow - lastHistoryAttemptUtc).TotalSeconds >= 60))
                    {
                        lastHistoryAttemptUtc = DateTime.UtcNow;
                        string[] coreSchedUrls = new string[]
                        {
                            "https://site.api.espn.com/apis/site/v2/sports/soccer/arg.1/teams/5/schedule",
                            "https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/5/schedule?fixture=true",
                            "https://site.api.espn.com/apis/site/v2/sports/soccer/arg.2/teams/17814/schedule",
                            "https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/17814/schedule?fixture=true"
                        };
                        string[] coreSchedRes = FetchUrlsParallel(coreSchedUrls, 4);
                        if (IsPlausibleJsonObject(coreSchedRes[0])) bocaLpfSchedule = coreSchedRes[0];
                        if (IsPlausibleJsonObject(coreSchedRes[1])) bocaAllFixtures = coreSchedRes[1];
                        if (IsPlausibleJsonObject(coreSchedRes[2])) smtArg2Schedule = coreSchedRes[2];
                        if (IsPlausibleJsonObject(coreSchedRes[3])) smtAllFixtures = coreSchedRes[3];

                        List<string> histUrls = new List<string>();
                        List<string> histBuckets = new List<string>();
                        List<string> histTags = new List<string>();
                        List<bool> histArg1Only = new List<bool>();
                        List<bool> histRequireEvents = new List<bool>();

                        int[] pastCounts   = new int[] { 6, 2, 1, 1, 1, 1, 2, 2, 1, 1 };
                        int[] futureCounts = new int[] { 4, 3, 2, 2, 2, 2, 2, 2, 3, 2 };
                        for (int c = 0; c < argSlugs.Length; c++)
                        {
                            if (argData[c] == "null") continue;
                            List<string> cDates = ExtractRecentCalendarDates(argData[c], pastCounts[c], futureCounts[c]);
                            bool onlyArg1 = (argSlugs[c] == "fifa.cwc");
                            for (int d = 0; d < cDates.Count; d++)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + argSlugs[c] + "/scoreboard?dates=" + cDates[d]);
                                histBuckets.Add("arg");
                                histTags.Add(argTags[c]);
                                histArg1Only.Add(onlyArg1);
                                histRequireEvents.Add(false);
                            }
                        }

                        if (clubFriendlyData != "null")
                        {
                            List<string> cfDates = ExtractRecentCalendarDates(clubFriendlyData, 2, 4);
                            for (int d = 0; d < cfDates.Count; d++)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/club.friendly/scoreboard?dates=" + cfDates[d]);
                                histBuckets.Add("cf");
                                histTags.Add("AMISTOSO");
                                histArg1Only.Add(true);
                                histRequireEvents.Add(true);
                            }
                        }

                        if (selData[6] != "null") // fifa.friendly calendar backfill
                        {
                            List<string> fDates = ExtractRecentCalendarDates(selData[6], 3, 5);
                            for (int d = 0; d < fDates.Count; d++)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/fifa.friendly/scoreboard?dates=" + fDates[d]);
                                histBuckets.Add("sel");
                                histTags.Add("AMISTOSO");
                                histArg1Only.Add(false);
                                histRequireEvents.Add(false);
                            }
                        }

                        for (int c = 2; c < eurSlugs.Length; c++)
                        {
                            if (eurData[c] == "null") continue;
                            List<string> eDates = ExtractRecentCalendarDates(eurData[c], 0, 3);
                            for (int d = 0; d < eDates.Count; d++)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + eurSlugs[c] + "/scoreboard?dates=" + eDates[d]);
                                histBuckets.Add("eur");
                                histTags.Add(eurTags[c]);
                                histArg1Only.Add(false);
                                histRequireEvents.Add(false);
                            }
                        }
                        DateTime nowLocal = DateTime.Now;
                        for (int offset = 0; offset <= 14; offset++)
                        {
                            DateTime dt = nowLocal.AddDays(offset);
                            if (dt.DayOfWeek == DayOfWeek.Tuesday || dt.DayOfWeek == DayOfWeek.Wednesday)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/uefa.champions/scoreboard?dates=" + dt.ToString("yyyyMMdd"));
                                histBuckets.Add("eur");
                                histTags.Add("CHAMPIONS");
                                histArg1Only.Add(false);
                                histRequireEvents.Add(true);
                            }
                            if (dt.DayOfWeek == DayOfWeek.Thursday)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/uefa.europa/scoreboard?dates=" + dt.ToString("yyyyMMdd"));
                                histBuckets.Add("eur");
                                histTags.Add("EUROPA LG");
                                histArg1Only.Add(false);
                                histRequireEvents.Add(true);
                            }
                        }

                        for (int c = 0; c < otrosSlugs.Length; c++)
                        {
                            if (otrosData[c] == "null") continue;
                            List<string> oDates = ExtractRecentCalendarDates(otrosData[c], 0, 5);
                            for (int d = 0; d < oDates.Count; d++)
                            {
                                histUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + otrosSlugs[c] + "/scoreboard?dates=" + oDates[d]);
                                histBuckets.Add("otros");
                                histTags.Add(otrosTags[c]);
                                histArg1Only.Add(false);
                                histRequireEvents.Add(true);
                            }
                        }

                        string[] histResults = FetchUrlsParallel(histUrls, 6);
                        List<string> newArgHist = new List<string>();
                        List<string> newCfHist = new List<string>();
                        List<string> newSelHist = new List<string>();
                        List<string> newEurHist = new List<string>();
                        List<string> newOtrosHist = new List<string>();

                        for (int i = 0; i < histResults.Length; i++)
                        {
                            string hJson = histResults[i];
                            if (!IsPlausibleJsonObject(hJson)) continue;
                            if (histRequireEvents[i] && hJson.IndexOf("\"events\":[{", StringComparison.Ordinal) < 0) continue;

                            string bucket = histBuckets[i];
                            string entry = "{\"tag\":\"" + histTags[i] + "\"" + (histArg1Only[i] ? ",\"arg1Only\":true" : "") + ",\"data\":" + hJson + "}";
                            if (bucket == "arg") newArgHist.Add(entry);
                            else if (bucket == "cf") newCfHist.Add(entry);
                            else if (bucket == "sel") newSelHist.Add(entry);
                            else if (bucket == "eur") newEurHist.Add(entry);
                            else if (bucket == "otros") newOtrosHist.Add(entry);
                        }

                        if (newArgHist.Count > 0) argHistory = newArgHist;
                        if (newCfHist.Count > 0) clubFriendlyHistory = newCfHist;
                        if (newSelHist.Count > 0) selHistory = newSelHist;
                        if (newEurHist.Count > 0) eurHistory = newEurHist;
                        if (newOtrosHist.Count > 0) otrosHistory = newOtrosHist;

                        lastHistoryUtc = DateTime.UtcNow;
                    }

                    long tsMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ready\":true,");
                    sb.Append("\"updatedAt\":").Append(tsMs).Append(",");
                    sb.Append("\"hasLive\":").Append(hasLiveMatch ? "true" : "false").Append(",");
                    sb.Append("\"city\":\"").Append(Program.Esc(curCity)).Append("\",");
                    sb.Append("\"arg1TeamIds\":[");
                    for (int t = 0; t < arg1TeamIds.Count; t++)
                    {
                        if (t > 0) sb.Append(",");
                        sb.Append("\"").Append(Program.Esc(arg1TeamIds[t])).Append("\"");
                    }
                    sb.Append("],");
                    sb.Append("\"weather\":").Append(lastWeather).Append(",");

                    // Grouped football lists
                    sb.Append("\"futbolLists\":{");

                    sb.Append("\"arg\":[");
                    for (int c = 0; c < argSlugs.Length; c++)
                    {
                        if (c > 0) sb.Append(",");
                        bool onlyArg1 = (argSlugs[c] == "fifa.cwc");
                        sb.Append("{\"tag\":\"").Append(argTags[c]).Append("\"").Append(onlyArg1 ? ",\"arg1Only\":true" : "").Append(",\"data\":").Append(argData[c]).Append("}");
                    }
                    for (int d = 0; d < dynamicArgSlugs.Count && d < dynamicArgData.Count; d++)
                    {
                        sb.Append(",{\"tag\":\"").Append(Program.Esc(dynamicArgTags[d])).Append("\",\"data\":").Append(dynamicArgData[d]).Append("}");
                    }
                    sb.Append(",{\"tag\":\"AMISTOSO\",\"arg1Only\":true,\"data\":").Append(clubFriendlyData).Append("}");
                    for (int ch = 0; ch < clubFriendlyHistory.Count; ch++) sb.Append(",").Append(clubFriendlyHistory[ch]);
                    sb.Append(",{\"tag\":\"AUTO\",\"arg1Only\":true,\"data\":").Append(allTodayData).Append("}");
                    sb.Append(",{\"tag\":\"AUTO\",\"arg1Only\":true,\"data\":").Append(allTomorrowData).Append("}");
                    for (int h = 0; h < argHistory.Count; h++) sb.Append(",").Append(argHistory[h]);
                    sb.Append("],");

                    sb.Append("\"boca\":[");
                    sb.Append("{\"tag\":\"BOCA\",\"data\":").Append(bocaAllFixtures).Append("},");
                    sb.Append("{\"tag\":\"LPF\",\"data\":").Append(bocaLpfSchedule).Append("},");
                    sb.Append("{\"tag\":\"PRIMERA NAC.\",\"data\":").Append(arg2Board).Append("},");
                    sb.Append("{\"tag\":\"SAN MARTÍN\",\"data\":").Append(smtAllFixtures).Append("},");
                    sb.Append("{\"tag\":\"PRIMERA NAC.\",\"data\":").Append(smtArg2Schedule).Append("}");
                    for (int ef = 0; ef < extraFavSchedules.Count; ef++) sb.Append(",").Append(extraFavSchedules[ef]);
                    sb.Append("],");

                    sb.Append("\"selecciones\":[");
                    for (int c = 0; c < selSlugs.Length; c++)
                    {
                        if (c > 0) sb.Append(",");
                        sb.Append("{\"tag\":\"").Append(selTags[c]).Append("\",\"data\":").Append(selData[c]).Append("}");
                    }
                    for (int h = 0; h < selHistory.Count; h++) sb.Append(",").Append(selHistory[h]);
                    sb.Append("],");

                    sb.Append("\"europa\":[");
                    for (int c = 0; c < eurSlugs.Length; c++)
                    {
                        if (c > 0) sb.Append(",");
                        sb.Append("{\"tag\":\"").Append(eurTags[c]).Append("\",\"data\":").Append(eurData[c]).Append("}");
                    }
                    for (int h = 0; h < eurHistory.Count; h++) sb.Append(",").Append(eurHistory[h]);
                    sb.Append("],");

                    sb.Append("\"otros\":[");
                    for (int c = 0; c < otrosSlugs.Length; c++)
                    {
                        if (c > 0) sb.Append(",");
                        sb.Append("{\"tag\":\"").Append(otrosTags[c]).Append("\",\"data\":").Append(otrosData[c]).Append("}");
                    }
                    for (int h = 0; h < otrosHistory.Count; h++) sb.Append(",").Append(otrosHistory[h]);
                    sb.Append("]");

                    sb.Append("}}");

                    string freshJson = sb.ToString();
                    byte[] freshBytes = Encoding.UTF8.GetBytes(freshJson);
                    bool freshGzUsed;
                    byte[] freshGzip = GzipIfSmaller(freshBytes, out freshGzUsed);
                    lock (LockObj)
                    {
                        HasReady = true;
                        CachedJsonBytes = freshBytes;
                        CachedJsonGzipBytes = freshGzip;
                        CachedJsonGzipUsed = freshGzUsed;
                    }
                }
                catch { }

                // Refresh every 5s (LIVE-only leagues) when a match is LIVE, otherwise full sweep every 90s
                int waitSec = hasLiveMatch ? 5 : 90;
                for (int i = 0; i < waitSec && Program.Running; i++)
                {
                    if (WeatherDirty) break;
                    if (!Program.IsClientActive(120)) break;
                    Thread.Sleep(1000);
                }
            }
        }

        public static byte[] GetCachedWidgetsBytes(bool acceptGzip, out bool usedGzip)
        {
            if (DemoSimulator.Enabled)
            {
                byte[] demoBytes = Encoding.UTF8.GetBytes(DemoSimulator.BuildWidgetsJson());
                if (acceptGzip)
                {
                    byte[] demoGz = GzipIfSmaller(demoBytes, out usedGzip);
                    if (usedGzip && demoGz != null) return demoGz;
                }
                usedGzip = false;
                return demoBytes;
            }
            lock (LockObj)
            {
                usedGzip = (acceptGzip && CachedJsonGzipUsed && CachedJsonGzipBytes != null);
                return usedGzip ? CachedJsonGzipBytes : CachedJsonBytes;
            }
        }

        private class LeagueCacheEntry
        {
            public string Json;
            public DateTime FetchedUtc;
        }

        private static readonly object LeagueLock = new object();
        private static readonly Dictionary<string, object> LeagueSlugLocks = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, LeagueCacheEntry> LeagueCache = new Dictionary<string, LeagueCacheEntry>(StringComparer.OrdinalIgnoreCase);

        private static object GetLeagueSlugLock(string slug)
        {
            lock (LeagueLock)
            {
                object slugLock;
                if (!LeagueSlugLocks.TryGetValue(slug, out slugLock))
                {
                    slugLock = new object();
                    LeagueSlugLocks[slug] = slugLock;
                }
                return slugLock;
            }
        }

        private static readonly HashSet<string> AllowedLeagueSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "arg.1", "arg.copa", "conmebol.libertadores", "conmebol.sudamericana", "bra.1",
            "fifa.world", "conmebol.america", "uefa.euro", "global.finalissima", "fifa.worldq.conmebol",
            "uefa.champions", "uefa.europa", "eng.1", "esp.1", "ita.1", "ger.1"
        };

        private static bool IsAllowedLeagueSlug(string slug)
        {
            return !string.IsNullOrEmpty(slug) && AllowedLeagueSlugs.Contains(slug);
        }

        private static string ExtractSeasonYear(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            Match m = Regex.Match(json, "\"season\"\\s*:\\s*\\{[^}]*\"year\"\\s*:\\s*(\\d{4})");
            return m.Success ? m.Groups[1].Value : "";
        }

        public static string GetLeagueDetailJson(string slug)
        {
            if (!IsAllowedLeagueSlug(slug))
            {
                return "{\"ok\":false,\"error\":\"Torneo no soportado\"}";
            }

            lock (LeagueLock)
            {
                LeagueCacheEntry existing;
                if (LeagueCache.TryGetValue(slug, out existing))
                {
                    if ((DateTime.UtcNow - existing.FetchedUtc).TotalSeconds < 600 && !string.IsNullOrEmpty(existing.Json))
                    {
                        return existing.Json;
                    }
                }
            }

            lock (GetLeagueSlugLock(slug))
            {
                lock (LeagueLock)
                {
                    LeagueCacheEntry existing;
                    if (LeagueCache.TryGetValue(slug, out existing))
                    {
                        if ((DateTime.UtcNow - existing.FetchedUtc).TotalSeconds < 600 && !string.IsNullOrEmpty(existing.Json))
                        {
                            return existing.Json;
                        }
                    }
                }

                bool isArg1 = string.Equals(slug, "arg.1", StringComparison.OrdinalIgnoreCase);
                List<string> initUrls = new List<string>(4);
                initUrls.Add("https://site.api.espn.com/apis/v2/sports/soccer/" + slug + "/standings");
                initUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/statistics");
                initUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard");
                if (isArg1)
                {
                    initUrls.Add("https://site.api.espn.com/apis/v2/sports/soccer/arg.1/standings?seasontype=1");
                }
                string[] initRes = FetchUrlsParallel(initUrls, 4);

                string standings = IsPlausibleJsonObject(initRes[0]) ? initRes[0] : "null";
                string statistics = IsPlausibleJsonObject(initRes[1]) ? initRes[1] : "null";
                string mainBoard = IsPlausibleJsonObject(initRes[2]) ? initRes[2] : "null";
                string standingsApertura = (isArg1 && initRes.Length > 3 && IsPlausibleJsonObject(initRes[3])) ? initRes[3] : "null";

                List<string> extraBoards = new List<string>();
                bool isFullCupYear = string.Equals(slug, "arg.copa", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(slug, "conmebol.libertadores", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(slug, "conmebol.sudamericana", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(slug, "fifa.world", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(slug, "conmebol.america", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(slug, "uefa.euro", StringComparison.OrdinalIgnoreCase);

                if (isFullCupYear && mainBoard != "null")
                {
                    string sYear = ExtractSeasonYear(mainBoard);
                    if (!string.IsNullOrEmpty(sYear))
                    {
                        string yJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard?dates=" + sYear + "&limit=250");
                        if (IsPlausibleJsonObject(yJson) && yJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                        {
                            extraBoards.Add(yJson);
                        }
                    }
                }

                if (extraBoards.Count == 0 && mainBoard != "null")
                {
                    int pastDays = isArg1 ? 9 : 2;
                    int futureDays = isArg1 ? 4 : 3;
                    List<string> cDates = ExtractRecentCalendarDates(mainBoard, pastDays, futureDays);
                    if (cDates.Count > 0)
                    {
                        List<string> dateUrls = new List<string>(cDates.Count);
                        for (int d = 0; d < cDates.Count; d++)
                        {
                            dateUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard?dates=" + cDates[d]);
                        }
                        string[] dateRes = FetchUrlsParallel(dateUrls, 6);
                        for (int d = 0; d < dateRes.Length; d++)
                        {
                            if (IsPlausibleJsonObject(dateRes[d]) && dateRes[d].IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                            {
                                extraBoards.Add(dateRes[d]);
                            }
                        }
                    }
                }

                if (extraBoards.Count == 0 && (string.Equals(slug, "uefa.champions", StringComparison.OrdinalIgnoreCase) || string.Equals(slug, "uefa.europa", StringComparison.OrdinalIgnoreCase)))
                {
                    DateTime nowLocal = DateTime.Now;
                    bool isUcl = string.Equals(slug, "uefa.champions", StringComparison.OrdinalIgnoreCase);
                    List<string> uefaUrls = new List<string>();
                    for (int offset = 0; offset <= 14; offset++)
                    {
                        DateTime dt = nowLocal.AddDays(offset);
                        bool matchDay = isUcl
                            ? (dt.DayOfWeek == DayOfWeek.Tuesday || dt.DayOfWeek == DayOfWeek.Wednesday)
                            : (dt.DayOfWeek == DayOfWeek.Thursday);
                        if (!matchDay) continue;
                        uefaUrls.Add("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard?dates=" + dt.ToString("yyyyMMdd"));
                    }
                    if (uefaUrls.Count > 0)
                    {
                        string[] uefaRes = FetchUrlsParallel(uefaUrls, 6);
                        for (int i = 0; i < uefaRes.Length; i++)
                        {
                            if (IsPlausibleJsonObject(uefaRes[i]) && uefaRes[i].IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                            {
                                extraBoards.Add(uefaRes[i]);
                            }
                        }
                    }
                }

                StringBuilder sb = new StringBuilder();
                sb.Append("{\"ok\":true,");
                sb.Append("\"slug\":\"").Append(Program.Esc(slug)).Append("\",");
                sb.Append("\"standings\":").Append(standings).Append(",");
                sb.Append("\"standingsApertura\":").Append(standingsApertura).Append(",");
                sb.Append("\"statistics\":").Append(statistics).Append(",");
                sb.Append("\"scoreboards\":[");
                sb.Append(mainBoard);
                for (int i = 0; i < extraBoards.Count; i++)
                {
                    sb.Append(",").Append(extraBoards[i]);
                }
                sb.Append("]}");

                string result = sb.ToString();
                if (standings != "null" || standingsApertura != "null" || statistics != "null" || mainBoard != "null" || extraBoards.Count > 0)
                {
                    lock (LeagueLock)
                    {
                        LeagueCacheEntry entry = new LeagueCacheEntry();
                        entry.Json = result;
                        entry.FetchedUtc = DateTime.UtcNow;
                        LeagueCache[slug] = entry;
                    }
                }
                return result;
            }
        }

        private static readonly object SummaryLock = new object();
        private static readonly Dictionary<string, LeagueCacheEntry> SummaryCache = new Dictionary<string, LeagueCacheEntry>(StringComparer.Ordinal);

        public static string GetMatchSummaryJson(string eventId)
        {
            if (DemoSimulator.Enabled) return DemoSimulator.GetMatchSummaryJson(eventId);
            if (string.IsNullOrEmpty(eventId) || eventId.Length < 4 || eventId.Length > 16)
            {
                return "{\"ok\":false,\"error\":\"ID invalido\"}";
            }
            for (int i = 0; i < eventId.Length; i++)
            {
                if (eventId[i] < '0' || eventId[i] > '9')
                {
                    return "{\"ok\":false,\"error\":\"ID invalido\"}";
                }
            }

            lock (SummaryLock)
            {
                LeagueCacheEntry existing;
                if (SummaryCache.TryGetValue(eventId, out existing))
                {
                    if ((DateTime.UtcNow - existing.FetchedUtc).TotalSeconds < 45 && !string.IsNullOrEmpty(existing.Json))
                    {
                        return existing.Json;
                    }
                }
            }

            string raw = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/all/summary?event=" + eventId);
            if (!IsPlausibleJsonObject(raw))
            {
                return "{\"ok\":false,\"error\":\"Sin datos\"}";
            }

            string wrapped = "{\"ok\":true,\"summary\":" + raw + "}";
            lock (SummaryLock)
            {
                if (SummaryCache.Count > 40) SummaryCache.Clear();
                LeagueCacheEntry entry = new LeagueCacheEntry();
                entry.Json = wrapped;
                entry.FetchedUtc = DateTime.UtcNow;
                SummaryCache[eventId] = entry;
            }
            return wrapped;
        }
    }
}
