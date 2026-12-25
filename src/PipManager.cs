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
    // ==================== CHROME PIP CAPTURE & MJPEG STREAMER ====================
    static class PipManager
    {
        private delegate bool EnumWindowsDelegate(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsDelegate lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private const uint PW_RENDERFULLCONTENT = 0x00000002;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const uint LWA_ALPHA = 0x00000002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        private static readonly object PipLock = new object();
        private static IntPtr HiddenHwnd = IntPtr.Zero;
        private static int HiddenOrigExStyle = 0;
        private static RECT HiddenOrigRect;
        private static bool HiddenHasOrigRect = false;
        private static bool HiddenDidResize = false;
        private static bool IsHiddenOnPc = false;
        private static long ActiveStreamId = 0;
        private static ImageCodecInfo JpegCodec = null;

        private static ImageCodecInfo GetJpegCodec()
        {
            if (JpegCodec != null) return JpegCodec;
            ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < codecs.Length; i++)
            {
                if (codecs[i].MimeType == "image/jpeg")
                {
                    JpegCodec = codecs[i];
                    return JpegCodec;
                }
            }
            return null;
        }

        private static bool IsChromePipTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            string t = title.ToLowerInvariant();
            return t.Contains("imagen en imagen")
                || t.Contains("picture in picture")
                || t.Contains("picture-in-picture")
                || t.Contains("imagen dentro de imagen");
        }

        private static IntPtr FindPipWindow(out string title, out int width, out int height)
        {
            IntPtr found = IntPtr.Zero;
            string foundTitle = "";
            int foundW = 0;
            int foundH = 0;

            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;

                StringBuilder cls = new StringBuilder(128);
                GetClassName(hWnd, cls, cls.Capacity);
                if (!cls.ToString().StartsWith("Chrome_WidgetWin_", StringComparison.OrdinalIgnoreCase)) return true;

                StringBuilder ttl = new StringBuilder(256);
                GetWindowText(hWnd, ttl, ttl.Capacity);
                string sTitle = ttl.ToString();
                if (!IsChromePipTitle(sTitle)) return true;

                RECT r;
                if (!GetWindowRect(hWnd, out r)) return true;
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                if (w < 120 || h < 80) return true;

                found = hWnd;
                foundTitle = sTitle;
                foundW = w;
                foundH = h;
                return false;
            }, IntPtr.Zero);

            title = foundTitle;
            width = foundW;
            height = foundH;
            return found;
        }

        private static void RestoreWindowInternal()
        {
            if (HiddenHwnd != IntPtr.Zero && IsWindow(HiddenHwnd))
            {
                try
                {
                    SetLayeredWindowAttributes(HiddenHwnd, 0, 255, LWA_ALPHA);
                    SetWindowLong(HiddenHwnd, GWL_EXSTYLE, HiddenOrigExStyle);
                    if (HiddenDidResize && HiddenHasOrigRect)
                    {
                        int rw = Math.Max(160, HiddenOrigRect.Right - HiddenOrigRect.Left);
                        int rh = Math.Max(90, HiddenOrigRect.Bottom - HiddenOrigRect.Top);
                        SetWindowPos(HiddenHwnd, HWND_TOPMOST, HiddenOrigRect.Left, HiddenOrigRect.Top, rw, rh, SWP_NOACTIVATE);
                    }
                    else
                    {
                        SetWindowPos(HiddenHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                }
                catch { }
            }
            HiddenHwnd = IntPtr.Zero;
            HiddenOrigExStyle = 0;
            HiddenHasOrigRect = false;
            HiddenDidResize = false;
            IsHiddenOnPc = false;
        }

        public static void RestoreHiddenWindow()
        {
            lock (PipLock)
            {
                RestoreWindowInternal();
            }
        }

        public static void SetHiddenOnPc(bool hide)
        {
            if (!hide)
            {
                RestoreHiddenWindow();
                return;
            }

            string title;
            int w, h;
            IntPtr hwnd = FindPipWindow(out title, out w, out h);
            if (hwnd == IntPtr.Zero) return;

            lock (PipLock)
            {
                if (HiddenHwnd != IntPtr.Zero && HiddenHwnd != hwnd)
                {
                    RestoreWindowInternal();
                }

                if (HiddenHwnd != hwnd)
                {
                    HiddenOrigExStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                    HiddenHasOrigRect = GetWindowRect(hwnd, out HiddenOrigRect);
                    HiddenDidResize = false;
                    HiddenHwnd = hwnd;
                }

                try
                {
                    int origW = HiddenHasOrigRect ? Math.Max(160, HiddenOrigRect.Right - HiddenOrigRect.Left) : Math.Max(160, w);
                    int origH = HiddenHasOrigRect ? Math.Max(90, HiddenOrigRect.Bottom - HiddenOrigRect.Top) : Math.Max(90, h);

                    SetWindowLong(hwnd, GWL_EXSTYLE, HiddenOrigExStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT);
                    SetLayeredWindowAttributes(hwnd, 0, 1, LWA_ALPHA);

                    if (origW < 960)
                    {
                        int targetW = 960;
                        int targetH = Math.Max(origH, (int)Math.Round(targetW * (double)origH / (double)origW));

                        Rectangle wa = Screen.FromHandle(hwnd).WorkingArea;
                        int maxScreenW = Math.Max(320, wa.Width - 16);
                        int maxScreenH = Math.Max(180, wa.Height - 16);
                        if (targetW > maxScreenW)
                        {
                            targetW = maxScreenW;
                            targetH = Math.Max(90, (int)Math.Round(targetW * (double)origH / (double)origW));
                        }
                        if (targetH > maxScreenH)
                        {
                            targetH = maxScreenH;
                            targetW = Math.Max(160, (int)Math.Round(targetH * (double)origW / (double)origH));
                        }

                        HiddenDidResize = true;
                        SetWindowPos(hwnd, HWND_BOTTOM, wa.Left + 8, wa.Top + 8, targetW, targetH, SWP_NOACTIVATE);
                    }
                    else
                    {
                        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                    IsHiddenOnPc = true;
                }
                catch { }
            }
        }

        public static void StopStream(bool restore)
        {
            Interlocked.Increment(ref ActiveStreamId);
            if (restore) RestoreHiddenWindow();
        }

        private static DateTime LastQuickCheckUtc = DateTime.MinValue;
        private static bool CachedHasPip = false;

        public static bool HasActivePipCached()
        {
            lock (PipLock)
            {
                if ((DateTime.UtcNow - LastQuickCheckUtc).TotalMilliseconds < 900)
                {
                    return CachedHasPip;
                }
            }
            string title;
            int w, h;
            IntPtr hwnd = FindPipWindow(out title, out w, out h);
            bool active = hwnd != IntPtr.Zero;
            lock (PipLock)
            {
                CachedHasPip = active;
                LastQuickCheckUtc = DateTime.UtcNow;
            }
            return active;
        }

        public static string GetStatusJson()
        {
            lock (PipLock)
            {
                if (HiddenHwnd != IntPtr.Zero && !IsWindow(HiddenHwnd))
                {
                    HiddenHwnd = IntPtr.Zero;
                    HiddenOrigExStyle = 0;
                    HiddenHasOrigRect = false;
                    HiddenDidResize = false;
                    IsHiddenOnPc = false;
                }
            }

            string title;
            int w, h;
            IntPtr hwnd = FindPipWindow(out title, out w, out h);
            bool found = hwnd != IntPtr.Zero;
            bool hidden;
            lock (PipLock) { hidden = found && IsHiddenOnPc && HiddenHwnd == hwnd; }

            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,");
            sb.Append("\"found\":").Append(found ? "true" : "false").Append(",");
            sb.Append("\"hidden\":").Append(hidden ? "true" : "false").Append(",");
            sb.Append("\"width\":").Append(w).Append(",");
            sb.Append("\"height\":").Append(h).Append(",");
            sb.Append("\"title\":\"").Append(Program.Esc(title)).Append("\"}");
            return sb.ToString();
        }

        private static ulong ComputeFrameHash(Bitmap bmp, ref byte[] rowBuf)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int bpp = Image.GetPixelFormatSize(bmp.PixelFormat) / 8;
            if (bpp < 3) bpp = 4;
            Rectangle rect = new Rectangle(0, 0, w, h);
            BitmapData bd = bmp.LockBits(rect, ImageLockMode.ReadOnly, bmp.PixelFormat);
            try
            {
                int absStride = Math.Abs(bd.Stride);
                int rowBytes = Math.Min(absStride, w * bpp);
                if (rowBuf == null || rowBuf.Length < rowBytes) rowBuf = new byte[rowBytes];

                ulong hash = 14695981039346656037UL;
                int yStep = Math.Max(1, h / 16);
                int xStep = Math.Max(bpp * 4, (rowBytes / 24) & ~3);
                if (xStep < 4) xStep = 4;

                for (int y = 0; y < h; y += yStep)
                {
                    IntPtr rowPtr = (bd.Stride >= 0)
                        ? new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride)
                        : new IntPtr(bd.Scan0.ToInt64() + (long)(h - 1 - y) * absStride);
                    Marshal.Copy(rowPtr, rowBuf, 0, rowBytes);
                    for (int x = 0; x < rowBytes; x += xStep)
                    {
                        hash ^= rowBuf[x];
                        hash *= 1099511628211UL;
                    }
                }
                return hash;
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
        }

        public static void StreamMjpeg(TcpClient client, NetworkStream stream, string mode, string allowedOrigin)
        {
            int frameMs = 50;
            int maxW = 720;
            long quality = 64L;
            if (string.Equals(mode, "eco", StringComparison.OrdinalIgnoreCase))
            {
                frameMs = 83;
                maxW = 480;
                quality = 54L;
            }
            else if (string.Equals(mode, "hd", StringComparison.OrdinalIgnoreCase))
            {
                frameMs = 41;
                maxW = 960;
                quality = 72L;
            }

            ImageCodecInfo codec = GetJpegCodec();
            if (codec == null) return;

            long myId = Interlocked.Increment(ref ActiveStreamId);
            Bitmap raw = null;
            Graphics rawG = null;
            int rawW = 0, rawH = 0;
            Bitmap scaled = null;
            Graphics scaledG = null;
            int scW = 0, scH = 0;
            byte[] hashRowBuf = null;
            ulong lastSentHash = 0;
            int lastSentTick = 0;
            bool hasSentFrame = false;
            MemoryStream ms = new MemoryStream(131072);
            EncoderParameters ep = new EncoderParameters(1);
            EncoderParameter qualityParam = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            ep.Param[0] = qualityParam;
            byte[] crlf = new byte[] { 13, 10 };
            IntPtr cachedHwnd = IntPtr.Zero;
            int lastScanTick = 0;

            try
            {
                client.SendTimeout = 5000;
                string corsHdr = !string.IsNullOrEmpty(allowedOrigin)
                    ? ("Access-Control-Allow-Origin: " + allowedOrigin + "\r\n" +
                       "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                       "Access-Control-Allow-Headers: Content-Type, X-PCMonitor-Token\r\n")
                    : "";
                byte[] hdr = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 200 OK\r\n" +
                    "Content-Type: multipart/x-mixed-replace; boundary=pcmframe\r\n" +
                    "Cache-Control: no-store, no-cache, must-revalidate\r\n" +
                    "Pragma: no-cache\r\n" +
                    "Vary: Origin\r\n" +
                    corsHdr +
                    "Cross-Origin-Resource-Policy: cross-origin\r\n" +
                    "Connection: close\r\n\r\n");
                stream.Write(hdr, 0, hdr.Length);
                stream.Flush();

                Stopwatch sw = new Stopwatch();
                while (Program.IsRunning() && Interlocked.Read(ref ActiveStreamId) == myId)
                {
                    sw.Restart();
                    int nowScanTick = Environment.TickCount;
                    bool needScan = (cachedHwnd == IntPtr.Zero)
                        || !IsWindow(cachedHwnd)
                        || !IsWindowVisible(cachedHwnd)
                        || unchecked(nowScanTick - lastScanTick) >= 1000;
                    if (needScan)
                    {
                        string title;
                        int w, h;
                        cachedHwnd = FindPipWindow(out title, out w, out h);
                        lastScanTick = nowScanTick;
                    }
                    IntPtr hwnd = cachedHwnd;
                    if (hwnd == IntPtr.Zero) break;

                    if (IsWindow(hwnd) && !IsIconic(hwnd))
                    {
                        RECT r;
                        if (GetWindowRect(hwnd, out r))
                        {
                            int rw = r.Right - r.Left;
                            int rh = r.Bottom - r.Top;
                            if (rw >= 60 && rh >= 60)
                            {
                                if (raw == null || rw != rawW || rh != rawH)
                                {
                                    if (rawG != null) { rawG.Dispose(); rawG = null; }
                                    if (raw != null) { raw.Dispose(); raw = null; }
                                    raw = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
                                    rawG = Graphics.FromImage(raw);
                                    rawW = rw;
                                    rawH = rh;
                                }

                                bool captured = false;
                                IntPtr hdc = rawG.GetHdc();
                                try
                                {
                                    captured = PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT);
                                    if (!captured) captured = PrintWindow(hwnd, hdc, 0);
                                }
                                finally
                                {
                                    rawG.ReleaseHdc(hdc);
                                }

                                if (captured)
                                {
                                    Bitmap source = raw;
                                    if (rw > maxW && maxW > 0)
                                    {
                                        int dstW = maxW;
                                        int dstH = Math.Max(40, (int)Math.Round((double)rh * dstW / (double)rw));
                                        if (scaled == null || dstW != scW || dstH != scH)
                                        {
                                            if (scaledG != null) { scaledG.Dispose(); scaledG = null; }
                                            if (scaled != null) { scaled.Dispose(); scaled = null; }
                                            scaled = new Bitmap(dstW, dstH, PixelFormat.Format24bppRgb);
                                            scaledG = Graphics.FromImage(scaled);
                                            scaledG.InterpolationMode = InterpolationMode.Bilinear;
                                            scaledG.CompositingQuality = CompositingQuality.HighSpeed;
                                            scW = dstW;
                                            scH = dstH;
                                        }
                                        scaledG.DrawImage(raw, 0, 0, dstW, dstH);
                                        source = scaled;
                                    }

                                    ulong fHash = ComputeFrameHash(source, ref hashRowBuf);
                                    int nowTick = Environment.TickCount;
                                    bool sameFrame = hasSentFrame && fHash == lastSentHash && unchecked(nowTick - lastSentTick) < 2500;
                                    if (!sameFrame)
                                    {
                                        ms.SetLength(0);
                                        ms.Position = 0;
                                        source.Save(ms, codec, ep);
                                        int jpgLen = (int)ms.Length;
                                        if (jpgLen > 0)
                                        {
                                            byte[] partHdr = Encoding.ASCII.GetBytes(
                                                "--pcmframe\r\n" +
                                                "Content-Type: image/jpeg\r\n" +
                                                "Content-Length: " + jpgLen.ToString(CultureInfo.InvariantCulture) + "\r\n\r\n");
                                            stream.Write(partHdr, 0, partHdr.Length);
                                            stream.Write(ms.GetBuffer(), 0, jpgLen);
                                            stream.Write(crlf, 0, 2);
                                            stream.Flush();
                                            lastSentHash = fHash;
                                            lastSentTick = nowTick;
                                            hasSentFrame = true;
                                        }
                                    }
                                }
                            }
                        }
                    }

                    bool isPaused = !MediaManager.IsPlaying();
                    int targetMs = isPaused ? 500 : frameMs;
                    int remaining = targetMs - (int)sw.ElapsedMilliseconds;
                    while (remaining > 2 && Program.IsRunning() && Interlocked.Read(ref ActiveStreamId) == myId)
                    {
                        if (isPaused && MediaManager.IsPlaying()) break;
                        int step = remaining > 40 ? 40 : remaining;
                        Thread.Sleep(step);
                        remaining = targetMs - (int)sw.ElapsedMilliseconds;
                    }
                }
            }
            catch { }
            finally
            {
                try { if (scaledG != null) scaledG.Dispose(); } catch { }
                try { if (scaled != null) scaled.Dispose(); } catch { }
                try { if (rawG != null) rawG.Dispose(); } catch { }
                try { if (raw != null) raw.Dispose(); } catch { }
                try { ms.Dispose(); } catch { }
                try { if (qualityParam != null) qualityParam.Dispose(); } catch { }
                try { ep.Dispose(); } catch { }
            }
        }
    }
}
