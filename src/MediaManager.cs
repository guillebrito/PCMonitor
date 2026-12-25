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
    // ==================== WINDOWS SMTC MEDIA MANAGER ====================
    static class MediaManager
    {
        private static readonly object LockObj = new object();
        private static readonly object ManagerLock = new object();
        private static GlobalSystemMediaTransportControlsSessionManager Manager;
        private static string Title = "";
        private static string Artist = "";
        private static string SourceName = "";
        private static bool Playing = false;
        private static bool HasSession = false;
        private static double PositionSec = 0;
        private static double DurationSec = 0;
        private static DateTime LastTimelineUtc = DateTime.UtcNow;
        private static string LastTrackKey = "";
        private static int CoverVersion = 0;
        private static byte[] CoverBytes = null;
        private static string CoverMime = "image/jpeg";

        private static T AwaitOp<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            if (op == null) return default(T);
            object sync = new object();
            bool done = false;
            bool disposed = false;
            ManualResetEvent ev = new ManualResetEvent(false);
            op.Completed = delegate
            {
                lock (sync)
                {
                    done = true;
                    if (!disposed)
                    {
                        try { ev.Set(); } catch { }
                    }
                }
            };
            bool signaled = false;
            try
            {
                lock (sync)
                {
                    signaled = done || op.Status != Windows.Foundation.AsyncStatus.Started;
                }
                if (!signaled)
                {
                    signaled = ev.WaitOne(2000);
                }
                if (!signaled && op.Status == Windows.Foundation.AsyncStatus.Started)
                {
                    try { op.Cancel(); } catch { }
                }
            }
            finally
            {
                lock (sync)
                {
                    disposed = true;
                    try { ev.Dispose(); } catch { }
                }
            }
            if (op.Status == Windows.Foundation.AsyncStatus.Completed) return op.GetResults();
            return default(T);
        }

        private static uint AwaitLoad(DataReaderLoadOperation op)
        {
            if (op == null) return 0;
            object sync = new object();
            bool done = false;
            bool disposed = false;
            ManualResetEvent ev = new ManualResetEvent(false);
            op.Completed = delegate
            {
                lock (sync)
                {
                    done = true;
                    if (!disposed)
                    {
                        try { ev.Set(); } catch { }
                    }
                }
            };
            bool signaled = false;
            try
            {
                lock (sync)
                {
                    signaled = done || op.Status != Windows.Foundation.AsyncStatus.Started;
                }
                if (!signaled)
                {
                    signaled = ev.WaitOne(2000);
                }
                if (!signaled && op.Status == Windows.Foundation.AsyncStatus.Started)
                {
                    try { op.Cancel(); } catch { }
                }
            }
            finally
            {
                lock (sync)
                {
                    disposed = true;
                    try { ev.Dispose(); } catch { }
                }
            }
            if (op.Status == Windows.Foundation.AsyncStatus.Completed) return op.GetResults();
            return 0;
        }

        public static void Init()
        {
            lock (ManagerLock)
            {
                if (Manager != null) return;
                try
                {
                    Manager = AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                }
                catch { }
            }
        }

        private static GlobalSystemMediaTransportControlsSession PickSession()
        {
            GlobalSystemMediaTransportControlsSessionManager mgr;
            lock (ManagerLock)
            {
                if (Manager == null)
                {
                    try
                    {
                        Manager = AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    }
                    catch { }
                }
                mgr = Manager;
            }
            if (mgr == null) return null;
            try
            {
                GlobalSystemMediaTransportControlsSession cur = mgr.GetCurrentSession();
                if (cur != null) return cur;
                var sessions = mgr.GetSessions();
                if (sessions != null && sessions.Count > 0) return sessions[0];
            }
            catch { }
            return null;
        }

        private static string FriendlySource(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return "REPRODUCTOR";
            string low = appId.ToLowerInvariant();
            if (low.Contains("youtube") || low.Contains("music.youtube") || low.Contains("cinhimbnkkaeohfgghhklpknlkffjgod")) return "YOUTUBE MUSIC";
            if (low.Contains("spotify")) return "SPOTIFY";
            if (low.Contains("chrome")) return "CHROME / YT MUSIC";
            if (low.Contains("msedge") || low.Contains("edge")) return "EDGE / YT MUSIC";
            if (low.Contains("firefox")) return "FIREFOX";
            if (low.Contains("vlc")) return "VLC";
            return "MEDIA";
        }

        public static void Refresh()
        {
            try
            {
                GlobalSystemMediaTransportControlsSession session = PickSession();
                if (session == null)
                {
                    lock (LockObj)
                    {
                        HasSession = false;
                        Playing = false;
                    }
                    return;
                }

                var pb = session.GetPlaybackInfo();
                bool isPlaying = (pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
                string src = FriendlySource(session.SourceAppUserModelId);

                var props = AwaitOp(session.TryGetMediaPropertiesAsync());
                if (props == null) return;
                string title = props.Title != null ? props.Title.Trim() : "";
                string artist = props.Artist != null ? props.Artist.Trim() : "";

                var tl = session.GetTimelineProperties();
                double posSec = 0, durSec = 0;
                if (tl != null)
                {
                    posSec = tl.Position.TotalSeconds;
                    durSec = tl.EndTime.TotalSeconds;
                    if (durSec < 0) durSec = 0;
                    if (posSec < 0) posSec = 0;
                }

                string trackKey = title + "|" + artist;
                string prevTrackKey;
                lock (LockObj) { prevTrackKey = LastTrackKey; }
                bool trackChanged = (trackKey != prevTrackKey);
                byte[] newCover = null;
                string newMime = "image/jpeg";

                if (trackChanged && props != null && props.Thumbnail != null)
                {
                    try
                    {
                        using (IRandomAccessStreamWithContentType thumbStream = AwaitOp(props.Thumbnail.OpenReadAsync()))
                        {
                            if (thumbStream != null && thumbStream.Size > 0 && thumbStream.Size < 5000000)
                            {
                                if (!string.IsNullOrEmpty(thumbStream.ContentType)) newMime = thumbStream.ContentType;
                                uint sz = (uint)thumbStream.Size;
                                using (DataReader reader = new DataReader(thumbStream.GetInputStreamAt(0)))
                                {
                                    uint loaded = AwaitLoad(reader.LoadAsync(sz));
                                    if (loaded > 0)
                                    {
                                        byte[] bytes = new byte[loaded];
                                        reader.ReadBytes(bytes);
                                        newCover = bytes;
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }

                lock (LockObj)
                {
                    HasSession = !string.IsNullOrEmpty(title);
                    Title = title;
                    Artist = artist;
                    SourceName = src;
                    Playing = isPlaying;
                    PositionSec = posSec;
                    DurationSec = durSec;
                    LastTimelineUtc = DateTime.UtcNow;

                    if (trackChanged)
                    {
                        LastTrackKey = trackKey;
                        CoverBytes = newCover;
                        CoverMime = newMime;
                        CoverVersion++;
                    }
                }
            }
            catch { }
        }

        public static bool IsPlaying()
        {
            lock (LockObj)
            {
                if (!HasSession) return true;
                return Playing;
            }
        }

        public static bool Control(string cmd)
        {
            try
            {
                GlobalSystemMediaTransportControlsSession session = PickSession();
                if (session == null) return false;
                if (cmd == "playpause") return AwaitOp(session.TryTogglePlayPauseAsync());
                if (cmd == "next") return AwaitOp(session.TrySkipNextAsync());
                if (cmd == "prev") return AwaitOp(session.TrySkipPreviousAsync());
            }
            catch { }
            return false;
        }

        public static bool SeekBy(double deltaSec)
        {
            try
            {
                GlobalSystemMediaTransportControlsSession session = PickSession();
                if (session == null) return false;
                GlobalSystemMediaTransportControlsSessionTimelineProperties tl = session.GetTimelineProperties();
                double cur = tl != null ? tl.Position.TotalSeconds : 0;
                double end = tl != null ? tl.EndTime.TotalSeconds : 0;
                lock (LockObj)
                {
                    if (HasSession && DurationSec > 0)
                    {
                        double est = PositionSec;
                        if (Playing) est += (DateTime.UtcNow - LastTimelineUtc).TotalSeconds;
                        if (est >= 0) cur = est;
                        if (end <= 0) end = DurationSec;
                    }
                }
                double target = cur + deltaSec;
                if (target < 0) target = 0;
                if (end > 0 && target > end) target = end;
                long ticks = (long)(target * 10000000.0);
                bool ok = AwaitOp(session.TryChangePlaybackPositionAsync(ticks));
                if (ok)
                {
                    lock (LockObj)
                    {
                        PositionSec = target;
                        LastTimelineUtc = DateTime.UtcNow;
                    }
                }
                return ok;
            }
            catch { }
            return false;
        }

        public static bool SeekTo(double posSec)
        {
            try
            {
                GlobalSystemMediaTransportControlsSession session = PickSession();
                if (session == null) return false;
                GlobalSystemMediaTransportControlsSessionTimelineProperties tl = session.GetTimelineProperties();
                double end = tl != null ? tl.EndTime.TotalSeconds : 0;
                lock (LockObj)
                {
                    if (end <= 0 && DurationSec > 0) end = DurationSec;
                }
                double target = posSec;
                if (target < 0) target = 0;
                if (end > 0 && target > end) target = end;
                long ticks = (long)(target * 10000000.0);
                bool ok = AwaitOp(session.TryChangePlaybackPositionAsync(ticks));
                if (ok)
                {
                    lock (LockObj)
                    {
                        PositionSec = target;
                        LastTimelineUtc = DateTime.UtcNow;
                    }
                }
                return ok;
            }
            catch { }
            return false;
        }

        public static byte[] GetCoverBytes(out string mime)
        {
            lock (LockObj)
            {
                mime = CoverMime;
                return CoverBytes;
            }
        }

        public static string BuildJson()
        {
            lock (LockObj)
            {
                double pos = PositionSec;
                if (Playing && DurationSec > 0)
                {
                    pos += (DateTime.UtcNow - LastTimelineUtc).TotalSeconds;
                    if (pos > DurationSec) pos = DurationSec;
                }
                StringBuilder sb = new StringBuilder();
                sb.Append("{");
                sb.Append("\"active\":").Append(HasSession ? "true" : "false").Append(",");
                sb.Append("\"playing\":").Append(Playing ? "true" : "false").Append(",");
                sb.Append("\"title\":\"").Append(Program.Esc(Title)).Append("\",");
                sb.Append("\"artist\":\"").Append(Program.Esc(Artist)).Append("\",");
                sb.Append("\"source\":\"").Append(Program.Esc(SourceName)).Append("\",");
                sb.Append("\"position\":").Append(((int)pos).ToString(CultureInfo.InvariantCulture)).Append(",");
                sb.Append("\"duration\":").Append(((int)DurationSec).ToString(CultureInfo.InvariantCulture)).Append(",");
                sb.Append("\"hasCover\":").Append((CoverBytes != null && CoverBytes.Length > 0) ? "true" : "false").Append(",");
                sb.Append("\"coverVersion\":").Append(CoverVersion);
                sb.Append("}");
                return sb.ToString();
            }
        }
    }
}
