using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PCMonitor
{
    static class DemoSimulator
    {
        public static volatile bool Enabled = false;

        private class DemoMatchEvent
        {
            public string TypeText = "";   // "Goal", "Yellow Card", "Red Card", "Substitution"
            public string Minute = "1'";
            public string Player = "";
            public string TeamId = "";
            public bool ScoringPlay = false;
            public bool YellowCard = false;
            public bool RedCard = false;
            public bool Penalty = false;
            public string Text = "";
        }

        private class DemoMatch
        {
            public string Id = "";
            public string Group = "";      // "boca" | "arg" | "selecciones" | "europa" | "otros"
            public string Tag = "";
            public string LeagueName = "";
            public string HomeId = "";
            public string HomeName = "";
            public string HomeShort = "";
            public string HomeColor = "003366";
            public string HomeLogo = "";
            public string AwayId = "";
            public string AwayName = "";
            public string AwayShort = "";
            public string AwayColor = "cc0000";
            public string AwayLogo = "";
            public int HomeScore = 0;
            public int AwayScore = 0;
            public int Minute = 45;
            public string Period = "2";
            public bool IsFinished = false;
            public string Venue = "";
            public string VenueCity = "";
            public int HomeYellow = 1;
            public int AwayYellow = 2;
            public int HomeRed = 0;
            public int AwayRed = 0;
            public int HomePoss = 54;
            public int HomeShots = 12;
            public int AwayShots = 9;
            public int HomeOnTarget = 5;
            public int AwayOnTarget = 4;
            public int HomeCorners = 6;
            public int AwayCorners = 3;
            public int HomeFouls = 11;
            public int AwayFouls = 14;
            public List<DemoMatchEvent> Events = new List<DemoMatchEvent>();
        }

        private class DemoDiscordParticipant
        {
            public string Id = "";
            public string Name = "";
            public string Avatar = "";
            public bool Muted = false;
            public bool Deafened = false;
            public int Volume = 100;
            public bool LocalMute = false;

            public DemoDiscordParticipant(string id, string name, string avatar, bool muted, bool deafened, int volume, bool localMute)
            {
                Id = id;
                Name = name;
                Avatar = avatar;
                Muted = muted;
                Deafened = deafened;
                Volume = volume;
                LocalMute = localMute;
            }
        }

        private static readonly object StateLock = new object();
        private static bool GameActive = true;
        private static DateTime StartedUtc = DateTime.UtcNow;
        private static int EventCounter = 0;
        private static readonly List<DemoMatch> Matches = new List<DemoMatch>();

        private static bool DiscordOpen = true;
        private static bool DiscordInVoice = true;
        private static bool DiscordMuted = false;
        private static bool DiscordDeafened = false;
        private static int DiscordInputVol = 92;
        private static int DiscordOutputVol = 115;
        private static bool DiscordNoise = true;
        private static string DemoActiveChannelId = "900001";
        private static string DemoActiveChannelName = "Squad Noche";
        private static readonly List<DemoDiscordParticipant> DemoParticipants = new List<DemoDiscordParticipant>();

        private static readonly string[] BocaScorers = new string[] { "Edinson Cavani", "Miguel Merentiel", "Kevin Zenón", "Exequiel Zeballos" };
        private static readonly string[] RiverScorers = new string[] { "Miguel Borja", "Facundo Colidio", "Claudio Echeverri" };
        private static readonly string[] DemoCards = new string[] { "Cristian Medina", "Marcos Rojo", "Paulo Díaz", "Enzo Pérez", "Luis Advíncula" };

        static DemoSimulator()
        {
            ResetMatchesLocked();
        }

        private static string TeamLogo(string espnTeamId)
        {
            return "https://a.espncdn.com/i/teamlogos/soccer/500/" + espnTeamId + ".png";
        }

        private static void ResetMatchesLocked()
        {
            Matches.Clear();
            GameActive = true;
            EventCounter = 0;
            StartedUtc = DateTime.UtcNow;

            DiscordOpen = true;
            DiscordInVoice = true;
            DiscordMuted = false;
            DiscordDeafened = false;
            DiscordInputVol = 92;
            DiscordOutputVol = 115;
            DiscordNoise = true;
            DemoActiveChannelId = "900001";
            DemoActiveChannelName = "Squad Noche";
            DemoParticipants.Clear();
            DemoParticipants.Add(new DemoDiscordParticipant("101", "Lucho", "https://cdn.discordapp.com/embed/avatars/0.png", false, false, 100, false));
            DemoParticipants.Add(new DemoDiscordParticipant("102", "Sofi", "https://cdn.discordapp.com/embed/avatars/1.png", false, false, 125, false));
            DemoParticipants.Add(new DemoDiscordParticipant("103", "Martín", "https://cdn.discordapp.com/embed/avatars/2.png", true, false, 80, false));
            DemoParticipants.Add(new DemoDiscordParticipant("104", "Fede", "https://cdn.discordapp.com/embed/avatars/3.png", false, true, 100, true));

            DemoMatch boca = new DemoMatch();
            boca.Id = "99000101";
            boca.Group = "boca";
            boca.Tag = "LPF";
            boca.LeagueName = "Liga Profesional Argentina";
            boca.HomeId = "5";
            boca.HomeName = "Boca Juniors";
            boca.HomeShort = "BOCA";
            boca.HomeColor = "003B7A";
            boca.HomeLogo = TeamLogo("5");
            boca.AwayId = "16";
            boca.AwayName = "River Plate";
            boca.AwayShort = "RIV";
            boca.AwayColor = "D1001F";
            boca.AwayLogo = TeamLogo("16");
            boca.HomeScore = 2;
            boca.AwayScore = 1;
            boca.Minute = 74;
            boca.Period = "2";
            boca.Venue = "La Bombonera";
            boca.VenueCity = "Buenos Aires";
            boca.HomePoss = 56;
            boca.HomeShots = 14;
            boca.AwayShots = 10;
            boca.HomeOnTarget = 7;
            boca.AwayOnTarget = 4;
            boca.HomeCorners = 7;
            boca.AwayCorners = 4;
            boca.HomeYellow = 2;
            boca.AwayYellow = 3;
            boca.AwayRed = 1;
            boca.Events.Add(MakeGoal("18'", "Edinson Cavani", "5", "Gol de cabeza de Cavani tras centro de Blanco."));
            boca.Events.Add(MakeMissedPen("33'", "Miguel Borja", "16", "Penal atajado por Romero a Miguel Borja."));
            boca.Events.Add(MakeGoal("41'", "Miguel Borja", "16", "Empate de Borja definiendo cruzado."));
            boca.Events.Add(MakeYellow("52'", "Marcos Rojo", "5", "Tarjeta amarilla por falta táctica."));
            boca.Events.Add(MakeRed("59'", "Paulo Díaz", "16", "Tarjeta roja directa para Paulo Díaz."));
            boca.Events.Add(MakeGoal("64'", "Miguel Merentiel", "5", "Golazo de Merentiel desde afuera del área."));
            boca.Events.Add(MakeSub("68'", "Kevin Zenón", "5", "Cambio en Boca Juniors."));
            Matches.Add(boca);

            DemoMatch smt = new DemoMatch();
            smt.Id = "99000102";
            smt.Group = "boca";
            smt.Tag = "PRIMERA NAC.";
            smt.LeagueName = "Primera Nacional";
            smt.HomeId = "17814";
            smt.HomeName = "San Martín (T)";
            smt.HomeShort = "SMT";
            smt.HomeColor = "C8102E";
            smt.HomeLogo = TeamLogo("17814");
            smt.AwayId = "10293";
            smt.AwayName = "Belgrano";
            smt.AwayShort = "BEL";
            smt.AwayColor = "0099CC";
            smt.AwayLogo = TeamLogo("10293");
            smt.HomeScore = 1;
            smt.AwayScore = 0;
            smt.Minute = 38;
            smt.Period = "1";
            smt.Venue = "Estadio La Ciudadela";
            smt.VenueCity = "San Miguel de Tucumán";
            smt.HomePoss = 58;
            smt.HomeShots = 8;
            smt.AwayShots = 4;
            smt.HomeOnTarget = 4;
            smt.AwayOnTarget = 1;
            smt.HomeCorners = 5;
            smt.AwayCorners = 2;
            smt.HomeYellow = 1;
            smt.AwayYellow = 1;
            smt.Events.Add(MakeGoal("24'", "Juan Cuevas", "17814", "Gol de San Martín en La Ciudadela."));
            Matches.Add(smt);

            DemoMatch arg = new DemoMatch();
            arg.Id = "99000103";
            arg.Group = "selecciones";
            arg.Tag = "ELIM. SUD.";
            arg.LeagueName = "Eliminatorias CONMEBOL";
            arg.HomeId = "202";
            arg.HomeName = "Argentina";
            arg.HomeShort = "ARG";
            arg.HomeColor = "75AADB";
            arg.HomeLogo = TeamLogo("202");
            arg.AwayId = "205";
            arg.AwayName = "Brasil";
            arg.AwayShort = "BRA";
            arg.AwayColor = "FFDF00";
            arg.AwayLogo = TeamLogo("205");
            arg.HomeScore = 2;
            arg.AwayScore = 0;
            arg.Minute = 86;
            arg.Period = "2";
            arg.Venue = "Estadio Monumental";
            arg.VenueCity = "Buenos Aires";
            arg.HomePoss = 61;
            arg.HomeShots = 16;
            arg.AwayShots = 7;
            arg.HomeOnTarget = 8;
            arg.AwayOnTarget = 2;
            arg.HomeCorners = 6;
            arg.AwayCorners = 3;
            arg.HomeYellow = 2;
            arg.AwayYellow = 4;
            arg.Events.Add(MakeGoal("31'", "Julián Álvarez", "202", "Gol de Julián Álvarez tras asistencia de Messi."));
            arg.Events.Add(MakeGoal("73'", "Lionel Messi", "202", "Tiro libre impecable de Lionel Messi al ángulo."));
            Matches.Add(arg);

            DemoMatch eur = new DemoMatch();
            eur.Id = "99000104";
            eur.Group = "europa";
            eur.Tag = "LALIGA";
            eur.LeagueName = "LaLiga EA Sports";
            eur.HomeId = "86";
            eur.HomeName = "Real Madrid";
            eur.HomeShort = "RMA";
            eur.HomeColor = "FFFFFF";
            eur.HomeLogo = TeamLogo("86");
            eur.AwayId = "83";
            eur.AwayName = "Barcelona";
            eur.AwayShort = "BAR";
            eur.AwayColor = "A50044";
            eur.AwayLogo = TeamLogo("83");
            eur.HomeScore = 1;
            eur.AwayScore = 1;
            eur.Minute = 61;
            eur.Period = "2";
            eur.Venue = "Santiago Bernabéu";
            eur.VenueCity = "Madrid";
            eur.HomePoss = 48;
            eur.HomeShots = 11;
            eur.AwayShots = 13;
            eur.HomeOnTarget = 5;
            eur.AwayOnTarget = 5;
            eur.HomeCorners = 4;
            eur.AwayCorners = 6;
            eur.Events.Add(MakeGoal("14'", "Vinícius Jr.", "86", "Contraataque veloz definido por Vinícius."));
            eur.Events.Add(MakeGoal("49'", "Lamine Yamal", "83", "Remate colocado de Lamine Yamal."));
            Matches.Add(eur);

            DemoMatch otros = new DemoMatch();
            otros.Id = "99000105";
            otros.Group = "otros";
            otros.Tag = "BRASILEIRÃO";
            otros.LeagueName = "Brasileirão Série A";
            otros.HomeId = "819";
            otros.HomeName = "Flamengo";
            otros.HomeShort = "FLA";
            otros.HomeColor = "C4122F";
            otros.HomeLogo = TeamLogo("819");
            otros.AwayId = "2029";
            otros.AwayName = "Palmeiras";
            otros.AwayShort = "PAL";
            otros.AwayColor = "006437";
            otros.AwayLogo = TeamLogo("2029");
            otros.HomeScore = 0;
            otros.AwayScore = 0;
            otros.Minute = 22;
            otros.Period = "1";
            otros.Venue = "Maracanã";
            otros.VenueCity = "Rio de Janeiro";
            otros.HomePoss = 53;
            otros.HomeShots = 5;
            otros.AwayShots = 3;
            otros.HomeOnTarget = 2;
            otros.AwayOnTarget = 1;
            Matches.Add(otros);
        }

        private static DemoMatchEvent MakeGoal(string min, string player, string teamId, string text)
        {
            DemoMatchEvent e = new DemoMatchEvent();
            e.TypeText = "Goal";
            e.Minute = min;
            e.Player = player;
            e.TeamId = teamId;
            e.ScoringPlay = true;
            e.Text = text;
            return e;
        }

        private static DemoMatchEvent MakeYellow(string min, string player, string teamId, string text)
        {
            DemoMatchEvent e = new DemoMatchEvent();
            e.TypeText = "Yellow Card";
            e.Minute = min;
            e.Player = player;
            e.TeamId = teamId;
            e.YellowCard = true;
            e.Text = text;
            return e;
        }

        private static DemoMatchEvent MakeRed(string min, string player, string teamId, string text)
        {
            DemoMatchEvent e = new DemoMatchEvent();
            e.TypeText = "Red Card";
            e.Minute = min;
            e.Player = player;
            e.TeamId = teamId;
            e.RedCard = true;
            e.Text = text;
            return e;
        }

        private static DemoMatchEvent MakeSub(string min, string player, string teamId, string text)
        {
            DemoMatchEvent e = new DemoMatchEvent();
            e.TypeText = "Substitution";
            e.Minute = min;
            e.Player = player;
            e.TeamId = teamId;
            e.Text = text;
            return e;
        }

        private static DemoMatchEvent MakeMissedPen(string min, string player, string teamId, string text)
        {
            DemoMatchEvent e = new DemoMatchEvent();
            e.TypeText = "Missed Penalty";
            e.Minute = min;
            e.Player = player;
            e.TeamId = teamId;
            e.Penalty = true;
            e.Text = text;
            return e;
        }

        public static void SetEnabled(bool on)
        {
            lock (StateLock)
            {
                Enabled = on;
                AppConfig.DemoMode = on;
                if (on)
                {
                    ResetMatchesLocked();
                }
            }
            AppConfig.InvalidateClientConfigCache();
            Program.InvalidateStatsCache();
        }

        public static string TriggerEvent(string eventType)
        {
            string kind = (eventType ?? "").Trim().ToLowerInvariant();
            string msg = "";
            lock (StateLock)
            {
                if (Matches.Count == 0) ResetMatchesLocked();
                DemoMatch m = Matches[0]; // Boca Juniors vs River Plate
                EventCounter++;
                if (!m.IsFinished && m.Minute < 95) m.Minute += 1;
                string minStr = m.Minute + "'";

                if (kind == "goal")
                {
                    if (m.IsFinished) m.IsFinished = false;
                    bool homeScores = (EventCounter % 3 != 0);
                    if (homeScores)
                    {
                        m.HomeScore++;
                        string scorer = BocaScorers[EventCounter % BocaScorers.Length];
                        m.HomeShots++;
                        m.HomeOnTarget++;
                        m.Events.Add(MakeGoal(minStr, scorer, m.HomeId, "¡GOOOL de " + m.HomeName + "! " + scorer + " define el partido."));
                        msg = "Gol de " + m.HomeName + " (" + scorer + ") · " + m.HomeScore + "-" + m.AwayScore;
                    }
                    else
                    {
                        m.AwayScore++;
                        string scorer = RiverScorers[EventCounter % RiverScorers.Length];
                        m.AwayShots++;
                        m.AwayOnTarget++;
                        m.Events.Add(MakeGoal(minStr, scorer, m.AwayId, "Gol de " + m.AwayName + " convertido por " + scorer + "."));
                        msg = "Gol de " + m.AwayName + " (" + scorer + ") · " + m.HomeScore + "-" + m.AwayScore;
                    }
                }
                else if (kind == "yellow")
                {
                    string player = DemoCards[EventCounter % DemoCards.Length];
                    bool homeCard = (EventCounter % 2 == 0);
                    if (homeCard) m.HomeYellow++; else m.AwayYellow++;
                    m.Events.Add(MakeYellow(minStr, player, homeCard ? m.HomeId : m.AwayId, "Tarjeta amarilla para " + player + "."));
                    msg = "Amarilla para " + player + " (" + minStr + ")";
                }
                else if (kind == "red")
                {
                    string player = DemoCards[EventCounter % DemoCards.Length];
                    bool homeCard = (EventCounter % 2 == 1);
                    if (homeCard) m.HomeRed++; else m.AwayRed++;
                    m.Events.Add(MakeRed(minStr, player, homeCard ? m.HomeId : m.AwayId, "¡Tarjeta ROJA! Expulsado " + player + "."));
                    msg = "Roja para " + player + " (" + minStr + ")";
                }
                else if (kind == "final")
                {
                    m.IsFinished = true;
                    m.Period = "2";
                    msg = "Finalizado: " + m.HomeName + " " + m.HomeScore + " - " + m.AwayScore + " " + m.AwayName;
                }
                else if (kind == "game_end")
                {
                    GameActive = false;
                    msg = "Sesión de Cyberpunk 2077 finalizada (FPS -> null)";
                }
                else if (kind == "game_start")
                {
                    GameActive = true;
                    msg = "Sesión de Cyberpunk 2077 iniciada (FPS activos)";
                }
                else if (kind == "discord_voice")
                {
                    DiscordInVoice = !DiscordInVoice;
                    if (DiscordInVoice) DiscordOpen = true;
                    else { DiscordDeafened = false; }
                    msg = DiscordInVoice ? "Demo: Unido a sala Squad Noche" : "Demo: Salió del canal de voz";
                }
                else if (kind == "discord_deafen")
                {
                    if (!DiscordInVoice) { DiscordOpen = true; DiscordInVoice = true; }
                    DiscordDeafened = !DiscordDeafened;
                    if (DiscordDeafened) DiscordMuted = true;
                    msg = DiscordDeafened ? "Demo: Ensordecido en sala (botón rojo)" : "Demo: En sala (botón verde)";
                }
                else if (kind == "reset")
                {
                    ResetMatchesLocked();
                    msg = "Demo reiniciada (partidos, juego y Discord)";
                }
                else
                {
                    return "{\"ok\":false,\"error\":\"Evento no soportado: " + Program.Esc(kind) + "\"}";
                }
            }
            AppConfig.InvalidateClientConfigCache();
            Program.InvalidateStatsCache();
            return "{\"ok\":true,\"event\":\"" + Program.Esc(kind) + "\",\"message\":\"" + Program.Esc(msg) + "\"}";
        }

        public static bool ToggleDiscordOpen()
        {
            bool openNow;
            lock (StateLock)
            {
                DiscordOpen = !DiscordOpen;
                openNow = DiscordOpen;
            }
            AppConfig.InvalidateClientConfigCache();
            Program.InvalidateStatsCache();
            return openNow;
        }

        public static bool SetDiscordOpen(bool open)
        {
            lock (StateLock)
            {
                DiscordOpen = open;
            }
            AppConfig.InvalidateClientConfigCache();
            Program.InvalidateStatsCache();
            return open;
        }

        public static string BuildDiscordJson()
        {
            lock (StateLock)
            {
                double t = (DateTime.UtcNow - StartedUtc).TotalSeconds;
                if (DemoParticipants.Count == 0) ResetMatchesLocked();
                int speakerIdx = DemoParticipants.Count > 0 ? (((int)(t / 2.6)) % DemoParticipants.Count) : 0;
                StringBuilder sb = new StringBuilder();
                sb.Append("{");
                sb.Append("\"connected\":true,");
                sb.Append("\"muted\":").Append(DiscordMuted ? "true" : "false").Append(",");
                sb.Append("\"deafened\":").Append(DiscordDeafened ? "true" : "false").Append(",");
                sb.Append("\"channelId\":\"").Append(DiscordInVoice ? Program.Esc(DemoActiveChannelId) : "").Append("\",");
                sb.Append("\"channelName\":\"").Append(DiscordInVoice ? Program.Esc(DemoActiveChannelName) : "").Append("\",");
                sb.Append("\"guildId\":\"").Append(DiscordInVoice ? "800001" : "").Append("\",");
                sb.Append("\"guildName\":\"").Append(DiscordInVoice ? "Los Pibes" : "").Append("\",");
                sb.Append("\"voiceMode\":\"VOICE_ACTIVITY\",");
                sb.Append("\"inputVolume\":").Append(DiscordInputVol).Append(",");
                sb.Append("\"outputVolume\":").Append(DiscordOutputVol).Append(",");
                sb.Append("\"noiseSuppression\":").Append(DiscordNoise ? "true" : "false").Append(",");
                sb.Append("\"frequentChannels\":[");
                sb.Append("{\"id\":\"900001\",\"name\":\"Squad Noche\",\"guildId\":\"800001\",\"guildName\":\"Los Pibes\"},");
                sb.Append("{\"id\":\"900002\",\"name\":\"Ranked CS2\",\"guildId\":\"800001\",\"guildName\":\"Los Pibes\"},");
                sb.Append("{\"id\":\"900003\",\"name\":\"AFK / Chill\",\"guildId\":\"800002\",\"guildName\":\"Gaming ARG\"}");
                sb.Append("],");
                sb.Append("\"participants\":[");
                if (DiscordInVoice)
                {
                    for (int i = 0; i < DemoParticipants.Count; i++)
                    {
                        DemoDiscordParticipant p = DemoParticipants[i];
                        if (i > 0) sb.Append(",");
                        bool speaking = (i == speakerIdx && !p.Muted && !p.Deafened && !p.LocalMute && !DiscordDeafened);
                        sb.Append("{\"id\":\"").Append(Program.Esc(p.Id))
                          .Append("\",\"name\":\"").Append(Program.Esc(p.Name))
                          .Append("\",\"avatar\":\"").Append(Program.Esc(p.Avatar))
                          .Append("\",\"speaking\":").Append(speaking ? "true" : "false")
                          .Append(",\"muted\":").Append(p.Muted ? "true" : "false")
                          .Append(",\"deafened\":").Append(p.Deafened ? "true" : "false")
                          .Append(",\"volume\":").Append(p.Volume)
                          .Append(",\"localMute\":").Append(p.LocalMute ? "true" : "false")
                          .Append("}");
                    }
                }
                sb.Append("]}");
                return sb.ToString();
            }
        }

        public static string HandleDiscordAction(string cmd, string levelStr, string uid, string volStr, string muteStr)
        {
            return HandleDiscordAction(cmd, levelStr, uid, volStr, muteStr, "");
        }

        public static string HandleDiscordAction(string cmd, string levelStr, string uid, string volStr, string muteStr, string cid)
        {
            string c = (cmd ?? "").Trim().ToLowerInvariant();
            lock (StateLock)
            {
                if (DemoParticipants.Count == 0) ResetMatchesLocked();
                if (c == "join")
                {
                    string targetCid = (cid ?? "").Trim();
                    if (string.IsNullOrEmpty(targetCid)) targetCid = (uid ?? "").Trim();
                    string chName = "Squad Noche";
                    if (targetCid == "900002") chName = "Ranked CS2";
                    else if (targetCid == "900003") chName = "AFK / Chill";
                    else if (targetCid != "900001" && !string.IsNullOrEmpty(targetCid)) chName = "Canal " + targetCid;
                    else targetCid = "900001";
                    DemoActiveChannelId = targetCid;
                    DemoActiveChannelName = chName;
                    DiscordInVoice = true;
                    DiscordOpen = true;
                    AppConfig.InvalidateClientConfigCache();
            Program.InvalidateStatsCache();
                    return "{\"ok\":true,\"channelId\":\"" + Program.Esc(targetCid) + "\",\"channelName\":\"" + Program.Esc(chName) + "\",\"message\":\"Demo: Unido a " + Program.Esc(chName) + "\"}";
                }
                if (c == "mute")
                {
                    DiscordMuted = !DiscordMuted;
                    if (!DiscordMuted) DiscordDeafened = false;
                    return "{\"ok\":true,\"discordMuted\":" + (DiscordMuted ? "true" : "false") + ",\"message\":\"" + (DiscordMuted ? "Demo: Mic silenciado" : "Demo: Mic activo") + "\"}";
                }
                if (c == "deafen")
                {
                    DiscordDeafened = !DiscordDeafened;
                    if (DiscordDeafened) DiscordMuted = true;
                    return "{\"ok\":true,\"discordDeafened\":" + (DiscordDeafened ? "true" : "false") + ",\"message\":\"" + (DiscordDeafened ? "Demo: Ensordecido" : "Demo: Audio activo") + "\"}";
                }
                if (c == "leave")
                {
                    if (DiscordInVoice)
                    {
                        DiscordInVoice = false;
                        DiscordDeafened = false;
                        return "{\"ok\":true,\"message\":\"Demo: Desconectado de voz\"}";
                    }
                    DiscordInVoice = true;
                    DiscordOpen = true;
                    return "{\"ok\":true,\"message\":\"Demo: Reconectado a Squad Noche\"}";
                }
                if (c == "inputvol")
                {
                    int lvl;
                    if (!int.TryParse(levelStr, out lvl)) return "{\"ok\":false,\"error\":\"Nivel inválido\"}";
                    if (lvl < 0) lvl = 0; if (lvl > 100) lvl = 100;
                    DiscordInputVol = lvl;
                    return "{\"ok\":true,\"inputVolume\":" + lvl + "}";
                }
                if (c == "outputvol")
                {
                    int lvl;
                    if (!int.TryParse(levelStr, out lvl)) return "{\"ok\":false,\"error\":\"Nivel inválido\"}";
                    if (lvl < 0) lvl = 0; if (lvl > 200) lvl = 200;
                    DiscordOutputVol = lvl;
                    return "{\"ok\":true,\"outputVolume\":" + lvl + "}";
                }
                if (c == "noise")
                {
                    DiscordNoise = !DiscordNoise;
                    return "{\"ok\":true,\"noiseSuppression\":" + (DiscordNoise ? "true" : "false") + ",\"message\":\"" + (DiscordNoise ? "Demo: Supresión activada" : "Demo: Supresión desactivada") + "\"}";
                }
                if (c == "uservoice")
                {
                    string targetId = (uid ?? "").Trim();
                    int uvol = 100;
                    if (!string.IsNullOrEmpty(volStr)) int.TryParse(volStr, out uvol);
                    if (uvol < 0) uvol = 0; if (uvol > 200) uvol = 200;
                    string ms = (muteStr ?? "").Trim().ToLowerInvariant();
                    bool umute = (ms == "1" || ms == "true");
                    for (int i = 0; i < DemoParticipants.Count; i++)
                    {
                        if (string.Equals(DemoParticipants[i].Id, targetId, StringComparison.Ordinal))
                        {
                            DemoParticipants[i].Volume = uvol;
                            DemoParticipants[i].LocalMute = umute;
                            return "{\"ok\":true,\"uid\":\"" + Program.Esc(targetId) + "\",\"volume\":" + uvol + ",\"localMute\":" + (umute ? "true" : "false") + "}";
                        }
                    }
                    return "{\"ok\":false,\"error\":\"Participante no encontrado\"}";
                }
                return "{\"ok\":false,\"error\":\"Comando demo desconocido\"}";
            }
        }

        private static string Fmt(double v, int decimals)
        {
            return v.ToString("F" + decimals, CultureInfo.InvariantCulture);
        }

        public static string BuildStatsJson(long uiVersion, string theme, string prefsJson)
        {
            double t;
            bool gameActive;
            lock (StateLock)
            {
                t = (DateTime.UtcNow - StartedUtc).TotalSeconds;
                gameActive = GameActive;
            }

            double cpuUsage = gameActive ? (52.0 + 18.0 * Math.Sin(t * 0.45) + 6.0 * Math.Cos(t * 1.1)) : (12.0 + 4.0 * Math.Sin(t * 0.3));
            double cpuTemp = gameActive ? (64.0 + 6.0 * Math.Sin(t * 0.25)) : (41.0 + 2.0 * Math.Sin(t * 0.2));
            double gpuUsage = gameActive ? (88.0 + 9.0 * Math.Sin(t * 0.38)) : (8.0 + 3.0 * Math.Cos(t * 0.25));
            double gpuTemp = gameActive ? (69.0 + 5.0 * Math.Sin(t * 0.22)) : (39.0 + 2.0 * Math.Sin(t * 0.2));
            double vramUsed = gameActive ? (9.4 + 0.8 * Math.Sin(t * 0.18)) : 1.6;
            double fps = 120.0 + 25.0 * Math.Sin(t * 0.72) + 8.0 * Math.Cos(t * 1.9);
            if (fps < 95.0) fps = 95.0;
            if (fps > 145.0) fps = 145.0;
            double frametime = 1000.0 / fps;

            double ramUsed = gameActive ? (19.6 + 0.6 * Math.Sin(t * 0.15)) : 8.4;
            double ramTotal = 32.0;
            double ramPct = (ramUsed / ramTotal) * 100.0;

            double downMbps = 42.5 + 31.0 * Math.Abs(Math.Sin(t * 0.5));
            double upMbps = 6.2 + 4.5 * Math.Abs(Math.Cos(t * 0.4));

            int mediaPos = ((int)t) % 245;

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"timestamp\":").Append(UnixTime.NowMs()).Append(",");
            sb.Append("\"uiVersion\":").Append(uiVersion).Append(",");
            sb.Append("\"theme\":\"").Append(Program.Esc(string.IsNullOrEmpty(theme) ? "slate" : theme)).Append("\",");
            sb.Append("\"demoMode\":true,");
            sb.Append("\"afterburner\":true,");
            sb.Append("\"rtss\":").Append(gameActive ? "true" : "false").Append(",");
            sb.Append("\"nvidia\":true,");
            sb.Append("\"pipActive\":false,");
            sb.Append("\"remoteNav\":{\"seq\":0,\"steps\":0,\"ok\":true},");
            sb.Append("\"activeApp\":\"").Append(gameActive ? "Cyberpunk 2077" : "").Append("\",");
            sb.Append("\"fps\":").Append(gameActive ? Fmt(fps, 0) : "null").Append(",");
            sb.Append("\"fpsAvg\":").Append(gameActive ? Fmt(118.0 + 4.0 * Math.Sin(t * 0.1), 0) : "null").Append(",");
            sb.Append("\"fpsMin\":").Append(gameActive ? "88" : "null").Append(",");
            sb.Append("\"fpsMax\":").Append(gameActive ? "148" : "null").Append(",");
            sb.Append("\"fps1Low\":").Append(gameActive ? Fmt(92.0 + 3.0 * Math.Cos(t * 0.3), 0) : "null").Append(",");
            sb.Append("\"fps01Low\":").Append(gameActive ? "79" : "null").Append(",");
            sb.Append("\"frametime\":").Append(gameActive ? Fmt(frametime, 1) : "null").Append(",");

            sb.Append("\"gpu\":{");
            sb.Append("\"name\":\"NVIDIA GeForce RTX 4070 SUPER (Demo)\",");
            sb.Append("\"temp\":").Append(Fmt(gpuTemp, 0)).Append(",");
            sb.Append("\"usage\":").Append(Fmt(gpuUsage, 0)).Append(",");
            sb.Append("\"vramUsedGB\":").Append(Fmt(vramUsed, 2)).Append(",");
            sb.Append("\"vramTotalGB\":12.0,");
            sb.Append("\"clock\":").Append(gameActive ? "2745" : "420").Append(",");
            sb.Append("\"fan\":").Append(gameActive ? "54" : "0").Append(",");
            sb.Append("\"power\":").Append(gameActive ? Fmt(195.0 + 18.0 * Math.Sin(t * 0.35), 0) : "16");
            sb.Append("},");

            sb.Append("\"cpu\":{");
            sb.Append("\"name\":\"AMD Ryzen 7 7800X3D (Demo)\",");
            sb.Append("\"temp\":").Append(Fmt(cpuTemp, 0)).Append(",");
            sb.Append("\"usage\":").Append(Fmt(cpuUsage, 0)).Append(",");
            sb.Append("\"clock\":").Append(gameActive ? "4850" : "2400").Append(",");
            sb.Append("\"power\":").Append(gameActive ? Fmt(68.0 + 11.0 * Math.Sin(t * 0.3), 0) : "24");
            sb.Append("},");

            sb.Append("\"ram\":{");
            sb.Append("\"usedGB\":").Append(Fmt(ramUsed, 1)).Append(",");
            sb.Append("\"totalGB\":").Append(Fmt(ramTotal, 1)).Append(",");
            sb.Append("\"percent\":").Append(Fmt(ramPct, 0)).Append(",");
            sb.Append("\"speedMHz\":6000");
            sb.Append("},");

            sb.Append("\"disks\":[");
            sb.Append("{\"drive\":\"C:\",\"freeGB\":184,\"totalGB\":465,\"usedPct\":60,\"activePct\":8},");
            sb.Append("{\"drive\":\"E:\",\"freeGB\":412,\"totalGB\":931,\"usedPct\":56,\"activePct\":").Append(gameActive ? "24" : "2").Append("}");
            sb.Append("],");

            sb.Append("\"net\":{");
            sb.Append("\"downMbps\":").Append(Fmt(downMbps, 2)).Append(",");
            sb.Append("\"upMbps\":").Append(Fmt(upMbps, 2));
            sb.Append("},");

            sb.Append("\"audio\":{");
            sb.Append("\"volume\":64,");
            sb.Append("\"muted\":false,");
            sb.Append("\"micMuted\":false");
            sb.Append("},");

            bool discordOpenNow;
            lock (StateLock) { discordOpenNow = DiscordOpen; }

            sb.Append("\"apps\":{");
            sb.Append("\"steam\":true,");
            sb.Append("\"discord\":").Append(discordOpenNow ? "true" : "false").Append(",");
            sb.Append("\"swgoh\":false,");
            sb.Append("\"stremio\":false,");
            sb.Append("\"ytmusic\":true,");
            sb.Append("\"taskmgr\":false,");
            sb.Append("\"bluetooth\":true");
            sb.Append("},");
            sb.Append("\"runningGames\":[],");

            sb.Append("\"discord\":").Append(BuildDiscordJson()).Append(",");

            sb.Append("\"prefs\":").Append(string.IsNullOrEmpty(prefsJson) ? "{}" : prefsJson).Append(",");

            sb.Append("\"media\":{");
            sb.Append("\"active\":true,");
            sb.Append("\"playing\":true,");
            sb.Append("\"title\":\"Persiana Americana\",");
            sb.Append("\"artist\":\"Soda Stereo\",");
            sb.Append("\"source\":\"YOUTUBE MUSIC\",");
            sb.Append("\"position\":").Append(mediaPos).Append(",");
            sb.Append("\"duration\":245,");
            sb.Append("\"hasCover\":false,");
            sb.Append("\"coverVersion\":1");
            sb.Append("}");

            sb.Append("}");
            return sb.ToString();
        }

        private static string BuildWeatherJson()
        {
            DateTime now = DateTime.Now;
            DateTime startHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"current\":{");
            sb.Append("\"time\":\"").Append(startHour.ToString("yyyy-MM-ddTHH:00", CultureInfo.InvariantCulture)).Append("\",");
            sb.Append("\"temperature_2m\":27.4,");
            sb.Append("\"apparent_temperature\":29.1,");
            sb.Append("\"relative_humidity_2m\":58,");
            sb.Append("\"wind_speed_10m\":11.2,");
            sb.Append("\"weather_code\":2,");
            sb.Append("\"is_day\":").Append((now.Hour >= 7 && now.Hour <= 19) ? "1" : "0");
            sb.Append("},");

            sb.Append("\"hourly\":{");
            StringBuilder hTime = new StringBuilder();
            StringBuilder hTemp = new StringBuilder();
            StringBuilder hProb = new StringBuilder();
            StringBuilder hCode = new StringBuilder();
            StringBuilder hDay = new StringBuilder();
            for (int i = 0; i < 48; i++)
            {
                DateTime dt = startHour.AddHours(i);
                double temp = 23.0 + 7.0 * Math.Sin((dt.Hour - 8) * Math.PI / 12.0);
                int isDay = (dt.Hour >= 7 && dt.Hour <= 19) ? 1 : 0;
                int prob = (dt.Hour >= 18 && dt.Hour <= 22) ? 35 : 10;
                int code = (prob >= 30) ? 80 : ((isDay == 1) ? 2 : 1);
                if (i > 0)
                {
                    hTime.Append(","); hTemp.Append(","); hProb.Append(","); hCode.Append(","); hDay.Append(",");
                }
                hTime.Append("\"").Append(dt.ToString("yyyy-MM-ddTHH:00", CultureInfo.InvariantCulture)).Append("\"");
                hTemp.Append(Fmt(temp, 1));
                hProb.Append(prob);
                hCode.Append(code);
                hDay.Append(isDay);
            }
            sb.Append("\"time\":[").Append(hTime.ToString()).Append("],");
            sb.Append("\"temperature_2m\":[").Append(hTemp.ToString()).Append("],");
            sb.Append("\"precipitation_probability\":[").Append(hProb.ToString()).Append("],");
            sb.Append("\"weather_code\":[").Append(hCode.ToString()).Append("],");
            sb.Append("\"is_day\":[").Append(hDay.ToString()).Append("]");
            sb.Append("},");

            sb.Append("\"daily\":{");
            StringBuilder dTime = new StringBuilder();
            StringBuilder dCode = new StringBuilder();
            StringBuilder dMax = new StringBuilder();
            StringBuilder dMin = new StringBuilder();
            StringBuilder dAMax = new StringBuilder();
            StringBuilder dAMin = new StringBuilder();
            StringBuilder dProb = new StringBuilder();
            StringBuilder dSum = new StringBuilder();
            StringBuilder dWind = new StringBuilder();
            StringBuilder dUv = new StringBuilder();
            StringBuilder dRise = new StringBuilder();
            StringBuilder dSet = new StringBuilder();
            int[] dCodes = new int[] { 2, 1, 80, 0, 2, 3, 1 };
            double[] maxT = new double[] { 31, 32, 26, 29, 30, 27, 31 };
            double[] minT = new double[] { 19, 20, 17, 16, 18, 17, 19 };
            int[] probs = new int[] { 25, 10, 70, 5, 20, 40, 10 };
            for (int d = 0; d < 7; d++)
            {
                DateTime day = now.Date.AddDays(d);
                if (d > 0)
                {
                    dTime.Append(","); dCode.Append(","); dMax.Append(","); dMin.Append(",");
                    dAMax.Append(","); dAMin.Append(","); dProb.Append(","); dSum.Append(",");
                    dWind.Append(","); dUv.Append(","); dRise.Append(","); dSet.Append(",");
                }
                dTime.Append("\"").Append(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("\"");
                dCode.Append(dCodes[d]);
                dMax.Append(Fmt(maxT[d], 1));
                dMin.Append(Fmt(minT[d], 1));
                dAMax.Append(Fmt(maxT[d] + 1.8, 1));
                dAMin.Append(Fmt(minT[d] - 0.5, 1));
                dProb.Append(probs[d]);
                dSum.Append(probs[d] >= 40 ? "6.4" : "0.0");
                dWind.Append(14 + d * 2);
                dUv.Append(8 - (d % 3));
                dRise.Append("\"").Append(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("T06:42\"");
                dSet.Append("\"").Append(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("T19:58\"");
            }
            sb.Append("\"time\":[").Append(dTime.ToString()).Append("],");
            sb.Append("\"weather_code\":[").Append(dCode.ToString()).Append("],");
            sb.Append("\"temperature_2m_max\":[").Append(dMax.ToString()).Append("],");
            sb.Append("\"temperature_2m_min\":[").Append(dMin.ToString()).Append("],");
            sb.Append("\"apparent_temperature_max\":[").Append(dAMax.ToString()).Append("],");
            sb.Append("\"apparent_temperature_min\":[").Append(dAMin.ToString()).Append("],");
            sb.Append("\"precipitation_probability_max\":[").Append(dProb.ToString()).Append("],");
            sb.Append("\"precipitation_sum\":[").Append(dSum.ToString()).Append("],");
            sb.Append("\"wind_speed_10m_max\":[").Append(dWind.ToString()).Append("],");
            sb.Append("\"uv_index_max\":[").Append(dUv.ToString()).Append("],");
            sb.Append("\"sunrise\":[").Append(dRise.ToString()).Append("],");
            sb.Append("\"sunset\":[").Append(dSet.ToString()).Append("]");
            sb.Append("}}");
            return sb.ToString();
        }

        private static string BuildEspnEventJson(DemoMatch m)
        {
            string state = m.IsFinished ? "post" : "in";
            string statusName = m.IsFinished ? "STATUS_FINAL" : "STATUS_IN_PROGRESS";
            string desc = m.IsFinished ? "Final" : (m.Minute + "'");
            string shortDet = m.IsFinished ? "FT" : (m.Minute + "'");
            string isoDate = DateTime.UtcNow.AddMinutes(-m.Minute).ToString("yyyy-MM-ddTHH:mmZ", CultureInfo.InvariantCulture);

            StringBuilder sb = new StringBuilder();
            sb.Append("{\"id\":\"").Append(m.Id).Append("\",");
            sb.Append("\"date\":\"").Append(isoDate).Append("\",");
            sb.Append("\"name\":\"").Append(Program.Esc(m.HomeName + " vs " + m.AwayName)).Append("\",");
            sb.Append("\"shortName\":\"").Append(Program.Esc(m.HomeShort + " vs " + m.AwayShort)).Append("\",");
            sb.Append("\"competitions\":[{");
            sb.Append("\"id\":\"").Append(m.Id).Append("\",");
            sb.Append("\"date\":\"").Append(isoDate).Append("\",");
            sb.Append("\"venue\":{\"fullName\":\"").Append(Program.Esc(m.Venue)).Append("\",\"address\":{\"city\":\"").Append(Program.Esc(m.VenueCity)).Append("\"}},");
            sb.Append("\"competitors\":[");
            sb.Append("{\"id\":\"").Append(m.HomeId).Append("\",\"homeAway\":\"home\",\"score\":\"").Append(m.HomeScore)
              .Append("\",\"winner\":").Append((m.IsFinished && m.HomeScore > m.AwayScore) ? "true" : "false")
              .Append(",\"team\":{\"id\":\"").Append(m.HomeId).Append("\",\"displayName\":\"").Append(Program.Esc(m.HomeName))
              .Append("\",\"shortDisplayName\":\"").Append(Program.Esc(m.HomeName))
              .Append("\",\"abbreviation\":\"").Append(Program.Esc(m.HomeShort))
              .Append("\",\"color\":\"").Append(m.HomeColor)
              .Append("\",\"logo\":\"").Append(Program.Esc(m.HomeLogo)).Append("\"}},");
            sb.Append("{\"id\":\"").Append(m.AwayId).Append("\",\"homeAway\":\"away\",\"score\":\"").Append(m.AwayScore)
              .Append("\",\"winner\":").Append((m.IsFinished && m.AwayScore > m.HomeScore) ? "true" : "false")
              .Append(",\"team\":{\"id\":\"").Append(m.AwayId).Append("\",\"displayName\":\"").Append(Program.Esc(m.AwayName))
              .Append("\",\"shortDisplayName\":\"").Append(Program.Esc(m.AwayName))
              .Append("\",\"abbreviation\":\"").Append(Program.Esc(m.AwayShort))
              .Append("\",\"color\":\"").Append(m.AwayColor)
              .Append("\",\"logo\":\"").Append(Program.Esc(m.AwayLogo)).Append("\"}}");
            sb.Append("],");
            sb.Append("\"details\":[");
            for (int i = 0; i < m.Events.Count; i++)
            {
                DemoMatchEvent e = m.Events[i];
                if (i > 0) sb.Append(",");
                sb.Append("{\"type\":{\"text\":\"").Append(Program.Esc(e.TypeText)).Append("\"},");
                sb.Append("\"clock\":{\"displayValue\":\"").Append(Program.Esc(e.Minute)).Append("\"},");
                sb.Append("\"team\":{\"id\":\"").Append(Program.Esc(e.TeamId)).Append("\"},");
                sb.Append("\"scoringPlay\":").Append(e.ScoringPlay ? "true" : "false").Append(",");
                sb.Append("\"yellowCard\":").Append(e.YellowCard ? "true" : "false").Append(",");
                sb.Append("\"redCard\":").Append(e.RedCard ? "true" : "false").Append(",");
                sb.Append("\"penaltyKick\":").Append(e.Penalty ? "true" : "false").Append(",");
                sb.Append("\"athletesInvolved\":[{\"displayName\":\"").Append(Program.Esc(e.Player)).Append("\",\"shortName\":\"").Append(Program.Esc(e.Player)).Append("\"}]}");
            }
            sb.Append("],");
            sb.Append("\"status\":{\"displayClock\":\"").Append(m.Minute).Append("'\",\"period\":").Append(m.Period)
              .Append(",\"type\":{\"name\":\"").Append(statusName).Append("\",\"state\":\"").Append(state)
              .Append("\",\"completed\":").Append(m.IsFinished ? "true" : "false")
              .Append(",\"description\":\"").Append(Program.Esc(desc))
              .Append("\",\"shortDetail\":\"").Append(Program.Esc(shortDet)).Append("\"}}");
            sb.Append("}]}");
            return sb.ToString();
        }

        private static string BuildGroupBoardJson(List<DemoMatch> list, string tagFilter, string groupFilter)
        {
            StringBuilder sb = new StringBuilder();
            bool firstItem = true;
            for (int i = 0; i < list.Count; i++)
            {
                DemoMatch m = list[i];
                bool match = false;
                if (groupFilter == "boca" && (m.HomeId == "5" || m.AwayId == "5" || m.HomeId == "17814" || m.AwayId == "17814")) match = true;
                else if (groupFilter == "arg" && (m.Tag == "LPF" || m.Tag == "PRIMERA NAC.")) match = true;
                else if (m.Group == groupFilter) match = true;
                if (!match) continue;
                if (!string.IsNullOrEmpty(tagFilter) && m.Tag != tagFilter) continue;

                if (!firstItem) sb.Append(",");
                firstItem = false;
                sb.Append("{\"tag\":\"").Append(Program.Esc(m.Tag)).Append("\",\"data\":{\"leagues\":[{\"name\":\"")
                  .Append(Program.Esc(m.LeagueName)).Append("\"}],\"events\":[")
                  .Append(BuildEspnEventJson(m)).Append("]}}");
            }
            return sb.ToString();
        }

        public static string BuildWidgetsJson()
        {
            bool hasLive = false;
            string bocaJson;
            string argJson;
            string selJson;
            string eurJson;
            string otrosJson;
            lock (StateLock)
            {
                for (int i = 0; i < Matches.Count; i++)
                {
                    if (!Matches[i].IsFinished) hasLive = true;
                }
                bocaJson = BuildGroupBoardJson(Matches, null, "boca");
                argJson = BuildGroupBoardJson(Matches, null, "arg");
                selJson = BuildGroupBoardJson(Matches, null, "selecciones");
                eurJson = BuildGroupBoardJson(Matches, null, "europa");
                otrosJson = BuildGroupBoardJson(Matches, null, "otros");
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ready\":true,");
            sb.Append("\"demoMode\":true,");
            sb.Append("\"updatedAt\":").Append(UnixTime.NowMs()).Append(",");
            sb.Append("\"hasLive\":").Append(hasLive ? "true" : "false").Append(",");
            sb.Append("\"city\":\"San Miguel de Tucumán (DEMO)\",");
            sb.Append("\"weather\":").Append(BuildWeatherJson()).Append(",");
            sb.Append("\"futbolLists\":{");
            sb.Append("\"boca\":[").Append(bocaJson).Append("],");
            sb.Append("\"arg\":[").Append(argJson).Append("],");
            sb.Append("\"selecciones\":[").Append(selJson).Append("],");
            sb.Append("\"europa\":[").Append(eurJson).Append("],");
            sb.Append("\"otros\":[").Append(otrosJson).Append("]");
            sb.Append("}}");
            return sb.ToString();
        }

        private static string BuildRosterJson(string teamId, string teamName, string homeAway, string[] starters)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"homeAway\":\"").Append(homeAway).Append("\",\"team\":{\"id\":\"").Append(teamId)
              .Append("\",\"displayName\":\"").Append(Program.Esc(teamName)).Append("\"},\"formation\":\"4-3-3\",\"roster\":[");
            for (int i = 0; i < starters.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{\"starter\":true,\"jersey\":\"").Append(i + 1)
                  .Append("\",\"athlete\":{\"displayName\":\"").Append(Program.Esc(starters[i]))
                  .Append("\",\"shortName\":\"").Append(Program.Esc(starters[i]))
                  .Append("\"},\"position\":{\"abbreviation\":\"")
                  .Append(i == 0 ? "GK" : (i <= 4 ? "DF" : (i <= 7 ? "MF" : "FW"))).Append("\"}}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static string GetMatchSummaryJson(string evId)
        {
            lock (StateLock)
            {
                DemoMatch m = null;
                for (int i = 0; i < Matches.Count; i++)
                {
                    if (string.Equals(Matches[i].Id, evId, StringComparison.Ordinal))
                    {
                        m = Matches[i];
                        break;
                    }
                }
                if (m == null && Matches.Count > 0 && (evId ?? "").StartsWith("9900"))
                {
                    m = Matches[0];
                }
                if (m == null) return "{\"ok\":false,\"error\":\"Partido demo no encontrado\"}";

                string[] homeXI = (m.HomeId == "5")
                    ? new string[] { "S. Romero", "L. Advíncula", "C. Lema", "M. Rojo", "L. Blanco", "G. Fernández", "C. Medina", "K. Zenón", "E. Zeballos", "E. Cavani", "M. Merentiel" }
                    : new string[] { "D. Sand", "G. Bettini", "J. Orellana", "A. Dattola", "D. Banegas", "G. Abregú", "M. García", "J. Cuevas", "L. Fedele", "N. Moreno", "J. Arias" };
                string[] awayXI = (m.AwayId == "16")
                    ? new string[] { "F. Armani", "F. Bustos", "G. Pezzella", "P. Díaz", "M. Acuña", "M. Kranevitter", "S. Simón", "M. Meza", "C. Echeverri", "F. Colidio", "M. Borja" }
                    : new string[] { "N. Losada", "J. Barinaga", "A. Rébola", "M. Moreno", "M. Ibacache", "S. Longo", "U. Sánchez", "F. González", "B. Reyna", "L. Passerini", "F. Jara" };

                int hPass = 412;
                int aPass = 348;
                int hAcc = 356;
                int aAcc = 289;

                StringBuilder sb = new StringBuilder();
                sb.Append("{\"ok\":true,\"summary\":{");
                sb.Append("\"header\":{\"id\":\"").Append(m.Id).Append("\",\"competitions\":[");
                sb.Append("{\"id\":\"").Append(m.Id).Append("\",\"venue\":{\"fullName\":\"").Append(Program.Esc(m.Venue))
                  .Append("\",\"address\":{\"city\":\"").Append(Program.Esc(m.VenueCity)).Append("\"}},");
                sb.Append("\"competitors\":[");
                sb.Append("{\"id\":\"").Append(m.HomeId).Append("\",\"homeAway\":\"home\",\"score\":\"").Append(m.HomeScore)
                  .Append("\",\"team\":{\"id\":\"").Append(m.HomeId).Append("\",\"displayName\":\"").Append(Program.Esc(m.HomeName))
                  .Append("\",\"logos\":[{\"href\":\"").Append(Program.Esc(m.HomeLogo)).Append("\"}]}},");
                sb.Append("{\"id\":\"").Append(m.AwayId).Append("\",\"homeAway\":\"away\",\"score\":\"").Append(m.AwayScore)
                  .Append("\",\"team\":{\"id\":\"").Append(m.AwayId).Append("\",\"displayName\":\"").Append(Program.Esc(m.AwayName))
                  .Append("\",\"logos\":[{\"href\":\"").Append(Program.Esc(m.AwayLogo)).Append("\"}]}}");
                sb.Append("]}]},");

                sb.Append("\"keyEvents\":[");
                for (int i = 0; i < m.Events.Count; i++)
                {
                    DemoMatchEvent e = m.Events[i];
                    if (i > 0) sb.Append(",");
                    sb.Append("{\"type\":{\"text\":\"").Append(Program.Esc(e.TypeText)).Append("\"},");
                    sb.Append("\"clock\":{\"displayValue\":\"").Append(Program.Esc(e.Minute)).Append("\"},");
                    sb.Append("\"team\":{\"id\":\"").Append(Program.Esc(e.TeamId)).Append("\"},");
                    sb.Append("\"scoringPlay\":").Append(e.ScoringPlay ? "true" : "false").Append(",");
                    sb.Append("\"text\":\"").Append(Program.Esc(e.Text)).Append("\",");
                    sb.Append("\"participants\":[{\"athlete\":{\"displayName\":\"").Append(Program.Esc(e.Player)).Append("\"}}]}");
                }
                sb.Append("],");

                sb.Append("\"boxscore\":{\"teams\":[");
                sb.Append("{\"homeAway\":\"home\",\"team\":{\"id\":\"").Append(m.HomeId).Append("\",\"displayName\":\"").Append(Program.Esc(m.HomeName)).Append("\"},\"statistics\":[");
                sb.Append("{\"name\":\"possessionPct\",\"displayValue\":\"").Append(m.HomePoss).Append("\"},");
                sb.Append("{\"name\":\"totalShots\",\"displayValue\":\"").Append(m.HomeShots).Append("\"},");
                sb.Append("{\"name\":\"shotsOnTarget\",\"displayValue\":\"").Append(m.HomeOnTarget).Append("\"},");
                sb.Append("{\"name\":\"wonCorners\",\"displayValue\":\"").Append(m.HomeCorners).Append("\"},");
                sb.Append("{\"name\":\"foulsCommitted\",\"displayValue\":\"").Append(m.HomeFouls).Append("\"},");
                sb.Append("{\"name\":\"offsides\",\"displayValue\":\"2\"},");
                sb.Append("{\"name\":\"saves\",\"displayValue\":\"3\"},");
                sb.Append("{\"name\":\"totalPasses\",\"displayValue\":\"").Append(hPass).Append("\"},");
                sb.Append("{\"name\":\"accuratePasses\",\"displayValue\":\"").Append(hAcc).Append("\"},");
                sb.Append("{\"name\":\"blockedShots\",\"displayValue\":\"2\"},");
                sb.Append("{\"name\":\"totalTackles\",\"displayValue\":\"18\"},");
                sb.Append("{\"name\":\"yellowCards\",\"displayValue\":\"").Append(m.HomeYellow).Append("\"},");
                sb.Append("{\"name\":\"redCards\",\"displayValue\":\"").Append(m.HomeRed).Append("\"}");
                sb.Append("]},");
                sb.Append("{\"homeAway\":\"away\",\"team\":{\"id\":\"").Append(m.AwayId).Append("\",\"displayName\":\"").Append(Program.Esc(m.AwayName)).Append("\"},\"statistics\":[");
                sb.Append("{\"name\":\"possessionPct\",\"displayValue\":\"").Append(100 - m.HomePoss).Append("\"},");
                sb.Append("{\"name\":\"totalShots\",\"displayValue\":\"").Append(m.AwayShots).Append("\"},");
                sb.Append("{\"name\":\"shotsOnTarget\",\"displayValue\":\"").Append(m.AwayOnTarget).Append("\"},");
                sb.Append("{\"name\":\"wonCorners\",\"displayValue\":\"").Append(m.AwayCorners).Append("\"},");
                sb.Append("{\"name\":\"foulsCommitted\",\"displayValue\":\"").Append(m.AwayFouls).Append("\"},");
                sb.Append("{\"name\":\"offsides\",\"displayValue\":\"1\"},");
                sb.Append("{\"name\":\"saves\",\"displayValue\":\"5\"},");
                sb.Append("{\"name\":\"totalPasses\",\"displayValue\":\"").Append(aPass).Append("\"},");
                sb.Append("{\"name\":\"accuratePasses\",\"displayValue\":\"").Append(aAcc).Append("\"},");
                sb.Append("{\"name\":\"blockedShots\",\"displayValue\":\"3\"},");
                sb.Append("{\"name\":\"totalTackles\",\"displayValue\":\"14\"},");
                sb.Append("{\"name\":\"yellowCards\",\"displayValue\":\"").Append(m.AwayYellow).Append("\"},");
                sb.Append("{\"name\":\"redCards\",\"displayValue\":\"").Append(m.AwayRed).Append("\"}");
                sb.Append("]}]},");

                sb.Append("\"rosters\":[");
                sb.Append(BuildRosterJson(m.HomeId, m.HomeName, "home", homeXI)).Append(",");
                sb.Append(BuildRosterJson(m.AwayId, m.AwayName, "away", awayXI));
                sb.Append("]}}");
                return sb.ToString();
            }
        }

        private static string DemoTierJson(double cpu, double gpu, double cpuMax, double gpuMax, int cnt)
        {
            return "{\"cpu\":" + cpu.ToString("F1", CultureInfo.InvariantCulture)
                + ",\"gpu\":" + gpu.ToString("F1", CultureInfo.InvariantCulture)
                + ",\"cpuMax\":" + cpuMax.ToString("F1", CultureInfo.InvariantCulture)
                + ",\"gpuMax\":" + gpuMax.ToString("F1", CultureInfo.InvariantCulture)
                + ",\"cnt\":" + cnt.ToString(CultureInfo.InvariantCulture) + "}";
        }

        public static string BuildTempHistoryJson()
        {
            string[] mNames = new string[] { "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic" };
            DateTime now = DateTime.Now;
            long nowMs = UnixTime.NowMs();

            StringBuilder monthly = new StringBuilder("[");
            for (int i = 5; i >= 0; i--)
            {
                DateTime dm = new DateTime(now.Year, now.Month, 1).AddMonths(-i);
                int idx = 5 - i;
                double drift = idx * 0.8;
                if (idx > 0) monthly.Append(",");
                monthly.Append("{\"key\":\"").Append(dm.ToString("yyyy-MM", CultureInfo.InvariantCulture)).Append("\",");
                monthly.Append("\"label\":\"").Append(mNames[dm.Month - 1]).Append(" ").Append((dm.Year % 100).ToString("00", CultureInfo.InvariantCulture)).Append("\",");
                monthly.Append("\"idle\":").Append(DemoTierJson(38.0 + drift, 35.0 + drift * 0.9, 44.0 + drift, 40.0 + drift, 18 + idx)).Append(",");
                monthly.Append("\"medium\":").Append(DemoTierJson(52.0 + drift * 1.1, 50.0 + drift, 60.0 + drift, 57.0 + drift, 16 + (idx % 4))).Append(",");
                monthly.Append("\"high\":").Append(DemoTierJson(66.0 + drift * 1.2, 68.0 + drift * 1.15, 76.0 + drift, 77.0 + drift, 12 + (idx % 5))).Append("}");
            }
            monthly.Append("]");

            StringBuilder weekly = new StringBuilder("[");
            int diff = (7 + (now.DayOfWeek - DayOfWeek.Monday)) % 7;
            DateTime curMon = now.Date.AddDays(-diff);
            for (int i = 7; i >= 0; i--)
            {
                DateTime mon = curMon.AddDays(-7 * i);
                DateTime sun = mon.AddDays(6);
                int idx = 7 - i;
                double wave = (idx % 3 - 1) * 0.9 + idx * 0.25;
                if (idx > 0) weekly.Append(",");
                weekly.Append("{\"key\":\"").Append(mon.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("\",");
                weekly.Append("\"label\":\"").Append(mon.ToString("dd/MM", CultureInfo.InvariantCulture)).Append("\u2013").Append(sun.ToString("dd/MM", CultureInfo.InvariantCulture)).Append("\",");
                weekly.Append("\"idle\":").Append(DemoTierJson(41.0 + wave, 38.0 + wave, 46.0 + wave, 43.0 + wave, 6)).Append(",");
                weekly.Append("\"medium\":").Append(DemoTierJson(55.5 + wave, 53.0 + wave, 62.0 + wave, 59.0 + wave, 5)).Append(",");
                weekly.Append("\"high\":").Append(DemoTierJson(69.5 + wave, 71.5 + wave, 78.0 + wave, 79.0 + wave, 4)).Append("}");
            }
            weekly.Append("]");

            StringBuilder daily = new StringBuilder("[");
            for (int i = 13; i >= 0; i--)
            {
                DateTime dt = now.Date.AddDays(-i);
                int idx = 13 - i;
                double wave = Math.Sin(idx * 0.9) * 1.8;
                if (idx > 0) daily.Append(",");
                daily.Append("{\"key\":\"").Append(dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("\",");
                daily.Append("\"label\":\"").Append(dt.ToString("dd/MM", CultureInfo.InvariantCulture)).Append("\",");
                daily.Append("\"idle\":").Append(DemoTierJson(41.5 + wave * 0.6, 38.5 + wave * 0.5, 45.0 + wave * 0.5, 42.0 + wave * 0.5, 8)).Append(",");
                daily.Append("\"medium\":").Append(DemoTierJson(56.0 + wave, 54.0 + wave * 0.9, 63.0 + wave, 60.0 + wave, 6)).Append(",");
                daily.Append("\"high\":").Append(DemoTierJson(70.5 + wave, 72.5 + wave, 77.0 + wave, 78.5 + wave, 4)).Append("}");
            }
            daily.Append("]");

            StringBuilder recent = new StringBuilder("[");
            string[] cpuTiers = new string[] { "idle", "medium", "medium", "high", "medium", "medium", "idle", "medium", "high", "medium", "idle", "idle" };
            string[] gpuTiers = new string[] { "idle", "idle", "medium", "high", "high", "idle", "idle", "medium", "high", "idle", "idle", "idle" };
            for (int i = 0; i < cpuTiers.Length; i++)
            {
                DateTime t = now.AddMinutes(-5 * i);
                long ts = nowMs - (long)i * 300000L;
                string ctr = cpuTiers[i];
                string gtr = gpuTiers[i];
                string tr = (ctr == "high" || gtr == "high") ? "high" : ((ctr == "medium" || gtr == "medium") ? "medium" : "idle");
                double ct = ctr == "high" ? 71.2 : (ctr == "medium" ? 56.4 : 41.8);
                double gt = gtr == "high" ? 73.5 : (gtr == "medium" ? 54.1 : 38.9);
                double cl = ctr == "high" ? 68.0 : (ctr == "medium" ? 28.0 : 6.5);
                double gl = gtr == "high" ? 86.0 : (gtr == "medium" ? 31.0 : 3.0);
                if (i > 0) recent.Append(",");
                recent.Append("{\"ts\":").Append(ts.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"date\":\"").Append(t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    .Append("\",\"time\":\"").Append(t.ToString("HH:mm", CultureInfo.InvariantCulture))
                    .Append("\",\"tier\":\"").Append(tr)
                    .Append("\",\"cpuTier\":\"").Append(ctr)
                    .Append("\",\"gpuTier\":\"").Append(gtr)
                    .Append("\",\"cpuTemp\":").Append((ct + (i % 3) * 0.7).ToString("F1", CultureInfo.InvariantCulture))
                    .Append(",\"gpuTemp\":").Append((gt + (i % 4) * 0.5).ToString("F1", CultureInfo.InvariantCulture))
                    .Append(",\"cpuLoad\":").Append(cl.ToString("F1", CultureInfo.InvariantCulture))
                    .Append(",\"gpuLoad\":").Append(gl.ToString("F1", CultureInfo.InvariantCulture)).Append("}");
            }
            recent.Append("]");

            return "{\"ok\":true,\"demo\":true,\"sampleIntervalMin\":5,\"lastSampleTs\":" + nowMs.ToString(CultureInfo.InvariantCulture)
                + ",\"nextSampleInSec\":1320,\"current\":null,"
                + "\"daily\":" + daily.ToString()
                + ",\"weekly\":" + weekly.ToString()
                + ",\"monthly\":" + monthly.ToString()
                + ",\"recent\":" + recent.ToString() + "}";
        }
    }
}
