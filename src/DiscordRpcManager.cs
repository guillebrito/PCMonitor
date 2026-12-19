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
    // ==================== DISCORD LOCAL RPC (IPC NAMED PIPE) ====================
    static class DiscordRpcManager
    {
        private static readonly object PipeLock = new object();
        private static readonly object StateLock = new object();
        private static NamedPipeClientStream Pipe;

        private static string ClientId = "";
        private static string ClientSecret = "";
        private static string RedirectUri = "http://localhost";
        private static string AccessToken = "";
        private static string RefreshToken = "";

        private static bool Connected = false;
        private static bool Muted = false;
        private static bool Deafened = false;
        private static int NonceCounter = 1;

        public static bool IsConnected
        {
            get { lock (StateLock) { return Connected; } }
        }

        private static string ConfigPath
        {
            get { return Path.Combine(Program.BaseDir, "discord.json"); }
        }

        private static string MatchStr(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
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
            catch { return false; }
        }

        private static void SaveConfig()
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
                File.WriteAllText(ConfigPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static void SendFrame(int opcode, string json)
        {
            lock (PipeLock)
            {
                if (Pipe == null || !Pipe.IsConnected) return;
                byte[] payload = Encoding.UTF8.GetBytes(json);
                byte[] header = new byte[8];
                System.Buffer.BlockCopy(BitConverter.GetBytes(opcode), 0, header, 0, 4);
                System.Buffer.BlockCopy(BitConverter.GetBytes(payload.Length), 0, header, 4, 4);
                Pipe.Write(header, 0, 8);
                Pipe.Write(payload, 0, payload.Length);
                Pipe.Flush();
            }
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

        private static bool ExchangeToken(string grantType, string paramName, string paramVal)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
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
            catch { }
            return false;
        }

        private static void ParseVoiceSettings(string json)
        {
            Match mm = Regex.Match(json, "\"mute\"\\s*:\\s*(true|false)");
            Match md = Regex.Match(json, "\"deaf\"\\s*:\\s*(true|false)");
            if (mm.Success || md.Success)
            {
                lock (StateLock)
                {
                    if (mm.Success) Muted = (mm.Groups[1].Value == "true");
                    if (md.Success) Deafened = (md.Groups[1].Value == "true");
                }
            }
        }

        private static void RequestAuthorize()
        {
            string nonce = "authz_" + (NonceCounter++);
            string json = "{\"cmd\":\"AUTHORIZE\",\"args\":{\"client_id\":\"" + ClientId + "\",\"scopes\":[\"rpc\"]},\"nonce\":\"" + nonce + "\"}";
            SendFrame(1, json);
        }

        private static void SendAuthenticate()
        {
            string nonce = "auth_" + (NonceCounter++);
            string json = "{\"cmd\":\"AUTHENTICATE\",\"args\":{\"access_token\":\"" + AccessToken + "\"},\"nonce\":\"" + nonce + "\"}";
            SendFrame(1, json);
        }

        private static NamedPipeClientStream ConnectPipe()
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    NamedPipeClientStream p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                    p.Connect(300);
                    return p;
                }
                catch { }
            }
            return null;
        }

        public static void RunLoop()
        {
            if (!LoadConfig()) return;

            while (Program.Running)
            {
                try
                {
                    NamedPipeClientStream p = ConnectPipe();
                    if (p == null)
                    {
                        lock (StateLock) { Connected = false; Muted = false; Deafened = false; }
                        Thread.Sleep(3000);
                        continue;
                    }

                    lock (PipeLock) { Pipe = p; }

                    // Step 1: Handshake
                    SendFrame(0, "{\"v\":1,\"client_id\":\"" + ClientId + "\"}");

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
                            string code = MatchStr(msg, "code");
                            if (!string.IsNullOrEmpty(code) && ExchangeToken("authorization_code", "code", code))
                            {
                                SendAuthenticate();
                            }
                            continue;
                        }

                        if (msg.Contains("\"cmd\":\"AUTHENTICATE\""))
                        {
                            if (msg.Contains("\"evt\":\"ERROR\""))
                            {
                                // Access token expired -> try refresh token, else re-authorize
                                if (!string.IsNullOrEmpty(RefreshToken) && ExchangeToken("refresh_token", "refresh_token", RefreshToken))
                                {
                                    SendAuthenticate();
                                }
                                else
                                {
                                    AccessToken = "";
                                    RefreshToken = "";
                                    SaveConfig();
                                    RequestAuthorize();
                                }
                            }
                            else
                            {
                                lock (StateLock) { Connected = true; }
                                SendFrame(1, "{\"cmd\":\"GET_VOICE_SETTINGS\",\"args\":{},\"nonce\":\"vs_" + (NonceCounter++) + "\"}");
                                SendFrame(1, "{\"cmd\":\"SUBSCRIBE\",\"evt\":\"VOICE_SETTINGS_UPDATE\",\"args\":{},\"nonce\":\"sub_" + (NonceCounter++) + "\"}");
                            }
                            continue;
                        }

                        if (msg.Contains("VOICE_SETTINGS"))
                        {
                            ParseVoiceSettings(msg);
                        }
                    }
                }
                catch { }
                finally
                {
                    lock (StateLock) { Connected = false; Muted = false; Deafened = false; }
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
            bool target;
            lock (StateLock)
            {
                target = !Muted;
                Muted = target;
                if (!target) Deafened = false; // unmuting also undeafens in Discord
            }
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"mute\":" + (target ? "true" : "false") + "},\"nonce\":\"sm_" + (NonceCounter++) + "\"}";
                SendFrame(1, json);
            }
            catch { }
            return target;
        }

        public static bool ToggleDeafen()
        {
            bool target;
            lock (StateLock)
            {
                target = !Deafened;
                Deafened = target;
                if (target) Muted = true; // deafening also mutes in Discord
            }
            try
            {
                string json = "{\"cmd\":\"SET_VOICE_SETTINGS\",\"args\":{\"deaf\":" + (target ? "true" : "false") + "},\"nonce\":\"sd_" + (NonceCounter++) + "\"}";
                SendFrame(1, json);
            }
            catch { }
            return target;
        }

        public static string BuildJson()
        {
            lock (StateLock)
            {
                return "{\"connected\":" + (Connected ? "true" : "false") +
                       ",\"muted\":" + (Muted ? "true" : "false") +
                       ",\"deafened\":" + (Deafened ? "true" : "false") + "}";
            }
        }
    }
}
