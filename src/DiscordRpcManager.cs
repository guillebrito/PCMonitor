using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PCMonitor
{
    // ==================== DISCORD LOCAL RPC (IPC NAMED PIPE) ====================
    static class DiscordRpcManager
    {
        private class VoiceParticipant
        {
            public string UserId = "";
            public string Username = "";
            public string AvatarUrl = "";
            public bool Speaking = false;
            public bool Mute = false;
            public bool Deaf = false;
            public bool SelfMute = false;
            public bool SelfDeaf = false;
            public int Volume = 100;
            public bool LocalMute = false;
        }

        private class FrequentChannel
        {
            public string Id = "";
            public string Name = "";
            public string GuildId = "";
            public string GuildName = "";
            public long LastUsedMs = 0;
        }

        private static readonly object PipeLock = new object();
        private static readonly object StateLock = new object();
        private static readonly object FreqLock = new object();
        private static readonly object ConfigSaveLock = new object();
        private static readonly List<FrequentChannel> FrequentChannels = new List<FrequentChannel>();
        private static readonly Dictionary<string, string> GuildNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private static bool FreqLoaded = false;
        private const int MaxFrequentChannels = 8;
        private static NamedPipeClientStream Pipe;

        private static string ClientId = "";
        private static string ClientSecret = "";
        private static string RedirectUri = "http://localhost";
        private static string AccessToken = "";
        private static string RefreshToken = "";

        private static bool Connected = false;
        private static bool Muted = false;
        private static bool Deafened = false;
        private static string ChannelId = "";
        private static string ChannelName = "";
        private static string GuildId = "";
        private static string GuildName = "";
        private static int InputVolume = 100;
        private static int OutputVolume = 100;
        private static bool NoiseSuppression = true;
        private static readonly List<VoiceParticipant> Participants = new List<VoiceParticipant>();
        private static string SubscribedChannelId = "";
        private static int NonceCounter = 1;

        public static bool IsConnected
        {
            get { lock (StateLock) { return Connected; } }
        }

        public static int CurrentInputVolume
        {
            get { lock (StateLock) { return InputVolume; } }
        }

        public static int CurrentOutputVolume
        {
            get { lock (StateLock) { return OutputVolume; } }
        }

        public static bool CurrentNoiseSuppression
        {
            get { lock (StateLock) { return NoiseSuppression; } }
        }

        private static string ConfigPath
        {
            get { return Path.Combine(Program.BaseDir, "discord.json"); }
        }

        private static string MatchStr(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return "";
            string v = JsonMini.ExtractString(json, key);
            return v ?? "";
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

        private static string ExtractJsonObject(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return null;
            string needle = "\"" + key + "\"";
            int idx = 0;
            while (idx < json.Length)
            {
                int pos = json.IndexOf(needle, idx, StringComparison.OrdinalIgnoreCase);
                if (pos < 0) return null;
                int p = pos + needle.Length;
                while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                if (p < json.Length && json[p] == ':')
                {
                    p++;
                    while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                    if (p < json.Length && json[p] == '{')
                    {
                        int end = FindBalancedEnd(json, p, '{', '}');
                        if (end > p) return json.Substring(p, end - p + 1);
                    }
                    return null;
                }
                idx = pos + needle.Length;
            }
            return null;
        }

        private static string ExtractJsonArray(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return null;
            string needle = "\"" + key + "\"";
            int idx = 0;
            while (idx < json.Length)
            {
                int pos = json.IndexOf(needle, idx, StringComparison.OrdinalIgnoreCase);
                if (pos < 0) return null;
                int p = pos + needle.Length;
                while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                if (p < json.Length && json[p] == ':')
                {
                    p++;
                    while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                    if (p < json.Length && json[p] == '[')
                    {
                        int end = FindBalancedEnd(json, p, '[', ']');
                        if (end > p) return json.Substring(p, end - p + 1);
                    }
                    return null;
                }
                idx = pos + needle.Length;
            }
            return null;
        }

        private static List<string> SplitTopLevelObjects(string arrayJson)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(arrayJson)) return list;
            int i = 0;
            while (i < arrayJson.Length)
            {
                int start = arrayJson.IndexOf('{', i);
                if (start < 0) break;
                int end = FindBalancedEnd(arrayJson, start, '{', '}');
                if (end < 0) break;
                list.Add(arrayJson.Substring(start, end - start + 1));
                i = end + 1;
            }
            return list;
        }

        private static bool LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return false;
                string txt = File.ReadAllText(ConfigPath, Encoding.UTF8);
                ClientId = MatchStr(txt, "clientId");
                ClientSecret = MatchStr(txt, "clientSecret");
                string r = MatchStr(txt, "redirectUri");
                if (!string.IsNullOrEmpty(r)) RedirectUri = r;
                AccessToken = MatchStr(txt, "accessToken");
                RefreshToken = MatchStr(txt, "refreshToken");
                return !string.IsNullOrEmpty(ClientId) && !string.IsNullOrEmpty(ClientSecret);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("DiscordRpcManager.LoadConfig", ex);
                return false;
            }
        }

        private static void SaveConfig()
        {
            lock (ConfigSaveLock)
            {
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\r\n");
                    sb.Append("  \"clientId\": \"").Append(Program.Esc(ClientId)).Append("\",\r\n");
                    sb.Append("  \"clientSecret\": \"").Append(Program.Esc(ClientSecret)).Append("\",\r\n");
                    sb.Append("  \"redirectUri\": \"").Append(Program.Esc(RedirectUri)).Append("\",\r\n");
                    sb.Append("  \"accessToken\": \"").Append(Program.Esc(AccessToken)).Append("\",\r\n");
                    sb.Append("  \"refreshToken\": \"").Append(Program.Esc(RefreshToken)).Append("\"\r\n");
                    sb.Append("}\r\n");
                    Program.WriteFileAtomically(ConfigPath, sb.ToString());
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("DiscordRpcManager.SaveConfig", ex);
                }
            }
        }

        private static void ResetVoiceStateLocked()
        {
            ChannelId = "";
            ChannelName = "";
            GuildId = "";
            GuildName = "";
            SubscribedChannelId = "";
            Participants.Clear();
        }

        private static bool SendFrame(int opcode, string json)
        {
            lock (PipeLock)
            {
                if (Pipe == null || !Pipe.IsConnected) return false;
                byte[] payload = Encoding.UTF8.GetBytes(json);
                byte[] header = new byte[8];
                System.Buffer.BlockCopy(BitConverter.GetBytes(opcode), 0, header, 0, 4);
                System.Buffer.BlockCopy(BitConverter.GetBytes(payload.Length), 0, header, 4, 4);
                Pipe.Write(header, 0, 8);
                Pipe.Write(payload, 0, payload.Length);
                Pipe.Flush();
                return true;
            }
        }

        private static void SafeSendCommand(string json)
        {
            try { SendFrame(1, json); } catch { }
        }

        private static bool ReadExact(Stream s, byte[] buf, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int n = s.Read(buf, offset, count - offset);
                if (n <= 0) return false;
                offset += n;
            }
            return true;
        }

        private static bool ReadFrame(out int opcode, out string json)
        {
            opcode = 0;
            json = "";
            if (Pipe == null || !Pipe.IsConnected) return false;
            byte[] header = new byte[8];
            if (!ReadExact(Pipe, header, 8)) return false;
            opcode = BitConverter.ToInt32(header, 0);
            int len = BitConverter.ToInt32(header, 4);
            if (len < 0 || len > 1048576) return false;
            byte[] payload = new byte[len];
            if (len > 0 && !ReadExact(Pipe, payload, len)) return false;
            json = Encoding.UTF8.GetString(payload);
            return true;
        }

        private static bool ExchangeToken(string grantType, string paramName, string paramVal, out bool authRejected)
        {
            authRejected = false;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                using (WebClient wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.ContentType] = "application/x-www-form-urlencoded";
                    string body =
                        "client_id=" + Uri.EscapeDataString(ClientId) +
                        "&client_secret=" + Uri.EscapeDataString(ClientSecret) +
                        "&grant_type=" + Uri.EscapeDataString(grantType) +
                        "&" + paramName + "=" + Uri.EscapeDataString(paramVal) +
                        "&redirect_uri=" + Uri.EscapeDataString(RedirectUri);
                    string resp = wc.UploadString("https://discord.com/api/oauth2/token", "POST", body);
                    string acc = MatchStr(resp, "access_token");
                    string refT = MatchStr(resp, "refresh_token");
                    if (!string.IsNullOrEmpty(acc))
                    {
                        AccessToken = acc;
                        if (!string.IsNullOrEmpty(refT)) RefreshToken = refT;
                        SaveConfig();
                        return true;
                    }
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse hresp = wex.Response as HttpWebResponse;
                if (hresp != null && (hresp.StatusCode == HttpStatusCode.BadRequest || hresp.StatusCode == HttpStatusCode.Unauthorized))
                {
                    authRejected = true;
                }
                AppLogger.LogError("DiscordRpcManager.ExchangeToken", wex);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("DiscordRpcManager.ExchangeToken", ex);
            }
            return false;
        }

        private static int ExtractJsonRoundedInt(string json, string key, int defaultValue)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return defaultValue;
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
            if (!m.Success) return defaultValue;
            double d;
            if (double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))
            {
                return (int)Math.Round(d);
            }
            return defaultValue;
        }

        private static bool HasJsonKey(string json, string key)
        {
            return JsonMini.HasTopLevelKey(json, key);
        }

        private static int Clamp(int val, int min, int max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        private static void ParseVoiceSettings(string json)
        {
            string dataObj = ExtractJsonObject(json, "data") ?? json;
            Match mm = Regex.Match(dataObj, "\"mute\"\\s*:\\s*(true|false)");
            Match md = Regex.Match(dataObj, "\"deaf\"\\s*:\\s*(true|false)");
            string modeObj = ExtractJsonObject(dataObj, "mode");
            string modeType = "";
            if (!string.IsNullOrEmpty(modeObj))
            {
                modeType = MatchStr(modeObj, "type");
                if (modeType != "VOICE_ACTIVITY" && modeType != "PUSH_TO_TALK") modeType = "";
            }

            string inputObj = ExtractJsonObject(dataObj, "input");
            bool hasInVol = !string.IsNullOrEmpty(inputObj) && HasJsonKey(inputObj, "volume");
            int inVol = hasInVol ? Clamp(ExtractJsonRoundedInt(inputObj, "volume", InputVolume), 0, 100) : InputVolume;

            string outputObj = ExtractJsonObject(dataObj, "output");
            bool hasOutVol = !string.IsNullOrEmpty(outputObj) && HasJsonKey(outputObj, "volume");
            int outVol = hasOutVol ? Clamp(ExtractJsonRoundedInt(outputObj, "volume", OutputVolume), 0, 200) : OutputVolume;

            bool hasNoise = HasJsonKey(dataObj, "noise_suppression");
            bool noiseVal = hasNoise ? JsonMini.ExtractBool(dataObj, "noise_suppression", NoiseSuppression) : NoiseSuppression;

            if (mm.Success || md.Success || !string.IsNullOrEmpty(modeType) || hasInVol || hasOutVol || hasNoise)
            {
                lock (StateLock)
                {
                    if (mm.Success) Muted = (mm.Groups[1].Value == "true");
                    if (md.Success) Deafened = (md.Groups[1].Value == "true");
                    if (hasInVol) InputVolume = inVol;
                    if (hasOutVol) OutputVolume = outVol;
                    if (hasNoise) NoiseSuppression = noiseVal;
                }
            }
        }

        private static VoiceParticipant ParseVoiceStateEntry(string vsJson)
        {
            string userObj = ExtractJsonObject(vsJson, "user");
            string userId = !string.IsNullOrEmpty(userObj) ? MatchStr(userObj, "id") : MatchStr(vsJson, "user_id");
            if (string.IsNullOrEmpty(userId)) return null;

            string nick = MatchStr(vsJson, "nick");
            string globalName = !string.IsNullOrEmpty(userObj) ? MatchStr(userObj, "global_name") : "";
            string username = !string.IsNullOrEmpty(userObj) ? MatchStr(userObj, "username") : "";
            string displayName = !string.IsNullOrEmpty(nick) ? nick : (!string.IsNullOrEmpty(globalName) ? globalName : username);
            if (string.IsNullOrEmpty(displayName)) displayName = "Usuario";

            string avatarHash = !string.IsNullOrEmpty(userObj) ? MatchStr(userObj, "avatar") : "";
            string avatarUrl = "";
            if (!string.IsNullOrEmpty(avatarHash) && !string.Equals(avatarHash, "null", StringComparison.OrdinalIgnoreCase))
            {
                string ext = avatarHash.StartsWith("a_", StringComparison.Ordinal) ? "gif" : "png";
                avatarUrl = "https://cdn.discordapp.com/avatars/" + userId + "/" + avatarHash + "." + ext + "?size=64";
            }

            string stateObj = JsonMini.ExtractObject(vsJson, "voice_state") ?? vsJson;
            VoiceParticipant vp = new VoiceParticipant();
            vp.UserId = userId;
            vp.Username = displayName;
            vp.AvatarUrl = avatarUrl;
            vp.Mute = JsonMini.ExtractBool(stateObj, "mute", false);
            vp.Deaf = JsonMini.ExtractBool(stateObj, "deaf", false);
            vp.SelfMute = JsonMini.ExtractBool(stateObj, "self_mute", false);
            vp.SelfDeaf = JsonMini.ExtractBool(stateObj, "self_deaf", false);
            vp.Volume = Clamp(ExtractJsonRoundedInt(vsJson, "volume", 100), 0, 200);
            // Top-level "mute" outside nested voice_state/user objects represents local mute for this user
            vp.LocalMute = JsonMini.ExtractBool(vsJson, "mute", false);
            vp.Speaking = false;
            return vp;
        }

        private static void SubscribeChannelEvents(string channelId)
        {
            if (string.IsNullOrEmpty(channelId)) return;
            string[] evts = new string[]
            {
                "VOICE_STATE_CREATE",
                "VOICE_STATE_UPDATE",
                "VOICE_STATE_DELETE",
                "SPEAKING_START",
                "SPEAKING_STOP"
            };

            string prevCh;
            lock (StateLock)
            {
                prevCh = SubscribedChannelId;
                if (string.Equals(prevCh, channelId, StringComparison.Ordinal)) return;
                SubscribedChannelId = channelId;
            }

            if (!string.IsNullOrEmpty(prevCh))
            {
                for (int i = 0; i < evts.Length; i++)
                {
                    SafeSendCommand("{\"cmd\":\"UNSUBSCRIBE\",\"evt\":\"" + evts[i] + "\",\"args\":{\"channel_id\":\"" + Program.Esc(prevCh) + "\"},\"nonce\":\"unsub_" + Interlocked.Increment(ref NonceCounter) + "\"}");
                }
            }

            for (int i = 0; i < evts.Length; i++)
            {
                SafeSendCommand("{\"cmd\":\"SUBSCRIBE\",\"evt\":\"" + evts[i] + "\",\"args\":{\"channel_id\":\"" + Program.Esc(channelId) + "\"},\"nonce\":\"sub_" + Interlocked.Increment(ref NonceCounter) + "\"}");
            }
        }

        private static void HandleSelectedVoiceChannelData(string json)
        {
            if (json.Contains("\"evt\":\"ERROR\"")) return;
            string dataObj = ExtractJsonObject(json, "data");
            if (string.IsNullOrEmpty(dataObj))
            {
                lock (StateLock) { ResetVoiceStateLocked(); }
                return;
            }

            string chId = MatchStr(dataObj, "id");
            if (string.IsNullOrEmpty(chId))
            {
                lock (StateLock) { ResetVoiceStateLocked(); }
                return;
            }

            string chName = MatchStr(dataObj, "name");
            string guildId = MatchStr(dataObj, "guild_id");
            string knownGuildName = GetCachedGuildName(guildId);
            string vsArr = ExtractJsonArray(dataObj, "voice_states");

            List<VoiceParticipant> parsed = new List<VoiceParticipant>();
            if (!string.IsNullOrEmpty(vsArr))
            {
                List<string> objs = SplitTopLevelObjects(vsArr);
                for (int i = 0; i < objs.Count; i++)
                {
                    VoiceParticipant vp = ParseVoiceStateEntry(objs[i]);
                    if (vp != null) parsed.Add(vp);
                }
            }

            lock (StateLock)
            {
                bool sameChannel = string.Equals(ChannelId, chId, StringComparison.Ordinal);
                Dictionary<string, bool> prevSpeaking = new Dictionary<string, bool>(StringComparer.Ordinal);
                if (sameChannel)
                {
                    for (int i = 0; i < Participants.Count; i++)
                    {
                        if (Participants[i].Speaking) prevSpeaking[Participants[i].UserId] = true;
                    }
                }
                ChannelId = chId;
                ChannelName = !string.IsNullOrEmpty(chName) ? chName : (sameChannel ? ChannelName : "Canal de voz");
                GuildId = guildId;
                if (!string.IsNullOrEmpty(knownGuildName)) GuildName = knownGuildName;
                else if (!sameChannel) GuildName = "";
                if (parsed.Count > 0 || !sameChannel)
                {
                    Participants.Clear();
                    for (int i = 0; i < parsed.Count; i++)
                    {
                        if (prevSpeaking.ContainsKey(parsed[i].UserId)) parsed[i].Speaking = true;
                        Participants.Add(parsed[i]);
                    }
                }
            }

            SubscribeChannelEvents(chId);
            UpsertFrequentChannel(chId, chName, guildId, knownGuildName);
            if (!string.IsNullOrEmpty(guildId) && string.IsNullOrEmpty(knownGuildName))
            {
                SafeSendCommand("{\"cmd\":\"GET_GUILD\",\"args\":{\"guild_id\":\"" + Program.Esc(guildId) + "\",\"timeout\":10},\"nonce\":\"gg_" + Interlocked.Increment(ref NonceCounter) + "\"}");
            }
        }

        private static void HandleVoiceChannelSelect(string json)
        {
            string dataObj = ExtractJsonObject(json, "data");
            if (string.IsNullOrEmpty(dataObj)) return;
            string chId = MatchStr(dataObj, "channel_id");
            if (string.IsNullOrEmpty(chId))
            {
                lock (StateLock) { ResetVoiceStateLocked(); }
                return;
            }
            string guildId = MatchStr(dataObj, "guild_id");
            lock (StateLock)
            {
                if (!string.Equals(ChannelId, chId, StringComparison.Ordinal))
                {
                    Participants.Clear();
                    ChannelName = "";
                }
                ChannelId = chId;
                GuildId = guildId;
            }
            SafeSendCommand("{\"cmd\":\"GET_SELECTED_VOICE_CHANNEL\",\"args\":{},\"nonce\":\"gvc_" + Interlocked.Increment(ref NonceCounter) + "\"}");
            SubscribeChannelEvents(chId);
        }

        private static void UpsertParticipant(string dataObj)
        {
            VoiceParticipant vp = ParseVoiceStateEntry(dataObj);
            if (vp == null) return;
            lock (StateLock)
            {
                for (int i = 0; i < Participants.Count; i++)
                {
                    if (string.Equals(Participants[i].UserId, vp.UserId, StringComparison.Ordinal))
                    {
                        bool wasSpeaking = Participants[i].Speaking;
                        string oldName = Participants[i].Username;
                        Participants[i].Username = !string.IsNullOrEmpty(vp.Username) ? vp.Username : oldName;
                        if (!string.IsNullOrEmpty(vp.AvatarUrl)) Participants[i].AvatarUrl = vp.AvatarUrl;
                        Participants[i].Mute = vp.Mute;
                        Participants[i].Deaf = vp.Deaf;
                        Participants[i].SelfMute = vp.SelfMute;
                        Participants[i].SelfDeaf = vp.SelfDeaf;
                        if (HasJsonKey(dataObj, "volume")) Participants[i].Volume = vp.Volume;
                        if (JsonMini.HasTopLevelKey(dataObj, "mute")) Participants[i].LocalMute = vp.LocalMute;
                        Participants[i].Speaking = (vp.Mute || vp.Deaf || vp.SelfMute || vp.SelfDeaf || Participants[i].LocalMute) ? false : wasSpeaking;
                        return;
                    }
                }
                Participants.Add(vp);
            }
        }

        private static void RemoveParticipant(string dataObj)
        {
            string userObj = ExtractJsonObject(dataObj, "user");
            string userId = !string.IsNullOrEmpty(userObj) ? MatchStr(userObj, "id") : MatchStr(dataObj, "user_id");
            if (string.IsNullOrEmpty(userId)) return;
            lock (StateLock)
            {
                for (int i = Participants.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(Participants[i].UserId, userId, StringComparison.Ordinal))
                    {
                        Participants.RemoveAt(i);
                    }
                }
            }
        }

        private static void SetParticipantSpeaking(string dataObj, bool speaking)
        {
            string userId = MatchStr(dataObj, "user_id");
            if (string.IsNullOrEmpty(userId)) return;
            lock (StateLock)
            {
                for (int i = 0; i < Participants.Count; i++)
                {
                    if (string.Equals(Participants[i].UserId, userId, StringComparison.Ordinal))
                    {
                        Participants[i].Speaking = speaking;
                        return;
                    }
                }
            }
        }

        private static void RequestAuthorize()
        {
            string nonce = "authz_" + Interlocked.Increment(ref NonceCounter);
            string json = "{\"cmd\":\"AUTHORIZE\",\"args\":{\"client_id\":\"" + Program.Esc(ClientId) + "\",\"scopes\":[\"rpc\"]},\"nonce\":\"" + nonce + "\"}";
            SendFrame(1, json);
        }

        private static void SendAuthenticate()
        {
            string nonce = "auth_" + Interlocked.Increment(ref NonceCounter);
            string json = "{\"cmd\":\"AUTHENTICATE\",\"args\":{\"access_token\":\"" + Program.Esc(AccessToken) + "\"},\"nonce\":\"" + nonce + "\"}";
            SendFrame(1, json);
        }

        private static bool IsDiscordRunning()
        {
            Process[] procs = null;
            try
            {
                procs = Process.GetProcessesByName("Discord");
                return procs != null && procs.Length > 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (procs != null)
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try { if (procs[i] != null) procs[i].Dispose(); } catch { }
                    }
                }
            }
        }

        private static NamedPipeClientStream ConnectPipe()
        {
            if (!IsDiscordRunning()) return null;
            for (int i = 0; i < 10; i++)
            {
                NamedPipeClientStream p = null;
                try
                {
                    p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                    p.Connect(80);
                    return p;
                }
                catch
                {
                    if (p != null) { try { p.Dispose(); } catch { } }
                }
            }
            return null;
        }

        private static string ChannelsPath
        {
            get
            {
                string baseDir = Program.BaseDir;
                if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "discord_channels.json");
            }
        }

        private static long NowMs()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        private static void EnsureFrequentChannelsLoaded()
        {
            lock (FreqLock)
            {
                if (FreqLoaded) return;
                FreqLoaded = true;
                try
                {
                    string path = ChannelsPath;
                    if (!File.Exists(path)) return;
                    string txt = File.ReadAllText(path, Encoding.UTF8);
                    List<string> objs = SplitTopLevelObjects(txt);
                    for (int i = 0; i < objs.Count && FrequentChannels.Count < MaxFrequentChannels; i++)
                    {
                        string o = objs[i];
                        string id = MatchStr(o, "id");
                        string name = MatchStr(o, "name");
                        if (string.IsNullOrEmpty(id)) continue;
                        FrequentChannel fc = new FrequentChannel();
                        fc.Id = id;
                        fc.Name = !string.IsNullOrEmpty(name) ? name : "Canal de voz";
                        fc.GuildId = MatchStr(o, "guildId");
                        fc.GuildName = JsonMini.ExtractString(o, "guildName") ?? "";
                        if (!string.IsNullOrEmpty(fc.GuildId) && !string.IsNullOrEmpty(fc.GuildName))
                        {
                            GuildNames[fc.GuildId] = fc.GuildName;
                        }
                        fc.LastUsedMs = 0;
                        Match mTs = Regex.Match(o, "\"lastUsedMs\"\\s*:\\s*(\\d+)");
                        if (mTs.Success) long.TryParse(mTs.Groups[1].Value, out fc.LastUsedMs);
                        FrequentChannels.Add(fc);
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("DiscordRpcManager.LoadFrequentChannels", ex);
                }
            }
        }

        private static void SaveFrequentChannelsLocked()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("[\r\n");
                for (int i = 0; i < FrequentChannels.Count; i++)
                {
                    FrequentChannel fc = FrequentChannels[i];
                    sb.Append("  {\"id\":\"").Append(Program.Esc(fc.Id))
                      .Append("\",\"name\":\"").Append(Program.Esc(fc.Name))
                      .Append("\",\"guildId\":\"").Append(Program.Esc(fc.GuildId))
                      .Append("\",\"guildName\":\"").Append(Program.Esc(fc.GuildName))
                      .Append("\",\"lastUsedMs\":").Append(fc.LastUsedMs).Append("}");
                    if (i < FrequentChannels.Count - 1) sb.Append(",");
                    sb.Append("\r\n");
                }
                sb.Append("]\r\n");
                Program.WriteFileAtomically(ChannelsPath, sb.ToString());
            }
            catch (Exception ex)
            {
                AppLogger.LogError("DiscordRpcManager.SaveFrequentChannels", ex);
            }
        }

        private static string GetCachedGuildName(string guildId)
        {
            if (string.IsNullOrEmpty(guildId)) return "";
            EnsureFrequentChannelsLoaded();
            lock (FreqLock)
            {
                string gName;
                if (GuildNames.TryGetValue(guildId, out gName) && !string.IsNullOrEmpty(gName)) return gName;
            }
            return "";
        }

        private static void RecordGuildName(string guildId, string guildName)
        {
            if (string.IsNullOrEmpty(guildId) || string.IsNullOrEmpty(guildName)) return;
            EnsureFrequentChannelsLoaded();
            bool freqChanged = false;
            lock (FreqLock)
            {
                GuildNames[guildId] = guildName;
                for (int i = 0; i < FrequentChannels.Count; i++)
                {
                    if (string.Equals(FrequentChannels[i].GuildId, guildId, StringComparison.Ordinal) &&
                        !string.Equals(FrequentChannels[i].GuildName, guildName, StringComparison.Ordinal))
                    {
                        FrequentChannels[i].GuildName = guildName;
                        freqChanged = true;
                    }
                }
                if (freqChanged) SaveFrequentChannelsLocked();
            }
            lock (StateLock)
            {
                if (string.Equals(GuildId, guildId, StringComparison.Ordinal))
                {
                    GuildName = guildName;
                }
            }
        }

        private static void HandleGetGuildsResponse(string json)
        {
            if (json.Contains("\"evt\":\"ERROR\"")) return;
            string dataObj = ExtractJsonObject(json, "data");
            if (string.IsNullOrEmpty(dataObj)) return;
            string arr = ExtractJsonArray(dataObj, "guilds");
            if (string.IsNullOrEmpty(arr)) return;
            List<string> objs = SplitTopLevelObjects(arr);
            EnsureFrequentChannelsLoaded();
            bool freqChanged = false;
            Dictionary<string, string> loaded = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < objs.Count; i++)
            {
                string gid = JsonMini.ExtractString(objs[i], "id") ?? MatchStr(objs[i], "id");
                string gname = JsonMini.ExtractString(objs[i], "name") ?? MatchStr(objs[i], "name");
                if (!string.IsNullOrEmpty(gid) && !string.IsNullOrEmpty(gname))
                {
                    loaded[gid] = gname;
                }
            }
            if (loaded.Count == 0) return;
            lock (FreqLock)
            {
                foreach (KeyValuePair<string, string> kv in loaded)
                {
                    GuildNames[kv.Key] = kv.Value;
                }
                for (int i = 0; i < FrequentChannels.Count; i++)
                {
                    string gname;
                    if (!string.IsNullOrEmpty(FrequentChannels[i].GuildId) &&
                        loaded.TryGetValue(FrequentChannels[i].GuildId, out gname) &&
                        !string.Equals(FrequentChannels[i].GuildName, gname, StringComparison.Ordinal))
                    {
                        FrequentChannels[i].GuildName = gname;
                        freqChanged = true;
                    }
                }
                if (freqChanged) SaveFrequentChannelsLocked();
            }
            lock (StateLock)
            {
                string gname;
                if (!string.IsNullOrEmpty(GuildId) && loaded.TryGetValue(GuildId, out gname))
                {
                    GuildName = gname;
                }
            }
        }

        private static void HandleGetGuildResponse(string json)
        {
            if (json.Contains("\"evt\":\"ERROR\"")) return;
            string dataObj = ExtractJsonObject(json, "data");
            if (string.IsNullOrEmpty(dataObj)) return;
            string gid = JsonMini.ExtractString(dataObj, "id") ?? MatchStr(dataObj, "id");
            string gname = JsonMini.ExtractString(dataObj, "name") ?? MatchStr(dataObj, "name");
            RecordGuildName(gid, gname);
        }

        private static void UpsertFrequentChannel(string id, string name, string guildId, string guildName)
        {
            if (string.IsNullOrEmpty(id)) return;
            EnsureFrequentChannelsLoaded();
            lock (FreqLock)
            {
                string cleanName = !string.IsNullOrEmpty(name) ? name : "Canal de voz";
                string cleanGuildName = guildName ?? "";
                for (int i = FrequentChannels.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(FrequentChannels[i].Id, id, StringComparison.Ordinal))
                    {
                        if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(FrequentChannels[i].Name))
                        {
                            cleanName = FrequentChannels[i].Name;
                        }
                        if (string.IsNullOrEmpty(guildId)) guildId = FrequentChannels[i].GuildId;
                        if (string.IsNullOrEmpty(cleanGuildName) && !string.IsNullOrEmpty(FrequentChannels[i].GuildName))
                        {
                            cleanGuildName = FrequentChannels[i].GuildName;
                        }
                        FrequentChannels.RemoveAt(i);
                    }
                }
                if (string.IsNullOrEmpty(cleanGuildName) && !string.IsNullOrEmpty(guildId))
                {
                    string cached;
                    if (GuildNames.TryGetValue(guildId, out cached)) cleanGuildName = cached;
                }
                FrequentChannel fc = new FrequentChannel();
                fc.Id = id;
                fc.Name = cleanName;
                fc.GuildId = guildId ?? "";
                fc.GuildName = cleanGuildName ?? "";
                fc.LastUsedMs = NowMs();
                FrequentChannels.Insert(0, fc);
                while (FrequentChannels.Count > MaxFrequentChannels) FrequentChannels.RemoveAt(FrequentChannels.Count - 1);
                SaveFrequentChannelsLocked();
            }
        }

        public static bool JoinVoiceChannel(string channelId)
        {
            if (string.IsNullOrEmpty(channelId)) return false;
            bool isConn;
            lock (StateLock) { isConn = Connected; }
            if (!isConn) return false;
            try
            {
                string json = "{\"cmd\":\"SELECT_VOICE_CHANNEL\",\"args\":{\"channel_id\":\"" + Program.Esc(channelId) + "\",\"force\":true},\"nonce\":\"jvc_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                return SendFrame(1, json);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("DiscordRpcManager.JoinVoiceChannel", ex);
                return false;
            }
        }

        public static void RunLoop()
        {
            EnsureFrequentChannelsLoaded();
            while (Program.Running && !LoadConfig())
            {
                Program.ShutdownEvent.WaitOne(10000);
            }
            if (!Program.Running) return;

            while (Program.Running)
            {
                try
                {
                    NamedPipeClientStream p = ConnectPipe();
                    if (p == null)
                    {
                        lock (StateLock) { Connected = false; Muted = false; Deafened = false; ResetVoiceStateLocked(); }
                        Thread.Sleep(3000);
                        continue;
                    }

                    lock (PipeLock) { Pipe = p; }

                    // Step 1: Handshake
                    SendFrame(0, "{\"v\":1,\"client_id\":\"" + Program.Esc(ClientId) + "\"}");

                    bool authStarted = false;
                    while (Program.Running && p.IsConnected)
                    {
                        int op;
                        string msg;
                        if (!ReadFrame(out op, out msg)) break;

                        if (op == 3) // PING
                        {
                            SendFrame(4, msg);
                            continue;
                        }
                        if (op == 2) break; // CLOSE

                        if (!authStarted && msg.Contains("\"READY\""))
                        {
                            authStarted = true;
                            if (!string.IsNullOrEmpty(AccessToken))
                            {
                                SendAuthenticate();
                            }
                            else
                            {
                                RequestAuthorize();
                            }
                            continue;
                        }

                        if (msg.Contains("\"cmd\":\"AUTHORIZE\""))
                        {
                            if (msg.Contains("\"evt\":\"ERROR\""))
                            {
                                // User declined or error; wait before retry
                                Thread.Sleep(15000);
                                break;
                            }
                            string authData = ExtractJsonObject(msg, "data") ?? msg;
                            string code = MatchStr(authData, "code");
                            bool authRejected;
                            if (!string.IsNullOrEmpty(code) && ExchangeToken("authorization_code", "code", code, out authRejected))
                            {
                                SendAuthenticate();
                            }
                            continue;
                        }

                        if (msg.Contains("\"cmd\":\"AUTHENTICATE\""))
                        {
                            if (msg.Contains("\"evt\":\"ERROR\""))
                            {
                                // Access token expired -> try refresh token; only clear tokens on explicit 400/401 rejection
                                bool refreshRejected = false;
                                if (!string.IsNullOrEmpty(RefreshToken) && ExchangeToken("refresh_token", "refresh_token", RefreshToken, out refreshRejected))
                                {
                                    SendAuthenticate();
                                }
                                else if (string.IsNullOrEmpty(RefreshToken) || refreshRejected)
                                {
                                    AccessToken = "";
                                    RefreshToken = "";
                                    SaveConfig();
                                    RequestAuthorize();
                                }
                                else
                                {
                                    Thread.Sleep(5000);
                                    break;
                                }
                            }
                            else
                            {
                                lock (StateLock) { Connected = true; ResetVoiceStateLocked(); }
                                SafeSendCommand("{\"cmd\":\"GET_VOICE_SETTINGS\",\"args\":{},\"nonce\":\"vs_" + Interlocked.Increment(ref NonceCounter) + "\"}");
                                SafeSendCommand("{\"cmd\":\"SUBSCRIBE\",\"evt\":\"VOICE_SETTINGS_UPDATE\",\"args\":{},\"nonce\":\"sub_" + Interlocked.Increment(ref NonceCounter) + "\"}");
                                SafeSendCommand("{\"cmd\":\"GET_GUILDS\",\"args\":{},\"nonce\":\"guilds_" + Interlocked.Increment(ref NonceCounter) + "\"}");
                                SafeSendCommand("{\"cmd\":\"GET_SELECTED_VOICE_CHANNEL\",\"args\":{},\"nonce\":\"gvc_" + Interlocked.Increment(ref NonceCounter) + "\"}");
                                SafeSendCommand("{\"cmd\":\"SUBSCRIBE\",\"evt\":\"VOICE_CHANNEL_SELECT\",\"args\":{},\"nonce\":\"sub_" + Interlocked.Increment(ref NonceCounter) + "\"}");
                            }
                            continue;
                        }

                        if (msg.Contains("\"cmd\":\"GET_GUILDS\""))
                        {
                            HandleGetGuildsResponse(msg);
                            continue;
                        }

                        if (msg.Contains("\"cmd\":\"GET_GUILD\""))
                        {
                            HandleGetGuildResponse(msg);
                            continue;
                        }

                        if (msg.Contains("\"cmd\":\"GET_SELECTED_VOICE_CHANNEL\""))
                        {
                            HandleSelectedVoiceChannelData(msg);
                            continue;
                        }

                        if (msg.Contains("\"evt\":\"VOICE_CHANNEL_SELECT\""))
                        {
                            HandleVoiceChannelSelect(msg);
                            continue;
                        }

                        if (msg.Contains("\"evt\":\"VOICE_STATE_CREATE\"") || msg.Contains("\"evt\":\"VOICE_STATE_UPDATE\""))
                        {
                            string dataObj = ExtractJsonObject(msg, "data");
                            if (!string.IsNullOrEmpty(dataObj)) UpsertParticipant(dataObj);
                            continue;
                        }

                        if (msg.Contains("\"evt\":\"VOICE_STATE_DELETE\""))
                        {
                            string dataObj = ExtractJsonObject(msg, "data");
                            if (!string.IsNullOrEmpty(dataObj)) RemoveParticipant(dataObj);
                            continue;
                        }

                        if (msg.Contains("\"evt\":\"SPEAKING_START\""))
                        {
                            string dataObj = ExtractJsonObject(msg, "data");
                            if (!string.IsNullOrEmpty(dataObj)) SetParticipantSpeaking(dataObj, true);
                            continue;
                        }

                        if (msg.Contains("\"evt\":\"SPEAKING_STOP\""))
                        {
                            string dataObj = ExtractJsonObject(msg, "data");
                            if (!string.IsNullOrEmpty(dataObj)) SetParticipantSpeaking(dataObj, false);
                            continue;
                        }

                        if (msg.Contains("VOICE_SETTINGS"))
                        {
                            ParseVoiceSettings(msg);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("DiscordRpcManager.RunLoop", ex);
                }
                finally
                {
                    lock (StateLock) { Connected = false; Muted = false; Deafened = false; ResetVoiceStateLocked(); }
                    lock (PipeLock)
                    {
                        try { if (Pipe != null) Pipe.Dispose(); } catch { }
                        Pipe = null;
                    }
                }

                if (Program.Running) Thread.Sleep(3000);
            }
        }

        public static bool ToggleMute()
        {
            bool prevMuted;
            bool prevDeafened;
            bool target;
            lock (StateLock)
            {
                if (!Connected) return Muted;
                prevMuted = Muted;
                prevDeafened = Deafened;
                target = !Muted;
                Muted = target;
                if (!target) Deafened = false; // unmuting also undeafens in Discord
            }
            bool sent = false;
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"mute\":" + (target ? "true" : "false") + "},\"nonce\":\"sm_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                sent = SendFrame(1, json);
            }
            catch { sent = false; }
            if (!sent)
            {
                lock (StateLock)
                {
                    Muted = prevMuted;
                    Deafened = prevDeafened;
                }
                return prevMuted;
            }
            return target;
        }

        public static bool ToggleDeafen()
        {
            bool prevMuted;
            bool prevDeafened;
            bool target;
            lock (StateLock)
            {
                if (!Connected) return Deafened;
                prevMuted = Muted;
                prevDeafened = Deafened;
                target = !Deafened;
                Deafened = target;
                if (target) Muted = true; // deafening also mutes in Discord
            }
            bool sent = false;
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"deaf\":" + (target ? "true" : "false") + "},\"nonce\":\"sd_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                sent = SendFrame(1, json);
            }
            catch { sent = false; }
            if (!sent)
            {
                lock (StateLock)
                {
                    Muted = prevMuted;
                    Deafened = prevDeafened;
                }
                return prevDeafened;
            }
            return target;
        }

        public static bool LeaveVoiceChannel()
        {
            bool isConn;
            lock (StateLock)
            {
                isConn = Connected;
            }
            if (!isConn) return false;
            try
            {
                string json = "{\"cmd\":\"SELECT_VOICE_CHANNEL\",\"args\":{\"channel_id\":null,\"force\":true},\"nonce\":\"lvc_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                if (!SendFrame(1, json)) return false;
                lock (StateLock)
                {
                    ResetVoiceStateLocked();
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.LogError("DiscordRpcManager.LeaveVoiceChannel", ex);
                return false;
            }
        }

        public static bool SetInputVolume(int vol)
        {
            int clamped = Clamp(vol, 0, 100);
            int prev;
            lock (StateLock)
            {
                if (!Connected) return false;
                prev = InputVolume;
                InputVolume = clamped;
            }
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"input\":{\"volume\":" + clamped + "}},\"nonce\":\"iv_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                if (!SendFrame(1, json))
                {
                    lock (StateLock) { InputVolume = prev; }
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                lock (StateLock) { InputVolume = prev; }
                AppLogger.LogError("DiscordRpcManager.SetInputVolume", ex);
                return false;
            }
        }

        public static bool SetOutputVolume(int vol)
        {
            int clamped = Clamp(vol, 0, 200);
            int prev;
            lock (StateLock)
            {
                if (!Connected) return false;
                prev = OutputVolume;
                OutputVolume = clamped;
            }
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"output\":{\"volume\":" + clamped + "}},\"nonce\":\"ov_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                if (!SendFrame(1, json))
                {
                    lock (StateLock) { OutputVolume = prev; }
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                lock (StateLock) { OutputVolume = prev; }
                AppLogger.LogError("DiscordRpcManager.SetOutputVolume", ex);
                return false;
            }
        }

        public static bool ToggleNoiseSuppression()
        {
            bool prev;
            bool target;
            lock (StateLock)
            {
                if (!Connected) return false;
                prev = NoiseSuppression;
                target = !NoiseSuppression;
                NoiseSuppression = target;
            }
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"noise_suppression\":" + (target ? "true" : "false") + "},\"nonce\":\"ns_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                if (!SendFrame(1, json))
                {
                    lock (StateLock) { NoiseSuppression = prev; }
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                lock (StateLock) { NoiseSuppression = prev; }
                AppLogger.LogError("DiscordRpcManager.ToggleNoiseSuppression", ex);
                return false;
            }
        }

        public static bool SetUserVoice(string userId, int volume, bool mute)
        {
            if (string.IsNullOrEmpty(userId)) return false;
            int clamped = Clamp(volume, 0, 200);
            bool foundParticipant = false;
            int prevVol = 100;
            bool prevMute = false;
            bool prevSpeaking = false;
            lock (StateLock)
            {
                if (!Connected) return false;
                for (int i = 0; i < Participants.Count; i++)
                {
                    if (string.Equals(Participants[i].UserId, userId, StringComparison.Ordinal))
                    {
                        foundParticipant = true;
                        prevVol = Participants[i].Volume;
                        prevMute = Participants[i].LocalMute;
                        prevSpeaking = Participants[i].Speaking;
                        Participants[i].Volume = clamped;
                        Participants[i].LocalMute = mute;
                        if (mute) Participants[i].Speaking = false;
                        break;
                    }
                }
            }
            bool sent = false;
            try
            {
                string json = "{\"cmd\":\"SET_USER_VOICE_SETTINGS\",\"args\":{\"user_id\":\"" + Program.Esc(userId) +
                              "\",\"volume\":" + clamped + ",\"mute\":" + (mute ? "true" : "false") +
                              "},\"nonce\":\"uv_" + Interlocked.Increment(ref NonceCounter) + "\"}";
                sent = SendFrame(1, json);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("DiscordRpcManager.SetUserVoice", ex);
                sent = false;
            }
            if (!sent && foundParticipant)
            {
                lock (StateLock)
                {
                    for (int i = 0; i < Participants.Count; i++)
                    {
                        if (string.Equals(Participants[i].UserId, userId, StringComparison.Ordinal))
                        {
                            Participants[i].Volume = prevVol;
                            Participants[i].LocalMute = prevMute;
                            Participants[i].Speaking = prevSpeaking;
                            break;
                        }
                    }
                }
            }
            return sent;
        }

        public static string BuildJson()
        {
            EnsureFrequentChannelsLoaded();
            string freqJson;
            lock (FreqLock)
            {
                StringBuilder fsb = new StringBuilder();
                fsb.Append("[");
                for (int i = 0; i < FrequentChannels.Count; i++)
                {
                    FrequentChannel fc = FrequentChannels[i];
                    if (i > 0) fsb.Append(",");
                    string gName = fc.GuildName;
                    if (string.IsNullOrEmpty(gName) && !string.IsNullOrEmpty(fc.GuildId))
                    {
                        string cached;
                        if (GuildNames.TryGetValue(fc.GuildId, out cached)) gName = cached;
                    }
                    fsb.Append("{\"id\":\"").Append(Program.Esc(fc.Id))
                       .Append("\",\"name\":\"").Append(Program.Esc(fc.Name))
                       .Append("\",\"guildId\":\"").Append(Program.Esc(fc.GuildId))
                       .Append("\",\"guildName\":\"").Append(Program.Esc(gName ?? ""))
                       .Append("\"}");
                }
                fsb.Append("]");
                freqJson = fsb.ToString();
            }

            lock (StateLock)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("{");
                sb.Append("\"connected\":").Append(Connected ? "true" : "false").Append(",");
                sb.Append("\"muted\":").Append(Muted ? "true" : "false").Append(",");
                sb.Append("\"deafened\":").Append(Deafened ? "true" : "false").Append(",");
                sb.Append("\"channelId\":\"").Append(Program.Esc(ChannelId)).Append("\",");
                sb.Append("\"channelName\":\"").Append(Program.Esc(ChannelName)).Append("\",");
                sb.Append("\"guildId\":\"").Append(Program.Esc(GuildId)).Append("\",");
                sb.Append("\"guildName\":\"").Append(Program.Esc(GuildName)).Append("\",");
                sb.Append("\"inputVolume\":").Append(InputVolume).Append(",");
                sb.Append("\"outputVolume\":").Append(OutputVolume).Append(",");
                sb.Append("\"noiseSuppression\":").Append(NoiseSuppression ? "true" : "false").Append(",");
                sb.Append("\"frequentChannels\":").Append(freqJson).Append(",");
                sb.Append("\"participants\":[");
                for (int i = 0; i < Participants.Count; i++)
                {
                    VoiceParticipant vp = Participants[i];
                    if (i > 0) sb.Append(",");
                    bool isMuted = vp.Mute || vp.SelfMute;
                    bool isDeaf = vp.Deaf || vp.SelfDeaf;
                    sb.Append("{\"id\":\"").Append(Program.Esc(vp.UserId))
                      .Append("\",\"name\":\"").Append(Program.Esc(vp.Username))
                      .Append("\",\"avatar\":\"").Append(Program.Esc(vp.AvatarUrl))
                      .Append("\",\"speaking\":").Append((vp.Speaking && !isMuted && !isDeaf && !vp.LocalMute) ? "true" : "false")
                      .Append(",\"muted\":").Append(isMuted ? "true" : "false")
                      .Append(",\"deafened\":").Append(isDeaf ? "true" : "false")
                      .Append(",\"volume\":").Append(vp.Volume)
                      .Append(",\"localMute\":").Append(vp.LocalMute ? "true" : "false")
                      .Append("}");
                }
                sb.Append("]}");
                return sb.ToString();
            }
        }
    }
}
