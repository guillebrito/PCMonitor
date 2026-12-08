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
    static class Program
    {
        public static int Port = 8080;
        public static string BaseDir;
        public static volatile bool Running = true;
        public static volatile bool AllowExit = false;

        private static TcpListener Listener;
        private static Process NvProc;
        private static readonly object NvProcLock = new object();

        // Cached telemetry
        private static readonly object StatsLock = new object();
        private static string CpuName = "CPU";
        private static string GpuName = "NVIDIA GPU";
        private static double CpuUsageWin = 0;
        private static double RamUsedGB = 0;
        private static double RamTotalGB = 0;
        private static double RamPercent = 0;
        private static int RamSpeedMHz = 0;

        private static double DiskCFreeGB = -1;
        private static double DiskCTotalGB = -1;
        private static double DiskCUsedPct = -1;
        private static double DiskCActivePct = -1;
        private static double DiskEFreeGB = -1;
        private static double DiskETotalGB = -1;
        private static double DiskEUsedPct = -1;
        private static double DiskEActivePct = -1;
        private static double NetDownMbps = 0;
        private static double NetUpMbps = 0;
        private static volatile string LastActiveApp = "";

        private static bool NvAvailable = false;
        private static double NvGpuTemp = -1;
        private static double NvGpuUsage = -1;
        private static double NvVramUsedMB = -1;
        private static double NvVramTotalMB = -1;
        private static double NvGpuClock = -1;
        private static double NvGpuFan = -1;
        private static double NvGpuPower = -1;

        // Cached audio state
        private static int MasterVol = 50;
        private static bool MasterMuted = false;
        private static bool MicMuted = false;

        // Cached running/visible app states
        private static bool AppSteam = false;
        private static bool AppDiscord = false;
        private static bool AppSwgoh = false;
        private static bool AppStremio = false;
        private static bool AppYtMusic = false;
        private static bool AppTaskMgr = false;

        // Stremio automatic audio switching + fullscreen tracking
        private static readonly object StremioAudioLock = new object();
        private static string PrevAudioBeforeStremio = "";
        private static bool StremioAudioSwitched = false;
        private static DateTime StremioLaunchUtc = DateTime.MinValue;
        private static bool LastStremioOpen = false;
        private const byte VK_F = 0x46;

        private static bool RestoreStremioAudioIfNeeded()
        {
            string prev = "";
            lock (StremioAudioLock)
            {
                if (!StremioAudioSwitched || string.IsNullOrEmpty(PrevAudioBeforeStremio)) return false;
                prev = PrevAudioBeforeStremio;
                PrevAudioBeforeStremio = "";
                StremioAudioSwitched = false;
            }
            AudioManager.SelectPlaybackDevice(prev);
            return true;
        }

        // SWGoH close -> automatically send EA App (EADesktop) popup window to system tray
        private static readonly object SwgohEaLock = new object();
        private static bool LastSwgohOpen = false;
        private static DateTime SwgohLaunchUtc = DateTime.MinValue;
        private static DateTime LastEaHideTriggerUtc = DateTime.MinValue;

        private static List<IntPtr> FindVisibleEaDesktopWindows()
        {
            List<IntPtr> found = new List<IntPtr>();
            List<IntPtr> all = FindVisibleWindowsForProcess("EADesktop", null, false);
            for (int i = 0; i < all.Count; i++)
            {
                RECT r;
                if (GetWindowRect(all[i], out r))
                {
                    if ((r.Right - r.Left) >= 200 && (r.Bottom - r.Top) >= 200)
                    {
                        found.Add(all[i]);
                    }
                }
            }
            return found;
        }

        private static void HideEaDesktopAfterSwgohCloseAsync()
        {
            lock (SwgohEaLock)
            {
                if ((DateTime.UtcNow - LastEaHideTriggerUtc).TotalSeconds < 6) return;
                LastEaHideTriggerUtc = DateTime.UtcNow;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    bool sentClose = false;
                    int closeAttempts = 0;
                    int cleanChecksAfterClose = 0;
                    // Poll every 200ms for up to 12 seconds (60 iterations) while EA App resurfaces
                    for (int i = 0; i < 60; i++)
                    {
                        // If SWGoH was reopened, stop watching so we never interfere
                        if (i >= 3 && IsProcessRunning("SWGoH")) return;

                        List<IntPtr> wins = FindVisibleEaDesktopWindows();
                        if (wins.Count > 0)
                        {
                            cleanChecksAfterClose = 0;
                            if (closeAttempts < 4)
                            {
                                for (int w = 0; w < wins.Count; w++)
                                {
                                    PostMessage(wins[w], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                                }
                                sentClose = true;
                                closeAttempts++;
                                // Give EA App a moment to minimize to tray before re-checking
                                Thread.Sleep(450);
                                continue;
                            }
                        }
                        else if (sentClose)
                        {
                            cleanChecksAfterClose++;
                            // Confirmed gone from screen for ~1 second after sending WM_CLOSE
                            if (cleanChecksAfterClose >= 5) return;
                        }
                        Thread.Sleep(200);
                    }
                }
                catch { }
            });
        }

        // Current UI theme ("oled", "amber", "crimson")
        public static volatile string CurrentTheme = "oled";

        // Global keyboard shortcut screen navigation (Ctrl+PageUp = left, Ctrl+PageDown = right)
        private static readonly object RemoteNavLock = new object();
        private static long RemoteNavSeq = 0;
        private static int RemoteNavSteps = 0;
        public static volatile bool RemoteHotkeysOk = false;

        public static void QueueRemotePageStep(int delta)
        {
            lock (RemoteNavLock)
            {
                RemoteNavSeq++;
                RemoteNavSteps += delta;
            }
        }

        private static void GetRemoteNavState(out long seq, out int steps)
        {
            lock (RemoteNavLock)
            {
                seq = RemoteNavSeq;
                steps = RemoteNavSteps;
            }
        }

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "PCMonitor";

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool LockWorkStation();

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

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

        private const uint WM_CLOSE = 0x0010;
        private const int SW_MAXIMIZE = 3;
        private const int SW_RESTORE = 9;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        private const uint WM_SYSCOMMAND = 0x0112;
        private static readonly IntPtr SC_MONITORPOWER = new IntPtr(0xF170);

        private const byte VK_CONTROL = 0x11;
        private const byte VK_SHIFT = 0x10;
        private const byte VK_D = 0x44;
        private const byte VK_M = 0x4D;
        private const byte VK_P = 0x50;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern uint PrivateExtractIcons(string szFileName, int nIconIndex, int cxIcon, int cyIcon, IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly object SwgohIconLock = new object();
        private static DateTime SwgohIconMtime = DateTime.MinValue;
        private static byte[] SwgohIconPng = null;

        private static byte[] GetSwgohIconPng()
        {
            string exePath = @"E:\Program Files\EA Games\SWGoH\SWGoH.exe";
            if (!File.Exists(exePath)) return null;
            DateTime mtime = File.GetLastWriteTimeUtc(exePath);
            lock (SwgohIconLock)
            {
                if (SwgohIconPng != null && mtime == SwgohIconMtime) return SwgohIconPng;
                try
                {
                    IntPtr[] hIcons = new IntPtr[1];
                    uint[] ids = new uint[1];
                    uint extracted = PrivateExtractIcons(exePath, 0, 128, 128, hIcons, ids, 1, 0);
                    Bitmap bmp = null;
                    if (extracted > 0 && hIcons[0] != IntPtr.Zero)
                    {
                        try
                        {
                            using (Icon ico = Icon.FromHandle(hIcons[0]))
                            {
                                bmp = ico.ToBitmap();
                            }
                        }
                        finally { DestroyIcon(hIcons[0]); }
                    }
                    if (bmp == null)
                    {
                        using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                        {
                            if (ico != null) bmp = ico.ToBitmap();
                        }
                    }
                    if (bmp != null)
                    {
                        using (bmp)
                        using (MemoryStream ms = new MemoryStream())
                        {
                            bmp.Save(ms, ImageFormat.Png);
                            SwgohIconPng = ms.ToArray();
                            SwgohIconMtime = mtime;
                            return SwgohIconPng;
                        }
                    }
                }
                catch { }
                return SwgohIconPng;
            }
        }

        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const byte VK_LWIN = 0x5B;
        private const byte VK_SNAPSHOT = 0x2C;
        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;

        [STAThread]
        static void Main(string[] args)
        {
            bool startMinimized = false;
            bool skipMutex = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].Trim().ToLowerInvariant();
                if (a == "--minimized" || a == "-m" || a == "/minimized")
                {
                    startMinimized = true;
                }
                else
                {
                    int p;
                    if (int.TryParse(a, out p) && p > 0 && p < 65536)
                    {
                        Port = p;
                        if (Port != 8080) skipMutex = true;
                    }
                }
            }

            Mutex singleInstanceMutex = null;
            if (!skipMutex)
            {
                bool createdNew;
                singleInstanceMutex = new Mutex(true, "Local\\PCMonitor_HUD_SingleInstance", out createdNew);
                if (!createdNew)
                {
                    return;
                }
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                BaseDir = AppDomain.CurrentDomain.BaseDirectory;
                LoadTheme();
                CpuName = GetCpuName();
                RamSpeedMHz = GetRamSpeedMHz();

                StartBackgroundWorkers();

                try
                {
                    Listener = new TcpListener(IPAddress.Any, Port);
                    Listener.Start();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "No se pudo iniciar PCMonitor en el puerto " + Port + ":\n" + ex.Message,
                        "PCMonitor",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    ShutdownAll();
                    return;
                }

                Thread httpThread = new Thread(HttpAcceptLoop);
                httpThread.IsBackground = true;
                httpThread.Start();

                SystemEvents.SessionEnding += delegate { ShutdownAll(); };

                Application.Run(new MonitorAppContext(startMinimized));
            }
            finally
            {
                ShutdownAll();
                if (singleInstanceMutex != null)
                {
                    try { singleInstanceMutex.ReleaseMutex(); singleInstanceMutex.Dispose(); } catch { }
                }
            }
        }

        public static bool IsRunning()
        {
            return Running;
        }

        public static void ShutdownAll()
        {
            Running = false;
            try { PipManager.RestoreHiddenWindow(); } catch { }
            try { if (Listener != null) Listener.Stop(); } catch { }
            lock (NvProcLock)
            {
                try
                {
                    if (NvProc != null && !NvProc.HasExited)
                    {
                        NvProc.Kill();
                    }
                }
                catch { }
            }
        }

        public static void LoadTheme()
        {
            try
            {
                string p = Path.Combine(BaseDir, "theme.txt");
                if (File.Exists(p))
                {
                    string t = File.ReadAllText(p, Encoding.UTF8).Trim().ToLowerInvariant();
                    if (t == "oled" || t == "amber" || t == "crimson") CurrentTheme = t;
                }
            }
            catch { }
        }

        public static void SetTheme(string themeId)
        {
            if (themeId != "oled" && themeId != "amber" && themeId != "crimson") themeId = "oled";
            CurrentTheme = themeId;
            try
            {
                File.WriteAllText(Path.Combine(BaseDir, "theme.txt"), themeId, Encoding.UTF8);
            }
            catch { }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetStartupEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        string exePath = Application.ExecutablePath;
                        key.SetValue(RunValueName, "\"" + exePath + "\" --minimized");
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch { }
        }

        public static Icon CreateAppIcon()
        {
            Bitmap bmp = new Bitmap(64, 64);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (GraphicsPath bgPath = RoundedRect(new Rectangle(2, 2, 60, 60), 14))
                using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(255, 11, 16, 27)))
                {
                    g.FillPath(bgBrush, bgPath);
                }

                using (GraphicsPath borderPath = RoundedRect(new Rectangle(5, 5, 54, 54), 10))
                using (Pen borderPen = new Pen(Color.FromArgb(110, 0, 229, 255), 2.5f))
                {
                    g.DrawPath(borderPen, borderPath);
                }

                PointF[] pts = new PointF[]
                {
                    new PointF(13f, 38f),
                    new PointF(23f, 38f),
                    new PointF(28f, 22f),
                    new PointF(35f, 45f),
                    new PointF(41f, 30f),
                    new PointF(51f, 30f)
                };
                using (Pen wavePen = new Pen(Color.FromArgb(255, 0, 229, 255), 4.2f))
                {
                    wavePen.StartCap = LineCap.Round;
                    wavePen.EndCap = LineCap.Round;
                    wavePen.LineJoin = LineJoin.Round;
                    g.DrawLines(wavePen, pts);
                }

                using (SolidBrush dotBrush = new SolidBrush(Color.FromArgb(255, 0, 255, 157)))
                {
                    g.FillEllipse(dotBrush, 47.5f, 26.5f, 7f, 7f);
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            Icon ico = (Icon)Icon.FromHandle(hIcon).Clone();
            bmp.Dispose();
            return ico;
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static List<string> GetLocalUrls(out string primaryUrl)
        {
            List<string> result = new List<string>();
            primaryUrl = "http://localhost:" + Port;
            string usbUrl = null;
            string firstUrl = null;

            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("vbox") || desc.Contains("wsl")) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = addr.Address.ToString();
                            if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;
                            string url = "http://" + ip + ":" + Port;
                            bool isUsb = desc.Contains("rndis") || desc.Contains("usb") || desc.Contains("remote ndis") || desc.Contains("apple") || desc.Contains("android");
                            if (isUsb && usbUrl == null) usbUrl = url;
                            if (firstUrl == null) firstUrl = url;
                            result.Add(url + (isUsb ? "   [USB Celular]" : "   [" + ni.Name + "]"));
                        }
                    }
                }
            }
            catch { }

            if (usbUrl != null) primaryUrl = usbUrl;
            else if (firstUrl != null) primaryUrl = firstUrl;

            return result;
        }

        private static void StartBackgroundWorkers()
        {
            Thread cpuRamThread = new Thread(CpuRamSamplerLoop);
            cpuRamThread.IsBackground = true;
            cpuRamThread.Start();

            Thread nvThread = new Thread(NvidiaStreamLoop);
            nvThread.IsBackground = true;
            nvThread.Start();

            Thread mediaThread = new Thread(MediaAndAudioLoop);
            mediaThread.IsBackground = true;
            mediaThread.Start();

            Thread discordThread = new Thread(DiscordRpcManager.RunLoop);
            discordThread.IsBackground = true;
            discordThread.Start();

            Thread widgetThread = new Thread(WidgetManager.RunLoop);
            widgetThread.IsBackground = true;
            widgetThread.Start();
        }

        private static void CpuRamSamplerLoop()
        {
            PerformanceCounter cpuCounter = null;
            PerformanceCounter diskCCounter = null;
            PerformanceCounter diskECounter = null;
            try
            {
                cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                cpuCounter.NextValue();
            }
            catch { }
            try
            {
                diskCCounter = new PerformanceCounter("LogicalDisk", "% Disk Time", "C:");
                diskCCounter.NextValue();
            }
            catch { diskCCounter = null; }
            try
            {
                diskECounter = new PerformanceCounter("LogicalDisk", "% Disk Time", "E:");
                diskECounter.NextValue();
            }
            catch { diskECounter = null; }

            DateTime lastDiskSpaceUtc = DateTime.MinValue;
            double cFree = -1, cTotal = -1, cUsedPct = -1;
            double eFree = -1, eTotal = -1, eUsedPct = -1;
            DateTime lastNetUtc = DateTime.MinValue;
            long prevRx = -1, prevTx = -1;
            double netDown = 0, netUp = 0;

            while (Running)
            {
                try
                {
                    double cpuPct = 0;
                    if (cpuCounter != null)
                    {
                        try { cpuPct = Math.Round(cpuCounter.NextValue(), 1); } catch { }
                    }

                    double cAct = 0;
                    if (diskCCounter != null)
                    {
                        try
                        {
                            cAct = Math.Round(diskCCounter.NextValue(), 0);
                            if (cAct < 0) cAct = 0;
                            if (cAct > 100) cAct = 100;
                        }
                        catch { cAct = 0; }
                    }

                    double eAct = 0;
                    if (diskECounter != null)
                    {
                        try
                        {
                            eAct = Math.Round(diskECounter.NextValue(), 0);
                            if (eAct < 0) eAct = 0;
                            if (eAct > 100) eAct = 100;
                        }
                        catch { eAct = 0; }
                    }

                    if ((DateTime.UtcNow - lastDiskSpaceUtc).TotalSeconds >= 5)
                    {
                        lastDiskSpaceUtc = DateTime.UtcNow;
                        try
                        {
                            DriveInfo dc = new DriveInfo("C");
                            if (dc.IsReady && dc.TotalSize > 0)
                            {
                                cTotal = dc.TotalSize / (1024.0 * 1024.0 * 1024.0);
                                cFree = dc.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                                cUsedPct = ((cTotal - cFree) / cTotal) * 100.0;
                            }
                        }
                        catch { }
                        try
                        {
                            DriveInfo de = new DriveInfo("E");
                            if (de.IsReady && de.TotalSize > 0)
                            {
                                eTotal = de.TotalSize / (1024.0 * 1024.0 * 1024.0);
                                eFree = de.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                                eUsedPct = ((eTotal - eFree) / eTotal) * 100.0;
                            }
                        }
                        catch { }
                    }

                    if ((DateTime.UtcNow - lastNetUtc).TotalMilliseconds >= 1000)
                    {
                        DateTime nowNet = DateTime.UtcNow;
                        long totalRx = 0, totalTx = 0;
                        try
                        {
                            NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                            for (int i = 0; i < nics.Length; i++)
                            {
                                NetworkInterface ni = nics[i];
                                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                                IPv4InterfaceStatistics st = ni.GetIPv4Statistics();
                                totalRx += st.BytesReceived;
                                totalTx += st.BytesSent;
                            }
                            if (prevRx >= 0 && lastNetUtc != DateTime.MinValue)
                            {
                                double sec = (nowNet - lastNetUtc).TotalSeconds;
                                if (sec > 0.1)
                                {
                                    long dRx = totalRx - prevRx;
                                    long dTx = totalTx - prevTx;
                                    netDown = dRx > 0 ? (dRx * 8.0) / (sec * 1000000.0) : 0;
                                    netUp = dTx > 0 ? (dTx * 8.0) / (sec * 1000000.0) : 0;
                                }
                            }
                            prevRx = totalRx;
                            prevTx = totalTx;
                        }
                        catch { }
                        lastNetUtc = nowNet;
                    }

                    MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
                    double rUsed = 0, rTotal = 0, rPct = 0;
                    if (GlobalMemoryStatusEx(mem))
                    {
                        rTotal = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                        rUsed = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                        rPct = mem.dwMemoryLoad;
                    }

                    lock (StatsLock)
                    {
                        CpuUsageWin = cpuPct;
                        RamUsedGB = rUsed;
                        RamTotalGB = rTotal;
                        RamPercent = rPct;
                        DiskCFreeGB = cFree;
                        DiskCTotalGB = cTotal;
                        DiskCUsedPct = cUsedPct;
                        DiskCActivePct = cAct;
                        DiskEFreeGB = eFree;
                        DiskETotalGB = eTotal;
                        DiskEUsedPct = eUsedPct;
                        DiskEActivePct = eAct;
                        NetDownMbps = netDown;
                        NetUpMbps = netUp;
                    }
                }
                catch { }

                Thread.Sleep(300);
            }
        }

        private static void MediaAndAudioLoop()
        {
            MediaManager.Init();
            while (Running)
            {
                try
                {
                    MediaManager.Refresh();
                    int vol;
                    bool muted;
                    if (AudioManager.GetMasterVolume(out vol, out muted))
                    {
                        lock (StatsLock)
                        {
                            MasterVol = vol;
                            MasterMuted = muted;
                        }
                    }
                    bool micM;
                    if (AudioManager.GetMicMute(out micM))
                    {
                        lock (StatsLock) { MicMuted = micM; }
                    }
                    RefreshAppStates();
                }
                catch { }

                Thread.Sleep(500);
            }
        }

        private static List<IntPtr> FindVisibleWindowsForProcess(string procName, string titleContains, bool requireNotMinimized)
        {
            List<IntPtr> found = new List<IntPtr>();
            HashSet<uint> pids = new HashSet<uint>();
            try
            {
                Process[] procs = Process.GetProcessesByName(procName);
                for (int i = 0; i < procs.Length; i++)
                {
                    try { pids.Add((uint)procs[i].Id); } catch { }
                    try { procs[i].Dispose(); } catch { }
                }
            }
            catch { }

            if (pids.Count == 0) return found;

            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                if (requireNotMinimized && IsIconic(hWnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (!pids.Contains(pid)) return true;

                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                StringBuilder sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (!string.IsNullOrEmpty(titleContains))
                {
                    if (title.IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) < 0) return true;
                }
                found.Add(hWnd);
                return true;
            }, IntPtr.Zero);

            return found;
        }

        private static bool IsProcessRunning(string procName)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(procName);
                bool any = procs.Length > 0;
                for (int i = 0; i < procs.Length; i++) { try { procs[i].Dispose(); } catch { } }
                return any;
            }
            catch { return false; }
        }

        private static List<IntPtr> FindVisibleSteamWindows()
        {
            List<IntPtr> found = new List<IntPtr>();
            List<IntPtr> a = FindVisibleWindowsForProcess("steam", null, true);
            List<IntPtr> b = FindVisibleWindowsForProcess("steamwebhelper", null, true);
            List<IntPtr> all = new List<IntPtr>();
            all.AddRange(a);
            all.AddRange(b);
            for (int i = 0; i < all.Count; i++)
            {
                RECT r;
                if (GetWindowRect(all[i], out r))
                {
                    if ((r.Right - r.Left) >= 200 && (r.Bottom - r.Top) >= 200)
                    {
                        found.Add(all[i]);
                    }
                }
            }
            return found;
        }

        private static void RefreshAppStates()
        {
            bool steamOpen = FindVisibleSteamWindows().Count > 0;
            bool discordOpen = FindVisibleWindowsForProcess("Discord", null, true).Count > 0;
            bool swgohOpen = IsProcessRunning("SWGoH");
            bool stremioOpen = IsProcessRunning("stremio") || IsProcessRunning("stremio-shell");
            bool ytOpen = FindVisibleWindowsForProcess("chrome", "YouTube Music", false).Count > 0;
            bool taskOpen = IsProcessRunning("Taskmgr");

            lock (StatsLock)
            {
                AppSteam = steamOpen;
                AppDiscord = discordOpen;
                AppSwgoh = swgohOpen;
                AppStremio = stremioOpen;
                AppYtMusic = ytOpen;
                AppTaskMgr = taskOpen;
            }

            bool stremioClosed = false;
            lock (StremioAudioLock)
            {
                bool wasOpen = LastStremioOpen;
                LastStremioOpen = stremioOpen;
                if (wasOpen && !stremioOpen && (DateTime.UtcNow - StremioLaunchUtc).TotalSeconds > 6)
                {
                    stremioClosed = true;
                }
            }
            if (stremioClosed) RestoreStremioAudioIfNeeded();

            bool swgohClosed = false;
            lock (SwgohEaLock)
            {
                bool wasSwgohOpen = LastSwgohOpen;
                LastSwgohOpen = swgohOpen;
                if (wasSwgohOpen && !swgohOpen && (DateTime.UtcNow - SwgohLaunchUtc).TotalSeconds > 6)
                {
                    swgohClosed = true;
                }
            }
            if (swgohClosed) HideEaDesktopAfterSwgohCloseAsync();
        }

        private static Screen GetTargetScreen(bool useSecondary)
        {
            Screen[] screens = Screen.AllScreens;
            if (screens == null || screens.Length == 0) return Screen.PrimaryScreen;
            if (useSecondary)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    if (!screens[i].Primary) return screens[i];
                }
            }
            return Screen.PrimaryScreen;
        }

        private static void PlaceWindowOnScreen(IntPtr hWnd, bool useSecondary, bool maximize)
        {
            if (hWnd == IntPtr.Zero) return;
            try
            {
                Screen target = GetTargetScreen(useSecondary);
                Rectangle wa = target.WorkingArea;
                // Restore first so Windows lets us move an already-maximized window to another monitor
                ShowWindow(hWnd, SW_RESTORE);
                int w = Math.Min(wa.Width, Math.Max(800, wa.Width - 40));
                int h = Math.Min(wa.Height, Math.Max(600, wa.Height - 40));
                int x = wa.Left + (wa.Width - w) / 2;
                int y = wa.Top + (wa.Height - h) / 2;
                SetWindowPos(hWnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_SHOWWINDOW);
                if (maximize)
                {
                    ShowWindow(hWnd, SW_MAXIMIZE);
                }
                SetForegroundWindow(hWnd);
            }
            catch { }
        }

        private static void WaitAndPlaceAsync(Func<List<IntPtr>> finder, bool useSecondary, bool maximize)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                // Poll every 40ms (instant placement as soon as window appears, up to 8s for cold start)
                for (int i = 0; i < 200; i++)
                {
                    try
                    {
                        List<IntPtr> wins = finder();
                        if (wins != null && wins.Count > 0)
                        {
                            PlaceWindowOnScreen(wins[0], useSecondary, maximize);
                            // Quick re-assert 180ms later in case app overrides its own initial bounds
                            Thread.Sleep(180);
                            List<IntPtr> wins2 = finder();
                            if (wins2 != null && wins2.Count > 0)
                            {
                                PlaceWindowOnScreen(wins2[0], useSecondary, maximize);
                            }
                            return;
                        }
                    }
                    catch { }
                    Thread.Sleep(40);
                }
            });
        }

        private static void CloseProcessCleanly(params string[] procNames)
        {
            for (int n = 0; n < procNames.Length; n++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(procNames[n]);
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try
                        {
                            if (!procs[i].CloseMainWindow())
                            {
                                procs[i].Kill();
                            }
                            else if (!procs[i].WaitForExit(1500))
                            {
                                try { procs[i].Kill(); } catch { }
                            }
                        }
                        catch { }
                        finally { try { procs[i].Dispose(); } catch { } }
                    }
                }
                catch { }
            }
        }

        private static void NvidiaStreamLoop()
        {
            while (Running)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "nvidia-smi";
                    psi.Arguments = "--query-gpu=name,temperature.gpu,utilization.gpu,memory.used,memory.total,clocks.current.graphics,fan.speed,power.draw --format=csv,noheader,nounits -lms 500";
                    psi.UseShellExecute = false;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.CreateNoWindow = true;

                    Process p = Process.Start(psi);
                    lock (NvProcLock) { NvProc = p; }

                    while (Running && !p.HasExited)
                    {
                        string line = p.StandardOutput.ReadLine();
                        if (line == null) break;
                        string[] parts = line.Split(',');
                        if (parts.Length >= 8)
                        {
                            lock (StatsLock)
                            {
                                NvAvailable = true;
                                GpuName = parts[0].Trim();
                                NvGpuTemp = ParseDouble(parts[1]);
                                NvGpuUsage = ParseDouble(parts[2]);
                                NvVramUsedMB = ParseDouble(parts[3]);
                                NvVramTotalMB = ParseDouble(parts[4]);
                                NvGpuClock = ParseDouble(parts[5]);
                                NvGpuFan = ParseDouble(parts[6]);
                                NvGpuPower = ParseDouble(parts[7]);
                            }
                        }
                    }

                    try { if (!p.HasExited) p.Kill(); p.Dispose(); } catch { }
                }
                catch { }

                if (Running) Thread.Sleep(3000);
            }
        }

        private static string GetCpuName()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("ProcessorNameString");
                        if (val != null)
                        {
                            string s = val.ToString().Trim();
                            while (s.Contains("  ")) s = s.Replace("  ", " ");
                            return s;
                        }
                    }
                }
            }
            catch { }
            return "CPU";
        }

        private static int GetRamSpeedMHz()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        object cfg = obj["ConfiguredClockSpeed"];
                        if (cfg != null)
                        {
                            int v;
                            if (int.TryParse(cfg.ToString(), out v) && v > 0) return v;
                        }
                        object spd = obj["Speed"];
                        if (spd != null)
                        {
                            int v;
                            if (int.TryParse(spd.ToString(), out v) && v > 0) return v;
                        }
                    }
                }
            }
            catch { }
            return 0;
        }

        private static double ParseDouble(string s)
        {
            if (string.IsNullOrEmpty(s)) return -1;
            double v;
            if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return v;
            return -1;
        }

        private static void HttpAcceptLoop()
        {
            while (Running)
            {
                try
                {
                    TcpClient client = Listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch (SocketException)
                {
                    if (!Running) break;
                }
                catch { }
            }
        }

        private static void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void TriggerScreenshot()
        {
            keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            keybd_event(VK_SNAPSHOT, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            keybd_event(VK_SNAPSHOT, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void SendWinKey(byte vk)
        {
            keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void SendCtrlShiftKey(byte vk)
        {
            keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
            keybd_event(VK_SHIFT, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            Thread.Sleep(45);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_SHIFT, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static string HandleAction(string actionId)
        {
            string id = (actionId ?? "").Trim().ToLowerInvariant();
            try
            {
                if (id == "steam")
                {
                    List<IntPtr> wins = FindVisibleSteamWindows();
                    if (wins.Count > 0)
                    {
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        lock (StatsLock) { AppSteam = false; }
                        return "{\"ok\":true,\"message\":\"Steam minimizado a la bandeja\"}";
                    }
                    Process.Start(@"C:\Program Files (x86)\Steam\steam.exe");
                    WaitAndPlaceAsync(FindVisibleSteamWindows, true, true);
                    return "{\"ok\":true,\"message\":\"Abriendo Steam\"}";
                }
                if (id == "discord")
                {
                    List<IntPtr> wins = FindVisibleWindowsForProcess("Discord", null, true);
                    if (wins.Count > 0)
                    {
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        lock (StatsLock) { AppDiscord = false; }
                        return "{\"ok\":true,\"message\":\"Discord minimizado a la bandeja\"}";
                    }
                    string discordDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
                    string rootExe = Path.Combine(discordDir, "Discord.exe");
                    string exeToRun = null;
                    if (File.Exists(rootExe))
                    {
                        exeToRun = rootExe;
                    }
                    else if (Directory.Exists(discordDir))
                    {
                        string[] appDirs = Directory.GetDirectories(discordDir, "app-*");
                        Array.Sort(appDirs);
                        for (int i = appDirs.Length - 1; i >= 0; i--)
                        {
                            string candidate = Path.Combine(appDirs[i], "Discord.exe");
                            if (File.Exists(candidate)) { exeToRun = candidate; break; }
                        }
                    }
                    if (exeToRun == null) return "{\"ok\":false,\"message\":\"No se encontró Discord.exe\"}";
                    ProcessStartInfo psi = new ProcessStartInfo(exeToRun);
                    psi.WorkingDirectory = Path.GetDirectoryName(exeToRun);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("Discord", null, false); }, true, true);
                    return "{\"ok\":true,\"message\":\"Abriendo Discord\"}";
                }
                if (id == "stremio")
                {
                    if (IsProcessRunning("stremio") || IsProcessRunning("stremio-shell"))
                    {
                        CloseProcessCleanly("stremio", "stremio-shell", "stremio-runtime");
                        lock (StatsLock) { AppStremio = false; }
                        lock (StremioAudioLock) { LastStremioOpen = false; }
                        bool restored = RestoreStremioAudioIfNeeded();
                        return "{\"ok\":true,\"message\":\"Cerrando Stremio" + (restored ? " · Audio restaurado" : "") + "\"}";
                    }

                    string curDev = AudioManager.GetDefaultPlaybackDeviceId();
                    string altDev = AudioManager.FindPlaybackDeviceIdByName("Altavoces 2.1");
                    bool switched = false;
                    if (!string.IsNullOrEmpty(altDev))
                    {
                        if (!string.Equals(curDev, altDev, StringComparison.OrdinalIgnoreCase))
                        {
                            lock (StremioAudioLock)
                            {
                                PrevAudioBeforeStremio = curDev;
                                StremioAudioSwitched = !string.IsNullOrEmpty(curDev);
                            }
                            AudioManager.SelectPlaybackDevice(altDev);
                            switched = true;
                        }
                    }
                    lock (StremioAudioLock)
                    {
                        StremioLaunchUtc = DateTime.UtcNow;
                        LastStremioOpen = true;
                    }

                    Process.Start(@"C:\Users\Guiie\AppData\Local\Programs\LNV\Stremio-4\stremio.exe");
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            for (int i = 0; i < 60; i++)
                            {
                                List<IntPtr> w = FindVisibleWindowsForProcess("stremio", null, false);
                                if (w.Count == 0) w = FindVisibleWindowsForProcess("stremio-shell", null, false);
                                if (w.Count > 0)
                                {
                                    PlaceWindowOnScreen(w[0], false, true);
                                    Thread.Sleep(1500);
                                    SetForegroundWindow(w[0]);
                                    Thread.Sleep(200);
                                    keybd_event(VK_F, 0, 0, UIntPtr.Zero);
                                    Thread.Sleep(40);
                                    keybd_event(VK_F, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                                    break;
                                }
                                Thread.Sleep(250);
                            }
                        }
                        catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Abriendo Stremio" + (switched ? " · Altavoces 2.1" : "") + "\"}";
                }
                if (id == "swgoh")
                {
                    if (IsProcessRunning("SWGoH"))
                    {
                        CloseProcessCleanly("SWGoH");
                        lock (StatsLock) { AppSwgoh = false; }
                        lock (SwgohEaLock) { LastSwgohOpen = false; }
                        HideEaDesktopAfterSwgohCloseAsync();
                        return "{\"ok\":true,\"message\":\"Cerrando SWGoH\"}";
                    }
                    lock (SwgohEaLock) { SwgohLaunchUtc = DateTime.UtcNow; }
                    ProcessStartInfo psi = new ProcessStartInfo(@"E:\Program Files\EA Games\SWGoH\SWGoH.exe");
                    psi.WorkingDirectory = @"E:\Program Files\EA Games\SWGoH";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("SWGoH", null, false); }, false, true);
                    return "{\"ok\":true,\"message\":\"Abriendo SWGoH\"}";
                }
                if (id == "ytmusic")
                {
                    List<IntPtr> wins = FindVisibleWindowsForProcess("chrome", "YouTube Music", false);
                    if (wins.Count > 0)
                    {
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        lock (StatsLock) { AppYtMusic = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando YouTube Music\"}";
                    }
                    string chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
                    if (!File.Exists(chrome)) chrome = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
                    ProcessStartInfo psi = new ProcessStartInfo(chrome, "--profile-directory=Default --app-id=cinhimbnkkaeohfgghhklpknlkffjgod");
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("chrome", "YouTube Music", false); }, true, true);
                    return "{\"ok\":true,\"message\":\"Abriendo YouTube Music\"}";
                }
                if (id == "mutemic")
                {
                    bool newMuted = AudioManager.ToggleMicMute();
                    lock (StatsLock) { MicMuted = newMuted; }
                    return "{\"ok\":true,\"micMuted\":" + (newMuted ? "true" : "false") + ",\"message\":\"" + (newMuted ? "Micrófono silenciado" : "Micrófono activo") + "\"}";
                }
                if (id == "discordmute")
                {
                    if (DiscordRpcManager.IsConnected)
                    {
                        bool newM = DiscordRpcManager.ToggleMute();
                        return "{\"ok\":true,\"discordMuted\":" + (newM ? "true" : "false") + ",\"message\":\"" + (newM ? "Discord: Silenciado" : "Discord: Mic activo") + "\"}";
                    }
                    SendCtrlShiftKey(VK_M);
                    return "{\"ok\":true,\"message\":\"Discord: Silenciar (Ctrl+Shift+M)\"}";
                }
                if (id == "discorddeafen")
                {
                    if (DiscordRpcManager.IsConnected)
                    {
                        bool newD = DiscordRpcManager.ToggleDeafen();
                        return "{\"ok\":true,\"discordDeafened\":" + (newD ? "true" : "false") + ",\"message\":\"" + (newD ? "Discord: Ensordecido" : "Discord: Audio activo") + "\"}";
                    }
                    SendCtrlShiftKey(VK_D);
                    return "{\"ok\":true,\"message\":\"Discord: Ensordecer (Ctrl+Shift+D)\"}";
                }
                if (id == "project")
                {
                    SendWinKey(VK_P);
                    return "{\"ok\":true,\"message\":\"Cambiar pantalla (Win+P)\"}";
                }
                if (id == "desktop")
                {
                    SendWinKey(VK_D);
                    return "{\"ok\":true,\"message\":\"Mostrar escritorio\"}";
                }
                if (id == "taskmgr")
                {
                    if (IsProcessRunning("Taskmgr"))
                    {
                        List<IntPtr> wins = FindVisibleWindowsForProcess("Taskmgr", null, false);
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        CloseProcessCleanly("Taskmgr");
                        lock (StatsLock) { AppTaskMgr = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando Administrador de tareas\"}";
                    }
                    ProcessStartInfo psi = new ProcessStartInfo("taskmgr.exe");
                    psi.UseShellExecute = true;
                    psi.WindowStyle = ProcessWindowStyle.Maximized;
                    Process.Start(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("Taskmgr", null, false); }, true, true);
                    return "{\"ok\":true,\"message\":\"Abriendo Administrador de tareas\"}";
                }
                if (id == "monitoroff")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        Thread.Sleep(250);
                        try { SendMessage(HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, new IntPtr(2)); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Apagando monitor...\"}";
                }
                if (id == "switchaudio")
                {
                    string devName = AudioManager.CyclePlaybackDevice();
                    return "{\"ok\":true,\"message\":\"Audio: " + Esc(devName) + "\"}";
                }
                if (id == "screenshot")
                {
                    TriggerScreenshot();
                    return "{\"ok\":true,\"message\":\"Captura guardada\"}";
                }
                if (id == "lock")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        Thread.Sleep(200);
                        try { LockWorkStation(); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Bloqueando PC...\"}";
                }
                if (id == "sleep")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        Thread.Sleep(400);
                        try { Application.SetSuspendState(PowerState.Suspend, false, false); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Suspendiendo PC...\"}";
                }
                if (id == "restart")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        Thread.Sleep(400);
                        try { Process.Start("shutdown", "/r /t 0"); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Reiniciando PC...\"}";
                }
                if (id == "shutdown")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        Thread.Sleep(400);
                        try { Process.Start("shutdown", "/s /t 0"); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Apagando PC...\"}";
                }
                return "{\"ok\":false,\"message\":\"Acción desconocida\"}";
            }
            catch (Exception ex)
            {
                return "{\"ok\":false,\"message\":\"" + Esc(ex.Message) + "\"}";
            }
        }

        private static string GetQueryParam(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return "";
            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                if (eq > 0)
                {
                    string k = pairs[i].Substring(0, eq);
                    if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                    {
                        return Uri.UnescapeDataString(pairs[i].Substring(eq + 1));
                    }
                }
            }
            return "";
        }

        private static string ReadHttpHeaders(NetworkStream stream)
        {
            byte[] chunk = new byte[2048];
            using (MemoryStream ms = new MemoryStream(4096))
            {
                while (ms.Length < 32768)
                {
                    int n;
                    try
                    {
                        n = stream.Read(chunk, 0, chunk.Length);
                    }
                    catch
                    {
                        return null;
                    }
                    if (n <= 0)
                    {
                        if (ms.Length == 0) return null;
                        break;
                    }
                    ms.Write(chunk, 0, n);
                    byte[] arr = ms.GetBuffer();
                    int len = (int)ms.Length;
                    for (int i = Math.Max(3, len - n); i < len; i++)
                    {
                        if (arr[i - 3] == 13 && arr[i - 2] == 10 && arr[i - 1] == 13 && arr[i] == 10)
                        {
                            return Encoding.ASCII.GetString(arr, 0, i + 1);
                        }
                    }
                }
                if (ms.Length == 0) return null;
                return Encoding.ASCII.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            }
        }

        private static void HandleClient(object obj)
        {
            TcpClient client = (TcpClient)obj;
            try
            {
                client.NoDelay = true;
                client.SendTimeout = 4000;
                using (NetworkStream stream = client.GetStream())
                {
                    for (int reqCount = 0; reqCount < 100 && Program.Running; reqCount++)
                    {
                        client.ReceiveTimeout = (reqCount == 0) ? 3000 : 15000;
                        string request = ReadHttpHeaders(stream);
                        if (string.IsNullOrEmpty(request)) break;

                        string[] lines = request.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length == 0) break;
                        string firstLine = lines[0];
                        string[] reqParts = firstLine.Split(' ');
                        string rawPath = reqParts.Length >= 2 ? reqParts[1] : "/";
                        string path = rawPath;
                        string query = "";
                        int qIdx = rawPath.IndexOf('?');
                        if (qIdx >= 0)
                        {
                            path = rawPath.Substring(0, qIdx);
                            query = rawPath.Substring(qIdx + 1);
                        }

                        bool acceptGzip = false;
                        bool hasConnClose = false;
                        bool hasBody = false;
                        for (int i = 1; i < lines.Length; i++)
                        {
                            string ln = lines[i];
                            if (ln.StartsWith("Accept-Encoding:", StringComparison.OrdinalIgnoreCase)
                                && ln.IndexOf("gzip", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                acceptGzip = true;
                            }
                            else if (ln.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase)
                                && ln.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                hasConnClose = true;
                            }
                            else if (ln.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            {
                                int cl;
                                if (int.TryParse(ln.Substring("Content-Length:".Length).Trim(), out cl) && cl > 0)
                                {
                                    hasBody = true;
                                }
                            }
                        }
                        bool keepAlive = !hasConnClose && !hasBody;

                        if (path == "/api/stats")
                        {
                            string json = BuildStatsJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/widgets")
                        {
                            string json = WidgetManager.GetCachedJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/league")
                        {
                            string slug = GetQueryParam(query, "slug");
                            string json = WidgetManager.GetLeagueDetailJson(slug);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/match/summary")
                        {
                            string evId = GetQueryParam(query, "event");
                            string json = WidgetManager.GetMatchSummaryJson(evId);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/pip/status")
                        {
                            string json = PipManager.GetStatusJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/pip/stream")
                        {
                            string mode = GetQueryParam(query, "mode");
                            PipManager.StreamMjpeg(client, stream, mode);
                            return;
                        }
                        else if (path == "/api/pip/hide")
                        {
                            bool hide = GetQueryParam(query, "state") == "1";
                            PipManager.SetHiddenOnPc(hide);
                            string json = PipManager.GetStatusJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/pip/stop")
                        {
                            bool restore = GetQueryParam(query, "restore") == "1";
                            PipManager.StopStream(restore);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/media/cover")
                        {
                            string mime;
                            byte[] img = MediaManager.GetCoverBytes(out mime);
                            if (img != null && img.Length > 0)
                            {
                                SendResponse(stream, "200 OK", mime, img, false, keepAlive, 0);
                            }
                            else
                            {
                                SendResponse(stream, "204 No Content", "text/plain", new byte[0], false, keepAlive, 0);
                            }
                        }
                        else if (path == "/api/icon/swgoh")
                        {
                            byte[] img = GetSwgohIconPng();
                            if (img != null && img.Length > 0)
                            {
                                SendResponse(stream, "200 OK", "image/png", img, false, keepAlive, 3600);
                            }
                            else
                            {
                                SendResponse(stream, "404 Not Found", "text/plain", new byte[0], false, keepAlive, 0);
                            }
                        }
                        else if (path == "/api/media/playpause")
                        {
                            if (!MediaManager.Control("playpause")) SendMediaKey(VK_MEDIA_PLAY_PAUSE);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/media/next")
                        {
                            if (!MediaManager.Control("next")) SendMediaKey(VK_MEDIA_NEXT_TRACK);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/media/prev")
                        {
                            if (!MediaManager.Control("prev")) SendMediaKey(VK_MEDIA_PREV_TRACK);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/media/seek")
                        {
                            double val;
                            string deltaStr = GetQueryParam(query, "delta");
                            string posStr = GetQueryParam(query, "pos");
                            if (!string.IsNullOrEmpty(deltaStr) && double.TryParse(deltaStr, NumberStyles.Float, CultureInfo.InvariantCulture, out val))
                            {
                                MediaManager.SeekBy(val);
                            }
                            else if (!string.IsNullOrEmpty(posStr) && double.TryParse(posStr, NumberStyles.Float, CultureInfo.InvariantCulture, out val))
                            {
                                MediaManager.SeekTo(val);
                            }
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/volume")
                        {
                            int lvl;
                            if (int.TryParse(GetQueryParam(query, "level"), out lvl))
                            {
                                if (lvl < 0) lvl = 0;
                                if (lvl > 100) lvl = 100;
                                AudioManager.SetMasterVolume(lvl);
                                lock (StatsLock) { MasterVol = lvl; MasterMuted = false; }
                            }
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/volume/step")
                        {
                            int delta;
                            int newVol = MasterVol;
                            if (int.TryParse(GetQueryParam(query, "delta"), out delta))
                            {
                                int cur;
                                bool muted;
                                if (AudioManager.GetMasterVolume(out cur, out muted)) newVol = cur;
                                newVol += delta;
                                if (newVol < 0) newVol = 0;
                                if (newVol > 100) newVol = 100;
                                AudioManager.SetMasterVolume(newVol);
                                lock (StatsLock) { MasterVol = newVol; MasterMuted = false; }
                            }
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true,\"volume\":" + newVol + "}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/volume/mute")
                        {
                            bool m = AudioManager.ToggleMasterMute();
                            lock (StatsLock) { MasterMuted = m; }
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true,\"muted\":" + (m ? "true" : "false") + "}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/audio/devices")
                        {
                            string json = AudioManager.GetPlaybackDevicesJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/audio/select")
                        {
                            string devId = GetQueryParam(query, "id");
                            string devName = AudioManager.SelectPlaybackDevice(devId);
                            string resp = "{\"ok\":true,\"message\":\"Audio: " + Esc(devName) + "\"}";
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/audio/sessions")
                        {
                            string json = AudioManager.GetAppSessionsJson(LastActiveApp, AppYtMusic);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/audio/appvol")
                        {
                            string proc = GetQueryParam(query, "proc");
                            int lvl;
                            if (int.TryParse(GetQueryParam(query, "level"), out lvl))
                            {
                                AudioManager.SetAppVolume(proc, lvl);
                            }
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/audio/appmute")
                        {
                            string proc = GetQueryParam(query, "proc");
                            string resp = AudioManager.ToggleAppMute(proc);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/api/action")
                        {
                            string id = GetQueryParam(query, "id");
                            string resp = HandleAction(id);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/" || path == "/index.html")
                        {
                            ServeFile(stream, Path.Combine(BaseDir, "index.html"), "text/html; charset=utf-8", acceptGzip, keepAlive, 0);
                        }
                        else if (path == "/manifest.json")
                        {
                            ServeFile(stream, Path.Combine(BaseDir, "manifest.json"), "application/manifest+json; charset=utf-8", acceptGzip, keepAlive, 86400);
                        }
                        else if (path == "/icon.svg")
                        {
                            ServeFile(stream, Path.Combine(BaseDir, "icon.svg"), "image/svg+xml", acceptGzip, keepAlive, 86400);
                        }
                        else if (path.StartsWith("/trophies/"))
                        {
                            string fname = path.Substring("/trophies/".Length);
                            if (Regex.IsMatch(fname, "^[a-z0-9._-]+\\.png$"))
                            {
                                string full = Path.Combine(Path.Combine(BaseDir, "trophies"), fname);
                                ServeFile(stream, full, "image/png", false, keepAlive, 86400);
                            }
                            else
                            {
                                SendResponse(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found"), false, keepAlive, 0);
                            }
                        }
                        else
                        {
                            SendResponse(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found"), false, keepAlive, 0);
                        }

                        if (!keepAlive) break;
                    }
                }
            }
            catch { }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static void ServeFile(NetworkStream stream, string filePath, string contentType, bool allowGzip, bool keepAlive, int cacheSeconds)
        {
            if (File.Exists(filePath))
            {
                byte[] data = File.ReadAllBytes(filePath);
                SendResponse(stream, "200 OK", contentType, data, allowGzip, keepAlive, cacheSeconds);
            }
            else
            {
                SendResponse(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("File not found: " + Path.GetFileName(filePath)), false, keepAlive, 0);
            }
        }

        private static void SendResponse(NetworkStream stream, string status, string contentType, byte[] body, bool allowGzip, bool keepAlive, int cacheSeconds)
        {
            byte[] outBody = body;
            bool useGzip = false;
            if (allowGzip && body.Length >= 1024 && (contentType.StartsWith("application/json") || contentType.StartsWith("text/")))
            {
                using (MemoryStream gzMs = new MemoryStream())
                {
                    using (GZipStream gz = new GZipStream(gzMs, CompressionMode.Compress, true))
                    {
                        gz.Write(body, 0, body.Length);
                    }
                    byte[] compressed = gzMs.ToArray();
                    if (compressed.Length < body.Length)
                    {
                        outBody = compressed;
                        useGzip = true;
                    }
                }
            }

            string cacheHdr = cacheSeconds > 0
                ? ("public, max-age=" + cacheSeconds)
                : "no-cache, no-store, must-revalidate";
            string connHdr = keepAlive
                ? "Connection: keep-alive\r\nKeep-Alive: timeout=15, max=100\r\n"
                : "Connection: close\r\n";
            string gzHdr = useGzip ? "Content-Encoding: gzip\r\nVary: Accept-Encoding\r\n" : "";

            string headers =
                "HTTP/1.1 " + status + "\r\n" +
                "Content-Type: " + contentType + "\r\n" +
                gzHdr +
                "Content-Length: " + outBody.Length + "\r\n" +
                "Cache-Control: " + cacheHdr + "\r\n" +
                "Access-Control-Allow-Origin: *\r\n" +
                "Cross-Origin-Resource-Policy: cross-origin\r\n" +
                connHdr + "\r\n";
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            stream.Write(headerBytes, 0, headerBytes.Length);
            if (outBody.Length > 0) stream.Write(outBody, 0, outBody.Length);
            stream.Flush();
        }

        private static string ReadAnsiString(byte[] data, int offset, int maxLen)
        {
            int len = 0;
            while (len < maxLen && offset + len < data.Length && data[offset + len] != 0) len++;
            return Encoding.Default.GetString(data, offset, len).Trim();
        }

        private static void ReadAfterburner(Dictionary<string, double> ab)
        {
            try
            {
                using (MemoryMappedFile mmf = MemoryMappedFile.OpenExisting("MAHMSharedMemory", MemoryMappedFileRights.Read))
                using (MemoryMappedViewAccessor acc = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    uint sig = acc.ReadUInt32(0);
                    if (sig != 0x4D41484D) return;
                    uint headerSize = acc.ReadUInt32(8);
                    uint numEntries = acc.ReadUInt32(12);
                    uint entrySize = acc.ReadUInt32(16);

                    if (numEntries > 512 || entrySize < 1304 || entrySize > 8192) return;

                    byte[] nameBuf = new byte[260];
                    for (uint i = 0; i < numEntries; i++)
                    {
                        long pos = headerSize + (long)i * entrySize;
                        acc.ReadArray(pos, nameBuf, 0, 260);
                        string name = ReadAnsiString(nameBuf, 0, 260);
                        float val = acc.ReadSingle(pos + 1300);
                        if (float.IsNaN(val) || float.IsInfinity(val) || val >= 3.4e38f) continue;

                        string key = name.ToLowerInvariant();
                        if (!ab.ContainsKey(key)) ab[key] = val;
                    }
                }
            }
            catch { }
        }

        private static void ReadRtss(out double fps, out double frametime, out string appName)
        {
            fps = -1;
            frametime = -1;
            appName = "";
            try
            {
                using (MemoryMappedFile mmf = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.Read))
                using (MemoryMappedViewAccessor acc = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    uint sig = acc.ReadUInt32(0);
                    if (sig != 0x52545353) return;
                    uint appEntrySize = acc.ReadUInt32(8);
                    uint appArrOffset = acc.ReadUInt32(12);
                    uint appArrSize = acc.ReadUInt32(16);
                    if (appArrSize > 512 || appEntrySize < 284) return;

                    uint nowTick = unchecked((uint)Environment.TickCount);
                    byte[] nameBuf = new byte[260];
                    uint bestTime = 0;

                    for (uint i = 0; i < appArrSize; i++)
                    {
                        long pos = appArrOffset + (long)i * appEntrySize;
                        uint pid = acc.ReadUInt32(pos);
                        if (pid == 0) continue;

                        uint t0 = acc.ReadUInt32(pos + 268);
                        uint t1 = acc.ReadUInt32(pos + 272);
                        uint frames = acc.ReadUInt32(pos + 276);
                        uint ftUs = acc.ReadUInt32(pos + 280);

                        if (frames == 0 || t1 <= t0) continue;
                        uint age = unchecked(nowTick - t1);
                        if (age > 3000) continue;

                        if (t1 >= bestTime)
                        {
                            bestTime = t1;
                            fps = (frames * 1000.0) / (t1 - t0);
                            frametime = ftUs > 0 ? (ftUs / 1000.0) : (1000.0 / fps);
                            acc.ReadArray(pos + 4, nameBuf, 0, 260);
                            string fullPath = ReadAnsiString(nameBuf, 0, 260);
                            try { appName = Path.GetFileNameWithoutExtension(fullPath); } catch { appName = fullPath; }
                        }
                    }
                }
            }
            catch { }
        }

        private static double GetAb(Dictionary<string, double> ab, params string[] keys)
        {
            foreach (string k in keys)
            {
                double v;
                if (ab.TryGetValue(k, out v)) return v;
            }
            return -1;
        }

        private static string Fmt(double v, int dec)
        {
            if (v < 0 || double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("F" + dec, CultureInfo.InvariantCulture);
        }

        public static string Esc(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "");
        }

        public static string GetStatusSummary()
        {
            Dictionary<string, double> ab = new Dictionary<string, double>();
            ReadAfterburner(ab);
            bool nv;
            lock (StatsLock) { nv = NvAvailable; }
            return "NVIDIA: " + (nv ? "OK" : "No") + "   |   MSI Afterburner: " + (ab.Count > 0 ? "Conectado" : "Cerrado");
        }

        public static string BuildStatsJson()
        {
            Dictionary<string, double> ab = new Dictionary<string, double>();
            ReadAfterburner(ab);
            bool abActive = ab.Count > 0;

            double rtssFps, rtssFt;
            string activeApp;
            ReadRtss(out rtssFps, out rtssFt, out activeApp);

            double gpuTemp, gpuUsage, vramUsedMB, vramTotalMB, gpuClock, gpuFan, gpuPower;
            double cpuUsage, ramUsedGB, ramTotalGB, ramPct;
            double dCFree, dCTot, dCUsed, dCAct, dEFree, dETot, dEUsed, dEAct, nDown, nUp;
            string cpuName, gpuName;
            bool nvOk, mMuted, micM;
            bool aSteam, aDiscord, aSwgoh, aStremio, aYtMusic, aTaskMgr;
            int mVol;

            LastActiveApp = activeApp ?? "";

            lock (StatsLock)
            {
                nvOk = NvAvailable;
                cpuName = CpuName;
                gpuName = GpuName;
                gpuTemp = NvGpuTemp;
                gpuUsage = NvGpuUsage;
                vramUsedMB = NvVramUsedMB;
                vramTotalMB = NvVramTotalMB;
                gpuClock = NvGpuClock;
                gpuFan = NvGpuFan;
                gpuPower = NvGpuPower;
                cpuUsage = CpuUsageWin;
                ramUsedGB = RamUsedGB;
                ramTotalGB = RamTotalGB;
                ramPct = RamPercent;
                dCFree = DiskCFreeGB;
                dCTot = DiskCTotalGB;
                dCUsed = DiskCUsedPct;
                dCAct = DiskCActivePct;
                dEFree = DiskEFreeGB;
                dETot = DiskETotalGB;
                dEUsed = DiskEUsedPct;
                dEAct = DiskEActivePct;
                nDown = NetDownMbps;
                nUp = NetUpMbps;
                mVol = MasterVol;
                mMuted = MasterMuted;
                micM = MicMuted;
                aSteam = AppSteam;
                aDiscord = AppDiscord;
                aSwgoh = AppSwgoh;
                aStremio = AppStremio;
                aYtMusic = AppYtMusic;
                aTaskMgr = AppTaskMgr;
            }

            double cpuTemp = GetAb(ab, "cpu temperature", "cpu package temperature");
            double cpuClock = GetAb(ab, "cpu clock");
            double cpuPower = GetAb(ab, "cpu power");
            double abCpuUsage = GetAb(ab, "cpu usage");
            if (abCpuUsage >= 0) cpuUsage = abCpuUsage;

            double abGpuTemp = GetAb(ab, "gpu temperature", "gpu1 temperature");
            if (abGpuTemp >= 0) gpuTemp = abGpuTemp;
            double abGpuUsage = GetAb(ab, "gpu usage", "gpu1 usage");
            if (abGpuUsage >= 0) gpuUsage = abGpuUsage;
            double abVram = GetAb(ab, "memory usage", "gpu1 memory usage");
            if (abVram >= 0) vramUsedMB = abVram;
            double abGpuClock = GetAb(ab, "core clock", "gpu1 core clock");
            if (abGpuClock >= 0) gpuClock = abGpuClock;
            double abGpuFan = GetAb(ab, "fan speed", "gpu1 fan speed");
            if (abGpuFan >= 0) gpuFan = abGpuFan;
            double abGpuPower = GetAb(ab, "power", "gpu1 power");
            if (abGpuPower >= 0) gpuPower = abGpuPower;

            double fps = rtssFps;
            double frametime = rtssFt;
            if (fps < 0)
            {
                double abFps = GetAb(ab, "framerate");
                if (abFps > 0) fps = abFps;
                double abFt = GetAb(ab, "frametime");
                if (abFt > 0) frametime = abFt;
            }
            double fps1Low = GetAb(ab, "framerate 1% low");
            double fps01Low = GetAb(ab, "framerate 0.1% low");
            double fpsAvg = GetAb(ab, "framerate avg");
            double fpsMin = GetAb(ab, "framerate min");
            double fpsMax = GetAb(ab, "framerate max");

            long tsMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            long uiVer = 0;
            try
            {
                string idxPath = Path.Combine(BaseDir, "index.html");
                if (File.Exists(idxPath)) uiVer = File.GetLastWriteTimeUtc(idxPath).Ticks / 10000L;
            }
            catch { }

            long navSeq;
            int navSteps;
            GetRemoteNavState(out navSeq, out navSteps);

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"timestamp\":").Append(tsMs).Append(",");
            sb.Append("\"uiVersion\":").Append(uiVer).Append(",");
            sb.Append("\"theme\":\"").Append(Esc(CurrentTheme)).Append("\",");
            sb.Append("\"afterburner\":").Append(abActive ? "true" : "false").Append(",");
            sb.Append("\"rtss\":").Append((rtssFps >= 0) ? "true" : "false").Append(",");
            sb.Append("\"nvidia\":").Append(nvOk ? "true" : "false").Append(",");
            sb.Append("\"pipActive\":").Append(PipManager.HasActivePipCached() ? "true" : "false").Append(",");
            sb.Append("\"remoteNav\":{\"seq\":").Append(navSeq).Append(",\"steps\":").Append(navSteps).Append(",\"ok\":").Append(RemoteHotkeysOk ? "true" : "false").Append("},");
            sb.Append("\"activeApp\":\"").Append(Esc(activeApp)).Append("\",");
            sb.Append("\"fps\":").Append(Fmt(fps, 0)).Append(",");
            sb.Append("\"fpsAvg\":").Append(Fmt(fpsAvg, 0)).Append(",");
            sb.Append("\"fpsMin\":").Append(Fmt(fpsMin, 0)).Append(",");
            sb.Append("\"fpsMax\":").Append(Fmt(fpsMax, 0)).Append(",");
            sb.Append("\"fps1Low\":").Append(Fmt(fps1Low, 0)).Append(",");
            sb.Append("\"fps01Low\":").Append(Fmt(fps01Low, 0)).Append(",");
            sb.Append("\"frametime\":").Append(Fmt(frametime, 1)).Append(",");

            sb.Append("\"gpu\":{");
            sb.Append("\"name\":\"").Append(Esc(gpuName)).Append("\",");
            sb.Append("\"temp\":").Append(Fmt(gpuTemp, 0)).Append(",");
            sb.Append("\"usage\":").Append(Fmt(gpuUsage, 0)).Append(",");
            sb.Append("\"vramUsedGB\":").Append(vramUsedMB >= 0 ? Fmt(vramUsedMB / 1024.0, 2) : "null").Append(",");
            sb.Append("\"vramTotalGB\":").Append(vramTotalMB >= 0 ? Fmt(vramTotalMB / 1024.0, 1) : "null").Append(",");
            sb.Append("\"clock\":").Append(Fmt(gpuClock, 0)).Append(",");
            sb.Append("\"fan\":").Append(Fmt(gpuFan, 0)).Append(",");
            sb.Append("\"power\":").Append(Fmt(gpuPower, 0));
            sb.Append("},");

            sb.Append("\"cpu\":{");
            sb.Append("\"name\":\"").Append(Esc(cpuName)).Append("\",");
            sb.Append("\"temp\":").Append(Fmt(cpuTemp, 0)).Append(",");
            sb.Append("\"usage\":").Append(Fmt(cpuUsage, 0)).Append(",");
            sb.Append("\"clock\":").Append(Fmt(cpuClock, 0)).Append(",");
            sb.Append("\"power\":").Append(Fmt(cpuPower, 0));
            sb.Append("},");

            sb.Append("\"ram\":{");
            sb.Append("\"usedGB\":").Append(Fmt(ramUsedGB, 1)).Append(",");
            sb.Append("\"totalGB\":").Append(Fmt(ramTotalGB, 1)).Append(",");
            sb.Append("\"percent\":").Append(Fmt(ramPct, 0)).Append(",");
            sb.Append("\"speedMHz\":").Append(RamSpeedMHz > 0 ? RamSpeedMHz.ToString(CultureInfo.InvariantCulture) : "null");
            sb.Append("},");

            sb.Append("\"disks\":[");
            bool firstDisk = true;
            if (dCTot > 0)
            {
                sb.Append("{\"drive\":\"C:\",\"freeGB\":").Append(Fmt(dCFree, 0))
                  .Append(",\"totalGB\":").Append(Fmt(dCTot, 0))
                  .Append(",\"usedPct\":").Append(Fmt(dCUsed, 0))
                  .Append(",\"activePct\":").Append(Fmt(dCAct, 0)).Append("}");
                firstDisk = false;
            }
            if (dETot > 0)
            {
                if (!firstDisk) sb.Append(",");
                sb.Append("{\"drive\":\"E:\",\"freeGB\":").Append(Fmt(dEFree, 0))
                  .Append(",\"totalGB\":").Append(Fmt(dETot, 0))
                  .Append(",\"usedPct\":").Append(Fmt(dEUsed, 0))
                  .Append(",\"activePct\":").Append(Fmt(dEAct, 0)).Append("}");
            }
            sb.Append("],");

            sb.Append("\"net\":{");
            sb.Append("\"downMbps\":").Append(Fmt(nDown, 2)).Append(",");
            sb.Append("\"upMbps\":").Append(Fmt(nUp, 2));
            sb.Append("},");

            sb.Append("\"audio\":{");
            sb.Append("\"volume\":").Append(mVol).Append(",");
            sb.Append("\"muted\":").Append(mMuted ? "true" : "false").Append(",");
            sb.Append("\"micMuted\":").Append(micM ? "true" : "false");
            sb.Append("},");

            sb.Append("\"apps\":{");
            sb.Append("\"steam\":").Append(aSteam ? "true" : "false").Append(",");
            sb.Append("\"discord\":").Append(aDiscord ? "true" : "false").Append(",");
            sb.Append("\"swgoh\":").Append(aSwgoh ? "true" : "false").Append(",");
            sb.Append("\"stremio\":").Append(aStremio ? "true" : "false").Append(",");
            sb.Append("\"ytmusic\":").Append(aYtMusic ? "true" : "false").Append(",");
            sb.Append("\"taskmgr\":").Append(aTaskMgr ? "true" : "false");
            sb.Append("},");

            sb.Append("\"discord\":").Append(DiscordRpcManager.BuildJson()).Append(",");

            sb.Append("\"media\":").Append(MediaManager.BuildJson());

            sb.Append("}");
            return sb.ToString();
        }
    }

    // ==================== LIVE WIDGETS MANAGER (WEATHER, FUTBOL) ====================
    static class WidgetManager
    {
        private static readonly object LockObj = new object();
        private static string CachedJson = "{\"ready\":false}";
        private static string City = "Tucumán";
        private static string Lat = "-26.816";
        private static string Lon = "-65.2154";
        private static bool GeoLoaded = false;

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
                if (!string.IsNullOrEmpty(f)) data[c] = f;
                liveFlags[c] = (data[c] != null && data[c].IndexOf("\"state\":\"in\"", StringComparison.OrdinalIgnoreCase) >= 0);
            });
        }

        private static void EnsureGeo()
        {
            if (GeoLoaded) return;
            string geo = FetchUrl("http://ip-api.com/json/?fields=city,lat,lon");
            if (!string.IsNullOrEmpty(geo))
            {
                Match mc = Regex.Match(geo, "\"city\"\\s*:\\s*\"([^\"]+)\"");
                Match mla = Regex.Match(geo, "\"lat\"\\s*:\\s*([-0-9.]+)");
                Match mlo = Regex.Match(geo, "\"lon\"\\s*:\\s*([-0-9.]+)");
                if (mc.Success) City = mc.Groups[1].Value;
                if (mla.Success) Lat = mla.Groups[1].Value;
                if (mlo.Success) Lon = mlo.Groups[1].Value;
                GeoLoaded = true;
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

            // 1) ARG + CONMEBOL
            string[] argSlugs = new string[] { "arg.1", "arg.copa", "conmebol.libertadores", "conmebol.sudamericana", "conmebol.recopa" };
            string[] argTags  = new string[] { "LPF", "COPA ARG.", "LIBERTADORES", "SUDAMERICANA", "RECOPA" };
            string[] argData  = new string[] { "null", "null", "null", "null", "null" };
            List<string> argHistory = new List<string>();

            // 2) BOCA JUNIORS + SAN MARTÍN DE TUCUMÁN extra schedules (team 5 & team 17814)
            string bocaLpfSchedule = "null";
            string bocaAllFixtures = "null";
            string smtArg2Schedule = "null";
            string smtAllFixtures = "null";
            string arg2Board = "null";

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

            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            ServicePointManager.DefaultConnectionLimit = 16;

            bool[] argLive = new bool[argSlugs.Length];
            bool arg2Live = false;
            bool[] selLive = new bool[selSlugs.Length];
            bool[] eurLive = new bool[eurSlugs.Length];
            bool[] otrosLive = new bool[otrosSlugs.Length];

            DateTime lastWeatherUtc = DateTime.MinValue;
            DateTime lastHistoryUtc = DateTime.MinValue;
            DateTime lastFullSweepUtc = DateTime.MinValue;

            while (Program.Running)
            {
                bool hasLiveMatch = false;
                try
                {
                    EnsureGeo();

                    bool doFullSweep = (lastFullSweepUtc == DateTime.MinValue || (DateTime.UtcNow - lastFullSweepUtc).TotalSeconds >= 90);
                    bool onlyLive = !doFullSweep;

                    // Refresh weather every 10 minutes
                    if ((DateTime.UtcNow - lastWeatherUtc).TotalSeconds >= 600 || lastWeather == "null")
                    {
                        string wUrl = "https://api.open-meteo.com/v1/forecast?latitude=" + Lat +
                                      "&longitude=" + Lon +
                                      "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day" +
                                      "&hourly=temperature_2m,precipitation_probability,weather_code,is_day" +
                                      "&daily=weather_code,temperature_2m_max,temperature_2m_min,apparent_temperature_max,apparent_temperature_min,precipitation_probability_max,precipitation_sum,wind_speed_10m_max,uv_index_max,sunrise,sunset&timezone=auto&forecast_days=7";
                        string w = FetchUrl(wUrl);
                        if (!string.IsNullOrEmpty(w))
                        {
                            lastWeather = w;
                            lastWeatherUtc = DateTime.UtcNow;
                        }
                    }

                    // Fetch current scoreboards in parallel (all leagues every 90s, LIVE-only leagues every 5s)
                    FetchScoreboardsParallel(argSlugs, argData, argLive, onlyLive);

                    // Fetch live Primera Nacional scoreboard (filtered for San Martin de Tucuman id=17814)
                    if (!onlyLive || arg2Live)
                    {
                        string fArg2 = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/arg.2/scoreboard");
                        if (!string.IsNullOrEmpty(fArg2)) arg2Board = fArg2;
                        arg2Live = (arg2Board.IndexOf("\"17814\"", StringComparison.Ordinal) >= 0 && arg2Board.IndexOf("\"state\":\"in\"", StringComparison.OrdinalIgnoreCase) >= 0);
                    }

                    FetchScoreboardsParallel(selSlugs, selData, selLive, onlyLive);
                    FetchScoreboardsParallel(eurSlugs, eurData, eurLive, onlyLive);
                    FetchScoreboardsParallel(otrosSlugs, otrosData, otrosLive, onlyLive);

                    if (doFullSweep) lastFullSweepUtc = DateTime.UtcNow;

                    if (arg2Live) hasLiveMatch = true;
                    for (int c = 0; c < argLive.Length; c++) if (argLive[c]) hasLiveMatch = true;
                    for (int c = 0; c < selLive.Length; c++) if (selLive[c]) hasLiveMatch = true;
                    for (int c = 0; c < eurLive.Length; c++) if (eurLive[c]) hasLiveMatch = true;
                    for (int c = 0; c < otrosLive.Length; c++) if (otrosLive[c]) hasLiveMatch = true;

                    // Fetch deeper history & Boca / San Martin (T) full schedules every 15 minutes
                    if ((DateTime.UtcNow - lastHistoryUtc).TotalSeconds >= 900 || argHistory.Count == 0)
                    {
                        string bLpf = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/arg.1/teams/5/schedule");
                        if (!string.IsNullOrEmpty(bLpf)) bocaLpfSchedule = bLpf;

                        string bFix = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/5/schedule?fixture=true");
                        if (!string.IsNullOrEmpty(bFix)) bocaAllFixtures = bFix;

                        string sArg2 = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/arg.2/teams/17814/schedule");
                        if (!string.IsNullOrEmpty(sArg2)) smtArg2Schedule = sArg2;

                        string sFix = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/17814/schedule?fixture=true");
                        if (!string.IsNullOrEmpty(sFix)) smtAllFixtures = sFix;

                        List<string> newArgHist = new List<string>();
                        int[] pastCounts   = new int[] { 6, 2, 2, 2, 1 };
                        int[] futureCounts = new int[] { 4, 3, 2, 2, 3 };
                        for (int c = 0; c < argSlugs.Length; c++)
                        {
                            if (argData[c] == "null") continue;
                            List<string> cDates = ExtractRecentCalendarDates(argData[c], pastCounts[c], futureCounts[c]);
                            for (int d = 0; d < cDates.Count; d++)
                            {
                                string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + argSlugs[c] + "/scoreboard?dates=" + cDates[d]);
                                if (!string.IsNullOrEmpty(hJson))
                                {
                                    newArgHist.Add("{\"tag\":\"" + argTags[c] + "\",\"data\":" + hJson + "}");
                                }
                            }
                        }
                        if (newArgHist.Count > 0) argHistory = newArgHist;

                        List<string> newSelHist = new List<string>();
                        if (selData[6] != "null") // fifa.friendly calendar backfill
                        {
                            List<string> fDates = ExtractRecentCalendarDates(selData[6], 3, 5);
                            for (int d = 0; d < fDates.Count; d++)
                            {
                                string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/fifa.friendly/scoreboard?dates=" + fDates[d]);
                                if (!string.IsNullOrEmpty(hJson))
                                {
                                    newSelHist.Add("{\"tag\":\"AMISTOSO\",\"data\":" + hJson + "}");
                                }
                            }
                        }
                        if (newSelHist.Count > 0) selHistory = newSelHist;

                        // Fetch upcoming European League dates + Champions/Europa League matchdays over next 14 days
                        List<string> newEurHist = new List<string>();
                        for (int c = 2; c < eurSlugs.Length; c++)
                        {
                            if (eurData[c] == "null") continue;
                            List<string> eDates = ExtractRecentCalendarDates(eurData[c], 0, 3);
                            for (int d = 0; d < eDates.Count; d++)
                            {
                                string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + eurSlugs[c] + "/scoreboard?dates=" + eDates[d]);
                                if (!string.IsNullOrEmpty(hJson))
                                {
                                    newEurHist.Add("{\"tag\":\"" + eurTags[c] + "\",\"data\":" + hJson + "}");
                                }
                            }
                        }
                        DateTime nowLocal = DateTime.Now;
                        for (int offset = 0; offset <= 14; offset++)
                        {
                            DateTime dt = nowLocal.AddDays(offset);
                            if (dt.DayOfWeek == DayOfWeek.Tuesday || dt.DayOfWeek == DayOfWeek.Wednesday)
                            {
                                string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/uefa.champions/scoreboard?dates=" + dt.ToString("yyyyMMdd"));
                                if (!string.IsNullOrEmpty(hJson) && hJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                                {
                                    newEurHist.Add("{\"tag\":\"CHAMPIONS\",\"data\":" + hJson + "}");
                                }
                            }
                            if (dt.DayOfWeek == DayOfWeek.Thursday)
                            {
                                string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/uefa.europa/scoreboard?dates=" + dt.ToString("yyyyMMdd"));
                                if (!string.IsNullOrEmpty(hJson) && hJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                                {
                                    newEurHist.Add("{\"tag\":\"EUROPA LG\",\"data\":" + hJson + "}");
                                }
                            }
                        }
                        if (newEurHist.Count > 0) eurHistory = newEurHist;

                        // Fetch upcoming dates for OTROS leagues so future fixtures dominate over finished matches
                        List<string> newOtrosHist = new List<string>();
                        for (int c = 0; c < otrosSlugs.Length; c++)
                        {
                            if (otrosData[c] == "null") continue;
                            List<string> oDates = ExtractRecentCalendarDates(otrosData[c], 0, 5);
                            for (int d = 0; d < oDates.Count; d++)
                            {
                                string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + otrosSlugs[c] + "/scoreboard?dates=" + oDates[d]);
                                if (!string.IsNullOrEmpty(hJson) && hJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                                {
                                    newOtrosHist.Add("{\"tag\":\"" + otrosTags[c] + "\",\"data\":" + hJson + "}");
                                }
                            }
                        }
                        if (newOtrosHist.Count > 0) otrosHistory = newOtrosHist;

                        lastHistoryUtc = DateTime.UtcNow;
                    }

                    long tsMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ready\":true,");
                    sb.Append("\"updatedAt\":").Append(tsMs).Append(",");
                    sb.Append("\"hasLive\":").Append(hasLiveMatch ? "true" : "false").Append(",");
                    sb.Append("\"city\":\"").Append(Program.Esc(City)).Append("\",");
                    sb.Append("\"weather\":").Append(lastWeather).Append(",");

                    // Grouped football lists
                    sb.Append("\"futbolLists\":{");

                    sb.Append("\"arg\":[");
                    for (int c = 0; c < argSlugs.Length; c++)
                    {
                        if (c > 0) sb.Append(",");
                        sb.Append("{\"tag\":\"").Append(argTags[c]).Append("\",\"data\":").Append(argData[c]).Append("}");
                    }
                    for (int h = 0; h < argHistory.Count; h++) sb.Append(",").Append(argHistory[h]);
                    sb.Append("],");

                    sb.Append("\"boca\":[");
                    sb.Append("{\"tag\":\"BOCA\",\"data\":").Append(bocaAllFixtures).Append("},");
                    sb.Append("{\"tag\":\"LPF\",\"data\":").Append(bocaLpfSchedule).Append("},");
                    sb.Append("{\"tag\":\"PRIMERA NAC.\",\"data\":").Append(arg2Board).Append("},");
                    sb.Append("{\"tag\":\"SAN MARTÍN\",\"data\":").Append(smtAllFixtures).Append("},");
                    sb.Append("{\"tag\":\"PRIMERA NAC.\",\"data\":").Append(smtArg2Schedule).Append("}");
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

                    lock (LockObj) { CachedJson = sb.ToString(); }
                }
                catch { }

                // Refresh every 5s (LIVE-only leagues) when a match is LIVE, otherwise full sweep every 90s
                int waitSec = hasLiveMatch ? 5 : 90;
                for (int i = 0; i < waitSec && Program.Running; i++) Thread.Sleep(1000);
            }
        }

        public static string GetCachedJson()
        {
            lock (LockObj) { return CachedJson; }
        }

        private class LeagueCacheEntry
        {
            public string Json;
            public DateTime FetchedUtc;
        }

        private static readonly object LeagueLock = new object();
        private static readonly Dictionary<string, LeagueCacheEntry> LeagueCache = new Dictionary<string, LeagueCacheEntry>(StringComparer.OrdinalIgnoreCase);

        private static bool IsAllowedLeagueSlug(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return false;
            string[] allowed = new string[]
            {
                "arg.1", "arg.copa", "conmebol.libertadores", "conmebol.sudamericana", "bra.1",
                "fifa.world", "conmebol.america", "uefa.euro", "global.finalissima", "fifa.worldq.conmebol",
                "uefa.champions", "uefa.europa", "eng.1", "esp.1", "ita.1", "ger.1"
            };
            for (int i = 0; i < allowed.Length; i++)
            {
                if (string.Equals(slug, allowed[i], StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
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

            string standings = FetchUrl("https://site.api.espn.com/apis/v2/sports/soccer/" + slug + "/standings");
            if (string.IsNullOrEmpty(standings)) standings = "null";

            string standingsApertura = "null";
            if (string.Equals(slug, "arg.1", StringComparison.OrdinalIgnoreCase))
            {
                string ap = FetchUrl("https://site.api.espn.com/apis/v2/sports/soccer/arg.1/standings?seasontype=1");
                if (!string.IsNullOrEmpty(ap)) standingsApertura = ap;
            }

            string statistics = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/statistics");
            if (string.IsNullOrEmpty(statistics)) statistics = "null";

            string mainBoard = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard");
            if (string.IsNullOrEmpty(mainBoard)) mainBoard = "null";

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
                    if (!string.IsNullOrEmpty(yJson) && yJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                    {
                        extraBoards.Add(yJson);
                    }
                }
            }

            if (extraBoards.Count == 0 && mainBoard != "null")
            {
                int pastDays = string.Equals(slug, "arg.1", StringComparison.OrdinalIgnoreCase) ? 9 : 2;
                int futureDays = string.Equals(slug, "arg.1", StringComparison.OrdinalIgnoreCase) ? 4 : 3;
                List<string> cDates = ExtractRecentCalendarDates(mainBoard, pastDays, futureDays);
                for (int d = 0; d < cDates.Count; d++)
                {
                    string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard?dates=" + cDates[d]);
                    if (!string.IsNullOrEmpty(hJson) && hJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                    {
                        extraBoards.Add(hJson);
                    }
                }
            }

            if (extraBoards.Count == 0 && (string.Equals(slug, "uefa.champions", StringComparison.OrdinalIgnoreCase) || string.Equals(slug, "uefa.europa", StringComparison.OrdinalIgnoreCase)))
            {
                DateTime nowLocal = DateTime.Now;
                bool isUcl = string.Equals(slug, "uefa.champions", StringComparison.OrdinalIgnoreCase);
                for (int offset = 0; offset <= 14; offset++)
                {
                    DateTime dt = nowLocal.AddDays(offset);
                    bool matchDay = isUcl
                        ? (dt.DayOfWeek == DayOfWeek.Tuesday || dt.DayOfWeek == DayOfWeek.Wednesday)
                        : (dt.DayOfWeek == DayOfWeek.Thursday);
                    if (!matchDay) continue;
                    string hJson = FetchUrl("https://site.api.espn.com/apis/site/v2/sports/soccer/" + slug + "/scoreboard?dates=" + dt.ToString("yyyyMMdd"));
                    if (!string.IsNullOrEmpty(hJson) && hJson.IndexOf("\"events\":[{", StringComparison.Ordinal) >= 0)
                    {
                        extraBoards.Add(hJson);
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
            lock (LeagueLock)
            {
                LeagueCacheEntry entry = new LeagueCacheEntry();
                entry.Json = result;
                entry.FetchedUtc = DateTime.UtcNow;
                LeagueCache[slug] = entry;
            }
            return result;
        }

        private static readonly object SummaryLock = new object();
        private static readonly Dictionary<string, LeagueCacheEntry> SummaryCache = new Dictionary<string, LeagueCacheEntry>(StringComparer.Ordinal);

        public static string GetMatchSummaryJson(string eventId)
        {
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
            if (string.IsNullOrEmpty(raw))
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

        public static void StreamMjpeg(TcpClient client, NetworkStream stream, string mode)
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
            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            byte[] crlf = new byte[] { 13, 10 };

            try
            {
                client.SendTimeout = 5000;
                byte[] hdr = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 200 OK\r\n" +
                    "Content-Type: multipart/x-mixed-replace; boundary=pcmframe\r\n" +
                    "Cache-Control: no-store, no-cache, must-revalidate\r\n" +
                    "Pragma: no-cache\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Cross-Origin-Resource-Policy: cross-origin\r\n" +
                    "Connection: close\r\n\r\n");
                stream.Write(hdr, 0, hdr.Length);
                stream.Flush();

                Stopwatch sw = new Stopwatch();
                while (Program.IsRunning() && Interlocked.Read(ref ActiveStreamId) == myId)
                {
                    sw.Restart();
                    string title;
                    int w, h;
                    IntPtr hwnd = FindPipWindow(out title, out w, out h);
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
                try { ep.Dispose(); } catch { }
            }
        }
    }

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

    // ==================== WINDOWS SMTC MEDIA MANAGER ====================
    static class MediaManager
    {
        private static readonly object LockObj = new object();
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
            ManualResetEvent ev = new ManualResetEvent(false);
            op.Completed = delegate { try { ev.Set(); } catch { } };
            if (op.Status == Windows.Foundation.AsyncStatus.Started) ev.WaitOne(2000);
            ev.Dispose();
            if (op.Status == Windows.Foundation.AsyncStatus.Completed) return op.GetResults();
            return default(T);
        }

        private static uint AwaitLoad(DataReaderLoadOperation op)
        {
            if (op == null) return 0;
            ManualResetEvent ev = new ManualResetEvent(false);
            op.Completed = delegate { try { ev.Set(); } catch { } };
            if (op.Status == Windows.Foundation.AsyncStatus.Started) ev.WaitOne(2000);
            ev.Dispose();
            if (op.Status == Windows.Foundation.AsyncStatus.Completed) return op.GetResults();
            return 0;
        }

        public static void Init()
        {
            try
            {
                Manager = AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            }
            catch { }
        }

        private static GlobalSystemMediaTransportControlsSession PickSession()
        {
            if (Manager == null) Init();
            if (Manager == null) return null;
            try
            {
                GlobalSystemMediaTransportControlsSession cur = Manager.GetCurrentSession();
                if (cur != null) return cur;
                var sessions = Manager.GetSessions();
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
                string title = (props != null && props.Title != null) ? props.Title.Trim() : "";
                string artist = (props != null && props.Artist != null) ? props.Artist.Trim() : "";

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
                bool trackChanged = (trackKey != LastTrackKey);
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
                lock (LockObj)
                {
                    PositionSec = target;
                    LastTimelineUtc = DateTime.UtcNow;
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
                lock (LockObj)
                {
                    PositionSec = target;
                    LastTimelineUtc = DateTime.UtcNow;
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

    // ==================== WINDOWS CORE AUDIO COM INTEROP ====================
    static class AudioManager
    {
        private const int eRender = 0;
        private const int eCapture = 1;
        private const int eConsole = 0;
        private const int eMultimedia = 1;
        private const int eCommunications = 2;
        private const uint DEVICE_STATE_ACTIVE = 0x00000001;
        private const int CLSCTX_ALL = 23;

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            int GetCount(out uint pcDevices);
            int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            int GetState(out uint pdwState);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pwszVal;
        }

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            int GetCount(out uint cProps);
            int GetAt(uint iProp, out PROPERTYKEY pkey);
            int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        private class PolicyConfigClientCom { }

        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            int GetMixFormat(string pszDeviceName, IntPtr ppFormat);
            int GetDeviceFormat(string pszDeviceName, int bDefault, IntPtr ppFormat);
            int ResetDeviceFormat(string pszDeviceName);
            int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
            int GetProcessingPeriod(string pszDeviceName, int bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
            int SetProcessingPeriod(string pszDeviceName, IntPtr pmftPeriod);
            int GetShareMode(string pszDeviceName, IntPtr pMode);
            int SetShareMode(string pszDeviceName, IntPtr mode);
            int GetPropertyValue(string pszDeviceName, ref PROPERTYKEY key, out PROPVARIANT pv);
            int SetPropertyValue(string pszDeviceName, ref PROPERTYKEY key, ref PROPVARIANT pv);
            int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
            int SetEndpointVisibility(string pszDeviceName, int bVisible);
        }

        private static IAudioEndpointVolume GetEndpointVolume(int dataFlow)
        {
            IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice device;
            enumerator.GetDefaultAudioEndpoint(dataFlow, eMultimedia, out device);
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object obj;
            device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out obj);
            return (IAudioEndpointVolume)obj;
        }

        public static bool GetMasterVolume(out int pct, out bool muted)
        {
            pct = 50;
            muted = false;
            try
            {
                IAudioEndpointVolume vol = GetEndpointVolume(eRender);
                float scalar;
                vol.GetMasterVolumeLevelScalar(out scalar);
                vol.GetMute(out muted);
                pct = (int)Math.Round(scalar * 100.0f);
                return true;
            }
            catch { return false; }
        }

        public static void SetMasterVolume(int pct)
        {
            try
            {
                IAudioEndpointVolume vol = GetEndpointVolume(eRender);
                Guid ctx = Guid.Empty;
                vol.SetMute(false, ref ctx);
                vol.SetMasterVolumeLevelScalar(pct / 100.0f, ref ctx);
            }
            catch { }
        }

        public static bool ToggleMasterMute()
        {
            try
            {
                IAudioEndpointVolume vol = GetEndpointVolume(eRender);
                bool muted;
                vol.GetMute(out muted);
                Guid ctx = Guid.Empty;
                vol.SetMute(!muted, ref ctx);
                return !muted;
            }
            catch { return false; }
        }

        public static bool GetMicMute(out bool muted)
        {
            muted = false;
            try
            {
                IAudioEndpointVolume vol = GetEndpointVolume(eCapture);
                vol.GetMute(out muted);
                return true;
            }
            catch { return false; }
        }

        public static bool ToggleMicMute()
        {
            try
            {
                IAudioEndpointVolume vol = GetEndpointVolume(eCapture);
                bool muted;
                vol.GetMute(out muted);
                Guid ctx = Guid.Empty;
                vol.SetMute(!muted, ref ctx);
                return !muted;
            }
            catch { return false; }
        }

        private static string GetDeviceFriendlyName(IMMDevice dev)
        {
            try
            {
                IPropertyStore store;
                dev.OpenPropertyStore(0, out store);
                PROPERTYKEY pkey = new PROPERTYKEY();
                pkey.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
                pkey.pid = 14; // PKEY_Device_FriendlyName
                PROPVARIANT pv;
                store.GetValue(ref pkey, out pv);
                if (pv.vt == 31 && pv.pwszVal != IntPtr.Zero) // VT_LPWSTR
                {
                    return Marshal.PtrToStringUni(pv.pwszVal);
                }
            }
            catch { }
            return "Dispositivo de audio";
        }

        public static string CyclePlaybackDevice()
        {
            try
            {
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice currentDev;
                string currentId = "";
                try
                {
                    enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out currentDev);
                    currentDev.GetId(out currentId);
                }
                catch { }

                IMMDeviceCollection col;
                enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col);
                uint count;
                col.GetCount(out count);
                if (count == 0) return "Sin dispositivos";

                List<string> ids = new List<string>();
                List<string> names = new List<string>();
                int curIdx = -1;

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice d;
                    col.Item(i, out d);
                    string id;
                    d.GetId(out id);
                    string name = GetDeviceFriendlyName(d);
                    if (id == currentId) curIdx = (int)i;
                    ids.Add(id);
                    names.Add(name);
                }

                int nextIdx = (curIdx + 1) % ids.Count;
                IPolicyConfig policy = (IPolicyConfig)new PolicyConfigClientCom();
                policy.SetDefaultEndpoint(ids[nextIdx], eConsole);
                policy.SetDefaultEndpoint(ids[nextIdx], eMultimedia);
                policy.SetDefaultEndpoint(ids[nextIdx], eCommunications);

                string shortName = names[nextIdx];
                int paren = shortName.IndexOf('(');
                if (paren > 2) shortName = shortName.Substring(0, paren).Trim();
                return shortName;
            }
            catch
            {
                return "No se pudo cambiar";
            }
        }

        public static string GetPlaybackDevicesJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[");
            try
            {
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                string currentId = "";
                try
                {
                    IMMDevice currentDev;
                    enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out currentDev);
                    currentDev.GetId(out currentId);
                }
                catch { }

                IMMDeviceCollection col;
                enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col);
                uint count;
                col.GetCount(out count);

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice d;
                    col.Item(i, out d);
                    string id;
                    d.GetId(out id);
                    string name = GetDeviceFriendlyName(d);
                    if (i > 0) sb.Append(",");
                    sb.Append("{\"id\":\"").Append(Program.Esc(id)).Append("\",");
                    sb.Append("\"name\":\"").Append(Program.Esc(name)).Append("\",");
                    sb.Append("\"isDefault\":").Append(id == currentId ? "true" : "false").Append("}");
                }
            }
            catch { }
            sb.Append("]");
            return sb.ToString();
        }

        public static string GetDefaultPlaybackDeviceId()
        {
            try
            {
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice currentDev;
                enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out currentDev);
                string id;
                currentDev.GetId(out id);
                return id ?? "";
            }
            catch { return ""; }
        }

        public static string FindPlaybackDeviceIdByName(string containsName)
        {
            if (string.IsNullOrEmpty(containsName)) return "";
            try
            {
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDeviceCollection col;
                enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col);
                uint count;
                col.GetCount(out count);
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice d;
                    col.Item(i, out d);
                    string id;
                    d.GetId(out id);
                    string name = GetDeviceFriendlyName(d);
                    if (!string.IsNullOrEmpty(name) && name.IndexOf(containsName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return id ?? "";
                    }
                }
            }
            catch { }
            return "";
        }

        public static string SelectPlaybackDevice(string targetId)
        {
            try
            {
                if (string.IsNullOrEmpty(targetId)) return "Inválido";
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDeviceCollection col;
                enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col);
                uint count;
                col.GetCount(out count);

                string matchedName = "Dispositivo cambiado";
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice d;
                    col.Item(i, out d);
                    string id;
                    d.GetId(out id);
                    if (id == targetId)
                    {
                        matchedName = GetDeviceFriendlyName(d);
                        break;
                    }
                }

                IPolicyConfig policy = (IPolicyConfig)new PolicyConfigClientCom();
                policy.SetDefaultEndpoint(targetId, eConsole);
                policy.SetDefaultEndpoint(targetId, eMultimedia);
                policy.SetDefaultEndpoint(targetId, eCommunications);

                int paren = matchedName.IndexOf('(');
                if (paren > 2) matchedName = matchedName.Substring(0, paren).Trim();
                return matchedName;
            }
            catch
            {
                return "Error al cambiar audio";
            }
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float fLevel, ref Guid EventContext);
            [PreserveSig] int GetMasterVolume(out float pfLevel);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl
        {
            [PreserveSig] int GetState(out int pRetVal);
            [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            [PreserveSig] int GetGroupingParam(out Guid pRetVal);
            [PreserveSig] int SetGroupingParam(ref Guid Override, ref Guid EventContext);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr NewNotifications);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr NewNotifications);
        }

        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl2
        {
            [PreserveSig] int GetState(out int pRetVal);
            [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            [PreserveSig] int GetGroupingParam(out Guid pRetVal);
            [PreserveSig] int SetGroupingParam(ref Guid Override, ref Guid EventContext);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr NewNotifications);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr NewNotifications);
            [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            [PreserveSig] int GetProcessId(out uint pRetVal);
            [PreserveSig] int IsSystemSoundsSession();
            [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int SessionCount);
            [PreserveSig] int GetSession(int SessionCount, out IAudioSessionControl Session);
        }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(ref Guid AudioSessionGuid, uint StreamFlags, out IntPtr SessionControl);
            [PreserveSig] int GetSimpleAudioVolume(ref Guid AudioSessionGuid, uint StreamFlags, out ISimpleAudioVolume AudioVolume);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
        }

        private class AppAudioItem
        {
            public string Proc;
            public string Name;
            public int Volume;
            public bool Muted;
            public bool Active;
            public bool IsGame;
            public int Rank;
        }

        private static IAudioSessionManager2 GetSessionManager()
        {
            IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice device;
            enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out device);
            Guid iid = typeof(IAudioSessionManager2).GUID;
            object obj;
            device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out obj);
            return (IAudioSessionManager2)obj;
        }

        private static string FriendlyAppTitle(string procLower, bool ytMusicOpen, out bool isKnownPriority)
        {
            isKnownPriority = true;
            if (procLower == "discord") return "Discord";
            if (procLower == "chrome") return ytMusicOpen ? "YouTube Music / Chrome" : "Google Chrome";
            if (procLower == "msedge") return "Microsoft Edge";
            if (procLower == "swgoh") return "SWGoH";
            if (procLower == "stremio" || procLower == "stremio-shell" || procLower == "stremio-runtime") return "Stremio";
            if (procLower == "steam" || procLower == "steamwebhelper") return "Steam";
            isKnownPriority = false;
            if (procLower.Length <= 1) return procLower.ToUpperInvariant();
            return char.ToUpperInvariant(procLower[0]) + procLower.Substring(1);
        }

        public static string GetAppSessionsJson(string activeGameApp, bool ytMusicOpen)
        {
            Dictionary<string, AppAudioItem> map = new Dictionary<string, AppAudioItem>(StringComparer.OrdinalIgnoreCase);
            string gameLow = string.IsNullOrEmpty(activeGameApp) ? "" : Path.GetFileNameWithoutExtension(activeGameApp).ToLowerInvariant();

            try
            {
                IAudioSessionManager2 mgr = GetSessionManager();
                IAudioSessionEnumerator en;
                mgr.GetSessionEnumerator(out en);
                int count = 0;
                en.GetCount(out count);

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl = null;
                    try
                    {
                        en.GetSession(i, out ctrl);
                        if (ctrl == null) continue;

                        int state = 0;
                        ctrl.GetState(out state);
                        if (state == 2) continue;

                        IAudioSessionControl2 c2 = ctrl as IAudioSessionControl2;
                        if (c2 == null) continue;
                        if (c2.IsSystemSoundsSession() == 0) continue;

                        uint pid = 0;
                        c2.GetProcessId(out pid);
                        if (pid == 0) continue;

                        string procName = "";
                        try
                        {
                            using (Process p = Process.GetProcessById((int)pid))
                            {
                                procName = p.ProcessName;
                            }
                        }
                        catch { continue; }
                        if (string.IsNullOrEmpty(procName)) continue;

                        string procLow = procName.ToLowerInvariant();
                        ISimpleAudioVolume sav = ctrl as ISimpleAudioVolume;
                        if (sav == null) continue;

                        float fVol = 1.0f;
                        bool muted = false;
                        sav.GetMasterVolume(out fVol);
                        sav.GetMute(out muted);
                        int pct = (int)Math.Round(fVol * 100.0f);
                        if (pct < 0) pct = 0;
                        if (pct > 100) pct = 100;

                        bool isAct = (state == 1);
                        bool isGame = (!string.IsNullOrEmpty(gameLow) && procLow == gameLow) || procLow == "swgoh";
                        bool known;
                        string display = FriendlyAppTitle(procLow, ytMusicOpen, out known);

                        int rank = 4;
                        if (isGame) rank = 0;
                        else if (procLow == "discord") rank = 1;
                        else if (procLow == "chrome") rank = 2;
                        else if (isAct) rank = 3;

                        AppAudioItem existing;
                        if (!map.TryGetValue(procLow, out existing) || (!existing.Active && isAct))
                        {
                            AppAudioItem item = new AppAudioItem();
                            item.Proc = procLow;
                            item.Name = display;
                            item.Volume = pct;
                            item.Muted = muted;
                            item.Active = isAct;
                            item.IsGame = isGame;
                            item.Rank = rank;
                            map[procLow] = item;
                        }
                    }
                    catch { }
                    finally
                    {
                        try { if (ctrl != null) Marshal.ReleaseComObject(ctrl); } catch { }
                    }
                }
                try { Marshal.ReleaseComObject(en); } catch { }
                try { Marshal.ReleaseComObject(mgr); } catch { }
            }
            catch { }

            List<AppAudioItem> list = new List<AppAudioItem>(map.Values);
            list.Sort(delegate(AppAudioItem a, AppAudioItem b)
            {
                if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
                if (a.Active != b.Active) return a.Active ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            StringBuilder sb = new StringBuilder();
            sb.Append("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(",");
                AppAudioItem it = list[i];
                sb.Append("{\"proc\":\"").Append(Program.Esc(it.Proc)).Append("\",");
                sb.Append("\"name\":\"").Append(Program.Esc(it.Name)).Append("\",");
                sb.Append("\"volume\":").Append(it.Volume).Append(",");
                sb.Append("\"muted\":").Append(it.Muted ? "true" : "false").Append(",");
                sb.Append("\"active\":").Append(it.Active ? "true" : "false").Append(",");
                sb.Append("\"isGame\":").Append(it.IsGame ? "true" : "false").Append("}");
            }
            sb.Append("]");
            return sb.ToString();
        }

        public static void SetAppVolume(string procKey, int pct)
        {
            if (string.IsNullOrEmpty(procKey)) return;
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            try
            {
                IAudioSessionManager2 mgr = GetSessionManager();
                IAudioSessionEnumerator en;
                mgr.GetSessionEnumerator(out en);
                int count = 0;
                en.GetCount(out count);
                Guid ctx = Guid.Empty;

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl = null;
                    try
                    {
                        en.GetSession(i, out ctrl);
                        IAudioSessionControl2 c2 = ctrl as IAudioSessionControl2;
                        ISimpleAudioVolume sav = ctrl as ISimpleAudioVolume;
                        if (c2 == null || sav == null) continue;

                        uint pid = 0;
                        c2.GetProcessId(out pid);
                        if (pid == 0) continue;

                        string procLow = "";
                        using (Process p = Process.GetProcessById((int)pid))
                        {
                            procLow = p.ProcessName.ToLowerInvariant();
                        }
                        if (string.Equals(procLow, procKey, StringComparison.OrdinalIgnoreCase))
                        {
                            sav.SetMute(false, ref ctx);
                            sav.SetMasterVolume(pct / 100.0f, ref ctx);
                        }
                    }
                    catch { }
                    finally
                    {
                        try { if (ctrl != null) Marshal.ReleaseComObject(ctrl); } catch { }
                    }
                }
                try { Marshal.ReleaseComObject(en); } catch { }
                try { Marshal.ReleaseComObject(mgr); } catch { }
            }
            catch { }
        }

        public static string ToggleAppMute(string procKey)
        {
            if (string.IsNullOrEmpty(procKey)) return "{\"ok\":false,\"muted\":false}";
            bool? targetMute = null;
            try
            {
                IAudioSessionManager2 mgr = GetSessionManager();
                IAudioSessionEnumerator en;
                mgr.GetSessionEnumerator(out en);
                int count = 0;
                en.GetCount(out count);
                Guid ctx = Guid.Empty;

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl = null;
                    try
                    {
                        en.GetSession(i, out ctrl);
                        IAudioSessionControl2 c2 = ctrl as IAudioSessionControl2;
                        ISimpleAudioVolume sav = ctrl as ISimpleAudioVolume;
                        if (c2 == null || sav == null) continue;

                        uint pid = 0;
                        c2.GetProcessId(out pid);
                        if (pid == 0) continue;

                        string procLow = "";
                        using (Process p = Process.GetProcessById((int)pid))
                        {
                            procLow = p.ProcessName.ToLowerInvariant();
                        }
                        if (string.Equals(procLow, procKey, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!targetMute.HasValue)
                            {
                                bool cur = false;
                                sav.GetMute(out cur);
                                targetMute = !cur;
                            }
                            sav.SetMute(targetMute.Value, ref ctx);
                        }
                    }
                    catch { }
                    finally
                    {
                        try { if (ctrl != null) Marshal.ReleaseComObject(ctrl); } catch { }
                    }
                }
                try { Marshal.ReleaseComObject(en); } catch { }
                try { Marshal.ReleaseComObject(mgr); } catch { }
            }
            catch { }
            bool m = targetMute.HasValue ? targetMute.Value : false;
            return "{\"ok\":true,\"muted\":" + (m ? "true" : "false") + "}";
        }
    }

    // ==================== SYSTEM TRAY & STATUS WINDOW ====================
    class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_PRIOR = 0x21; // Page Up (RePág)
        private const uint VK_NEXT = 0x22;  // Page Down (AvPág)
        private const int HOTKEY_PREV = 101;
        private const int HOTKEY_NEXT = 102;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private bool Disposed = false;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
            bool okPrev = RegisterHotKey(this.Handle, HOTKEY_PREV, MOD_CONTROL | MOD_NOREPEAT, VK_PRIOR);
            bool okNext = RegisterHotKey(this.Handle, HOTKEY_NEXT, MOD_CONTROL | MOD_NOREPEAT, VK_NEXT);
            Program.RemoteHotkeysOk = okPrev && okNext;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_PREV) Program.QueueRemotePageStep(-1);
                else if (id == HOTKEY_NEXT) Program.QueueRemotePageStep(1);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            try
            {
                if (this.Handle != IntPtr.Zero)
                {
                    UnregisterHotKey(this.Handle, HOTKEY_PREV);
                    UnregisterHotKey(this.Handle, HOTKEY_NEXT);
                    DestroyHandle();
                }
            }
            catch { }
        }
    }

    class MonitorAppContext : ApplicationContext
    {
        private NotifyIcon TrayIcon;
        private StatusForm StatusWin;
        private Icon AppIcon;
        private ToolStripMenuItem StartupMenuItem;
        private HotkeyWindow Hotkeys;

        public MonitorAppContext(bool startMinimized)
        {
            AppIcon = Program.CreateAppIcon();
            StatusWin = new StatusForm(AppIcon, this);
            try { Hotkeys = new HotkeyWindow(); } catch { }

            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem openItem = new ToolStripMenuItem("Abrir PCMonitor");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { ShowMainWindow(); };
            menu.Items.Add(openItem);

            ToolStripMenuItem copyItem = new ToolStripMenuItem("Copiar URL USB");
            copyItem.Click += delegate
            {
                string primary;
                Program.GetLocalUrls(out primary);
                try { Clipboard.SetText(primary); } catch { }
            };
            menu.Items.Add(copyItem);

            StartupMenuItem = new ToolStripMenuItem("Iniciar con Windows");
            StartupMenuItem.CheckOnClick = true;
            StartupMenuItem.Checked = Program.IsStartupEnabled();
            StartupMenuItem.Click += delegate
            {
                Program.SetStartupEnabled(StartupMenuItem.Checked);
                StatusWin.SyncStartupCheckbox();
            };
            menu.Items.Add(StartupMenuItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Cerrar PCMonitor");
            exitItem.Click += delegate { ExitApp(); };
            menu.Items.Add(exitItem);

            TrayIcon = new NotifyIcon();
            TrayIcon.Icon = AppIcon;
            TrayIcon.Text = "PCMonitor - Activo en puerto " + Program.Port;
            TrayIcon.ContextMenuStrip = menu;
            TrayIcon.Visible = true;
            TrayIcon.DoubleClick += delegate { ShowMainWindow(); };

            if (!startMinimized)
            {
                ShowMainWindow();
            }
        }

        public void SyncStartupMenu()
        {
            if (StartupMenuItem != null)
            {
                StartupMenuItem.Checked = Program.IsStartupEnabled();
            }
        }

        public void ShowMainWindow()
        {
            StatusWin.RefreshInfo();
            if (!StatusWin.Visible)
            {
                StatusWin.Show();
            }
            if (StatusWin.WindowState == FormWindowState.Minimized)
            {
                StatusWin.WindowState = FormWindowState.Normal;
            }
            StatusWin.Activate();
        }

        public void ExitApp()
        {
            Program.AllowExit = true;
            TrayIcon.Visible = false;
            TrayIcon.Dispose();
            Program.ShutdownAll();
            try { StatusWin.Close(); } catch { }
            try { if (Hotkeys != null) Hotkeys.Dispose(); } catch { }
            ExitThread();
        }
    }

    class StatusForm : Form
    {
        private MonitorAppContext Ctx;
        private TextBox UrlBox;
        private Label StatusLabel;
        private ComboBox ThemeCombo;
        private CheckBox StartupCheck;
        private System.Windows.Forms.Timer RefreshTimer;
        private string PrimaryUrl = "";

        public StatusForm(Icon icon, MonitorAppContext ctx)
        {
            Ctx = ctx;
            this.Icon = icon;
            this.Text = "PCMonitor HUD";
            this.Size = new Size(470, 332);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(10, 13, 20);
            this.ForeColor = Color.FromArgb(238, 243, 251);
            this.Font = new Font("Segoe UI", 9.5f);

            Label title = new Label();
            title.Text = "PCMonitor - Servidor Activo";
            title.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(0, 229, 255);
            title.Location = new Point(18, 16);
            title.AutoSize = true;
            this.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "Abrí esta dirección en el navegador de tu celular:";
            sub.ForeColor = Color.FromArgb(165, 178, 200);
            sub.Location = new Point(18, 46);
            sub.AutoSize = true;
            this.Controls.Add(sub);

            UrlBox = new TextBox();
            UrlBox.Multiline = true;
            UrlBox.ReadOnly = true;
            UrlBox.BackColor = Color.FromArgb(18, 24, 36);
            UrlBox.ForeColor = Color.FromArgb(0, 230, 118);
            UrlBox.Font = new Font("Consolas", 10.5f, FontStyle.Bold);
            UrlBox.BorderStyle = BorderStyle.FixedSingle;
            UrlBox.Location = new Point(18, 70);
            UrlBox.Size = new Size(418, 72);
            this.Controls.Add(UrlBox);

            StatusLabel = new Label();
            StatusLabel.ForeColor = Color.FromArgb(165, 178, 200);
            StatusLabel.Location = new Point(18, 152);
            StatusLabel.AutoSize = true;
            this.Controls.Add(StatusLabel);

            Label themeLbl = new Label();
            themeLbl.Text = "Tema del celular:";
            themeLbl.ForeColor = Color.FromArgb(220, 230, 245);
            themeLbl.Location = new Point(18, 182);
            themeLbl.AutoSize = true;
            this.Controls.Add(themeLbl);

            ThemeCombo = new ComboBox();
            ThemeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            ThemeCombo.BackColor = Color.FromArgb(18, 24, 36);
            ThemeCombo.ForeColor = Color.White;
            ThemeCombo.FlatStyle = FlatStyle.Flat;
            ThemeCombo.Location = new Point(140, 179);
            ThemeCombo.Size = new Size(296, 26);
            ThemeCombo.Items.Add("OLED Neon (Original)");
            ThemeCombo.Items.Add("Cyber Amber (Carbono & Ámbar)");
            ThemeCombo.Items.Add("Crimson Carbon (Rojo & Grafito)");
            if (Program.CurrentTheme == "amber") ThemeCombo.SelectedIndex = 1;
            else if (Program.CurrentTheme == "crimson") ThemeCombo.SelectedIndex = 2;
            else ThemeCombo.SelectedIndex = 0;
            ThemeCombo.SelectedIndexChanged += delegate
            {
                if (ThemeCombo.SelectedIndex == 1) Program.SetTheme("amber");
                else if (ThemeCombo.SelectedIndex == 2) Program.SetTheme("crimson");
                else Program.SetTheme("oled");
            };
            this.Controls.Add(ThemeCombo);

            StartupCheck = new CheckBox();
            StartupCheck.Text = "Iniciar con Windows (minimizado en iconos ocultos)";
            StartupCheck.ForeColor = Color.FromArgb(220, 230, 245);
            StartupCheck.Location = new Point(18, 216);
            StartupCheck.AutoSize = true;
            StartupCheck.Checked = Program.IsStartupEnabled();
            StartupCheck.CheckedChanged += delegate
            {
                Program.SetStartupEnabled(StartupCheck.Checked);
                Ctx.SyncStartupMenu();
            };
            this.Controls.Add(StartupCheck);

            Button copyBtn = new Button();
            copyBtn.Text = "Copiar URL USB";
            copyBtn.FlatStyle = FlatStyle.Flat;
            copyBtn.BackColor = Color.FromArgb(0, 180, 216);
            copyBtn.ForeColor = Color.Black;
            copyBtn.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            copyBtn.FlatAppearance.BorderSize = 0;
            copyBtn.Location = new Point(18, 248);
            copyBtn.Size = new Size(140, 32);
            copyBtn.Click += delegate
            {
                try { Clipboard.SetText(PrimaryUrl); } catch { }
            };
            this.Controls.Add(copyBtn);

            Button hideBtn = new Button();
            hideBtn.Text = "Ocultar en bandeja";
            hideBtn.FlatStyle = FlatStyle.Flat;
            hideBtn.BackColor = Color.FromArgb(30, 38, 54);
            hideBtn.ForeColor = Color.White;
            hideBtn.FlatAppearance.BorderColor = Color.FromArgb(60, 74, 98);
            hideBtn.Location = new Point(170, 248);
            hideBtn.Size = new Size(140, 32);
            hideBtn.Click += delegate { this.Hide(); };
            this.Controls.Add(hideBtn);

            Button exitBtn = new Button();
            exitBtn.Text = "Cerrar app";
            exitBtn.FlatStyle = FlatStyle.Flat;
            exitBtn.BackColor = Color.FromArgb(60, 22, 30);
            exitBtn.ForeColor = Color.FromArgb(255, 110, 125);
            exitBtn.FlatAppearance.BorderColor = Color.FromArgb(140, 40, 55);
            exitBtn.Location = new Point(322, 248);
            exitBtn.Size = new Size(114, 32);
            exitBtn.Click += delegate { Ctx.ExitApp(); };
            this.Controls.Add(exitBtn);

            RefreshTimer = new System.Windows.Forms.Timer();
            RefreshTimer.Interval = 2000;
            RefreshTimer.Tick += delegate { if (this.Visible) RefreshInfo(); };
            RefreshTimer.Start();

            this.FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!Program.AllowExit && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    this.Hide();
                }
            };

            RefreshInfo();
        }

        public void SyncStartupCheckbox()
        {
            StartupCheck.Checked = Program.IsStartupEnabled();
        }

        public void RefreshInfo()
        {
            List<string> urls = Program.GetLocalUrls(out PrimaryUrl);
            UrlBox.Text = urls.Count > 0 ? string.Join(Environment.NewLine, urls.ToArray()) : PrimaryUrl;
            StatusLabel.Text = Program.GetStatusSummary();
        }
    }
}
