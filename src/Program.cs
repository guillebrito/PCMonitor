using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PCMonitor
{
    static partial class Program
    {
        public static int Port = 8080;
        public static string BaseDir;
        public static volatile bool Running = true;
        public static volatile bool AllowExit = false;
        public static volatile bool SystemShutdownInProgress = false;

        private static TcpListener Listener;
        private static readonly DateTime StartedUtc = DateTime.UtcNow;

        public static readonly ManualResetEvent ShutdownEvent = new ManualResetEvent(false);

        // Client activity tracking for Idle Throttling
        private static readonly object ClientLock = new object();
        private static DateTime LastClientPollUtc = DateTime.MinValue;
        private static long ClientWakeGen = 0;

        // Cached index.html + ui/* mtime updated by FileSystemWatcher (zero disk I/O per /api/stats)
        private static FileSystemWatcher IndexWatcher;
        private static FileSystemWatcher UiWatcher;
        private static long CachedUiVersion = 0;

        // Client active page & forced app refresh flag (#14)
        public static volatile int LastClientPage = 0;
        public static volatile bool ForceAppRefresh = false;

        // Custom button .exe icon cache (#3)
        private static readonly object CustomIconLock = new object();
        private static readonly Dictionary<string, byte[]> CustomIconCache = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        // 250ms /api/stats frame cache
        private static readonly object StatsCacheLock = new object();
        private static string CachedStatsJson = "";
        private static byte[] CachedStatsUtf8 = null;
        private static byte[] CachedStatsGzip = null;
        private static bool CachedStatsGzipUsed = false;
        private static DateTime CachedStatsUtc = DateTime.MinValue;
        private static long StatsCacheGen = 0;
        private static long StatsCacheHits = 0;
        private static long StatsCacheMisses = 0;

        // Current UI theme ("slate", "moss", "stealth")
        public static volatile string CurrentTheme = "slate";

        // Global keyboard shortcut screen navigation (Ctrl+PageUp = left, Ctrl+PageDown = right)
        private static readonly object RemoteNavLock = new object();
        private static long RemoteNavSeq = 0;
        private static int RemoteNavSteps = 0;
        public static volatile bool RemoteHotkeysOk = false;

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "PCMonitor";

        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const byte VK_LWIN = 0x5B;
        private const byte VK_SNAPSHOT = 0x2C;
        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const byte VK_CONTROL = 0x11;
        private const byte VK_SHIFT = 0x10;
        private const byte VK_MENU = 0x12;
        private const byte VK_TAB = 0x09;
        private const byte VK_F4 = 0x73;
        private const byte VK_D = 0x44;
        private const byte VK_F = 0x46;
        private const byte VK_M = 0x4D;
        private const byte VK_P = 0x50;
        private const byte VK_S = 0x53;
        private const byte VK_V = 0x56;

        private const uint WM_CLOSE = 0x0010;
        private const int SW_MAXIMIZE = 3;
        private const int SW_RESTORE = 9;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        private const uint WM_SYSCOMMAND = 0x0112;
        private static readonly IntPtr SC_MONITORPOWER = new IntPtr(0xF170);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool LockWorkStation();

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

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

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern uint PrivateExtractIcons(string szFileName, int nIconIndex, int cxIcon, int cyIcon, IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

        private const uint HANDLE_FLAG_INHERIT = 0x00000001;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static void WriteFileAtomically(string path, string content)
        {
            string tmpPath = path + ".tmp";
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(tmpPath, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmpPath, path, null, true);
                }
                catch
                {
                    File.Delete(path);
                    File.Move(tmpPath, path);
                }
            }
            else
            {
                File.Move(tmpPath, path);
            }
        }

        public static void StartDetached(ProcessStartInfo psi)
        {
            using (Process p = Process.Start(psi)) { }
        }

        public static void StartDetached(string fileName)
        {
            using (Process p = Process.Start(fileName)) { }
        }

        public static void TouchClient()
        {
            lock (ClientLock)
            {
                LastClientPollUtc = DateTime.UtcNow;
            }
            Interlocked.Increment(ref ClientWakeGen);
        }

        public static bool IsClientActive()
        {
            return IsClientActive(AppConfig.IdleTimeoutSeconds);
        }

        public static bool IsClientActive(int withinSeconds)
        {
            lock (ClientLock)
            {
                if (LastClientPollUtc == DateTime.MinValue) return false;
                return (DateTime.UtcNow - LastClientPollUtc).TotalSeconds <= withinSeconds;
            }
        }

        public static void WaitIdleOrWake(int timeoutMs)
        {
            if (timeoutMs <= 0) return;
            long startGen = Interlocked.Read(ref ClientWakeGen);
            int remaining = timeoutMs;
            while (remaining > 0 && Running)
            {
                if (IsClientActive()) return;
                if (Interlocked.Read(ref ClientWakeGen) != startGen) return;
                int slice = remaining > 200 ? 200 : remaining;
                if (ShutdownEvent.WaitOne(slice)) return;
                remaining -= slice;
            }
        }

        public static void InvalidateStatsCache()
        {
            lock (StatsCacheLock)
            {
                StatsCacheGen++;
                CachedStatsUtc = DateTime.MinValue;
                CachedStatsUtf8 = null;
                CachedStatsGzip = null;
                CachedStatsGzipUsed = false;
            }
            AppConfig.InvalidateClientConfigCache();
        }

        private static void UpdateCachedUiVersion()
        {
            try
            {
                long maxTicks = 0;
                string idxPath = Path.Combine(BaseDir, "index.html");
                if (File.Exists(idxPath))
                {
                    maxTicks = File.GetLastWriteTimeUtc(idxPath).Ticks / 10000L;
                }
                string uiDir = Path.Combine(BaseDir, "ui");
                if (Directory.Exists(uiDir))
                {
                    string[] files = Directory.GetFiles(uiDir);
                    for (int i = 0; i < files.Length; i++)
                    {
                        try
                        {
                            long t = File.GetLastWriteTimeUtc(files[i]).Ticks / 10000L;
                            if (t > maxTicks) maxTicks = t;
                        }
                        catch { }
                    }
                }
                if (maxTicks > 0) Interlocked.Exchange(ref CachedUiVersion, maxTicks);
            }
            catch { }
        }

        private static void StartIndexWatcher()
        {
            UpdateCachedUiVersion();
            try
            {
                IndexWatcher = new FileSystemWatcher(BaseDir, "index.html");
                IndexWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName;
                IndexWatcher.Changed += delegate { UpdateCachedUiVersion(); };
                IndexWatcher.Created += delegate { UpdateCachedUiVersion(); };
                IndexWatcher.Renamed += delegate { UpdateCachedUiVersion(); };
                IndexWatcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                AppLogger.LogError("StartIndexWatcher", ex);
            }
            try
            {
                string uiDir = Path.Combine(BaseDir, "ui");
                if (Directory.Exists(uiDir))
                {
                    UiWatcher = new FileSystemWatcher(uiDir);
                    UiWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName;
                    UiWatcher.Changed += delegate { UpdateCachedUiVersion(); };
                    UiWatcher.Created += delegate { UpdateCachedUiVersion(); };
                    UiWatcher.Renamed += delegate { UpdateCachedUiVersion(); };
                    UiWatcher.Deleted += delegate { UpdateCachedUiVersion(); };
                    UiWatcher.EnableRaisingEvents = true;
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("StartUiWatcher", ex);
            }
        }

        public static void QueueRemotePageStep(int delta)
        {
            lock (RemoteNavLock)
            {
                RemoteNavSeq++;
                RemoteNavSteps += delta;
            }
            InvalidateStatsCache();
        }

        private static void GetRemoteNavState(out long seq, out int steps)
        {
            lock (RemoteNavLock)
            {
                seq = RemoteNavSeq;
                steps = RemoteNavSteps;
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool startMinimized = false;
            bool skipMutex = false;

            BaseDir = AppDomain.CurrentDomain.BaseDirectory;
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            AppLogger.Init(BaseDir);
            AppConfig.Load(BaseDir);
            if (AppConfig.DemoMode) DemoSimulator.SetEnabled(true);
            Port = AppConfig.Port;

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
                        if (Port != AppConfig.Port) skipMutex = true;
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

            SessionEndingEventHandler sessionEndingHandler = null;
            PowerModeChangedEventHandler powerModeHandler = null;
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                LoadTheme();
                StartIndexWatcher();
                TempHistoryManager.Init();
                CpuName = GetCpuName();
                RamSpeedMHz = GetRamSpeedMHz();

                try
                {
                    Listener = new TcpListener(IPAddress.Any, Port);
                    Listener.Start();
                    try { SetHandleInformation(Listener.Server.Handle, HANDLE_FLAG_INHERIT, 0); } catch { }
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("Listener.Start", ex);
                    MessageBox.Show(
                        "No se pudo iniciar PCMonitor en el puerto " + Port + ":\n" + ex.Message,
                        "PCMonitor",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    ShutdownAll();
                    return;
                }

                StartBackgroundWorkers();

                Thread httpThread = new Thread(HttpAcceptLoop);
                httpThread.IsBackground = true;
                httpThread.Start();

                sessionEndingHandler = delegate(object sender, SessionEndingEventArgs e)
                {
                    SystemShutdownInProgress = true;
                    if (e != null && e.Reason == SessionEndReasons.SystemShutdown)
                    {
                        try { UsbPhoneWatcher.NotifyPhoneTvPower("off", true); } catch { }
                    }
                    try
                    {
                        MonitorAppContext ctx = MonitorAppContext.ActiveInstance;
                        if (ctx != null) ctx.ExitApp();
                        else ShutdownAll();
                    }
                    catch
                    {
                        ShutdownAll();
                    }
                };
                SystemEvents.SessionEnding += sessionEndingHandler;

                powerModeHandler = delegate(object sender, PowerModeChangedEventArgs e)
                {
                    try
                    {
                        if (e.Mode == PowerModes.Suspend)
                        {
                            UsbPhoneWatcher.NotifyPhoneTvPower("off", true);
                        }
                        else if (e.Mode == PowerModes.Resume)
                        {
                            UsbPhoneWatcher.NotifyPhoneTvPower("on", false);
                        }
                    }
                    catch { }
                };
                SystemEvents.PowerModeChanged += powerModeHandler;

                Application.Run(new MonitorAppContext(startMinimized));
            }
            finally
            {
                if (powerModeHandler != null)
                {
                    try { SystemEvents.PowerModeChanged -= powerModeHandler; } catch { }
                }
                if (sessionEndingHandler != null)
                {
                    try { SystemEvents.SessionEnding -= sessionEndingHandler; } catch { }
                }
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
            try { ShutdownEvent.Set(); } catch { }
            try { if (IndexWatcher != null) { IndexWatcher.EnableRaisingEvents = false; IndexWatcher.Dispose(); IndexWatcher = null; } } catch { }
            try { if (UiWatcher != null) { UiWatcher.EnableRaisingEvents = false; UiWatcher.Dispose(); UiWatcher = null; } } catch { }
            try { PipManager.RestoreHiddenWindow(); } catch { }
            try { if (Listener != null) Listener.Stop(); } catch { }
            StopNvidiaProcess();
        }

        public static string NormalizeThemeId(string themeId)
        {
            string t = (themeId ?? "").Trim().ToLowerInvariant();
            if (t == "moss" || t == "stealth") return t;
            return "slate";
        }

        public static void LoadTheme()
        {
            try
            {
                string p = Path.Combine(BaseDir, "theme.txt");
                if (File.Exists(p))
                {
                    string t = File.ReadAllText(p, Encoding.UTF8);
                    CurrentTheme = NormalizeThemeId(t);
                }
            }
            catch { }
        }

        public static void SetTheme(string themeId)
        {
            string normalized = NormalizeThemeId(themeId);
            CurrentTheme = normalized;
            InvalidateStatsCache();
            try
            {
                File.WriteAllText(Path.Combine(BaseDir, "theme.txt"), normalized, Encoding.UTF8);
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
            Icon ico;
            try
            {
                ico = (Icon)Icon.FromHandle(hIcon).Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
                bmp.Dispose();
            }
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
            primaryUrl = "http://127.0.0.1:" + Port;
            string adbFixedUrl = null;
            string usbUrl = null;
            string firstUrl = null;

            if (UsbPhoneWatcher.PhoneUsbConnected || File.Exists(AppConfig.AdbPath))
            {
                adbFixedUrl = "http://127.0.0.1:" + Port;
                result.Add(adbFixedUrl + (UsbPhoneWatcher.PhoneUsbConnected ? "   [USB Fija - ADB Conectado]" : "   [USB Fija - ADB]"));
            }

            NicSnapshot snap = GetNicSnapshot(false);
            for (int i = 0; i < snap.LocalAddresses.Length; i++)
            {
                NicAddressInfo info = snap.LocalAddresses[i];
                string url = "http://" + info.Ip + ":" + Port;
                if (info.IsUsb && usbUrl == null) usbUrl = url;
                if (firstUrl == null) firstUrl = url;
                result.Add(url + (info.IsUsb ? "   [USB Celular]" : "   [" + info.NicName + "]"));
            }

            if (adbFixedUrl != null) primaryUrl = adbFixedUrl;
            else if (usbUrl != null) primaryUrl = usbUrl;
            else if (firstUrl != null) primaryUrl = firstUrl;

            return result;
        }

        private static byte[] GetSwgohIconPng()
        {
            return LoadCachedIconPng(AppConfig.SwgohPath);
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

            Thread usbThread = new Thread(UsbPhoneWatcher.RunLoop);
            usbThread.IsBackground = true;
            usbThread.Start();

            Thread tempHistThread = new Thread(TempHistoryManager.RunLoop);
            tempHistThread.IsBackground = true;
            tempHistThread.Start();
        }

        private static void HttpAcceptLoop()
        {
            while (Running)
            {
                try
                {
                    TcpClient client = Listener.AcceptTcpClient();
                    try { SetHandleInformation(client.Client.Handle, HANDLE_FLAG_INHERIT, 0); } catch { }
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch (SocketException)
                {
                    if (!Running) break;
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("HttpAcceptLoop", ex);
                }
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

        private static void SendWinShiftKey(byte vk)
        {
            keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            keybd_event(VK_SHIFT, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            Thread.Sleep(45);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_SHIFT, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void SendAltKey(byte vk)
        {
            keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            Thread.Sleep(45);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static List<IntPtr> FindVisibleWindowsByClass(string className, string titleContains)
        {
            List<IntPtr> found = new List<IntPtr>();
            if (string.IsNullOrEmpty(className)) return found;
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd) || IsWindowCloaked(hWnd)) return true;
                StringBuilder cb = new StringBuilder(128);
                if (GetClassName(hWnd, cb, cb.Capacity) <= 0) return true;
                if (!string.Equals(cb.ToString(), className, StringComparison.OrdinalIgnoreCase)) return true;
                if (!string.IsNullOrEmpty(titleContains))
                {
                    int len = GetWindowTextLength(hWnd);
                    if (len <= 0) return true;
                    StringBuilder tb = new StringBuilder(len + 1);
                    GetWindowText(hWnd, tb, tb.Capacity);
                    if (tb.ToString().IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) < 0) return true;
                }
                found.Add(hWnd);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static void CloseWindowHandles(List<IntPtr> wins)
        {
            if (wins == null || wins.Count == 0) return;
            HashSet<IntPtr> seen = new HashSet<IntPtr>();
            for (int i = 0; i < wins.Count; i++)
            {
                IntPtr h = wins[i];
                if (h == IntPtr.Zero || !seen.Add(h)) continue;
                try { PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); } catch { }
            }
        }

        public static byte[] ExtractExeIconPng(string exePath)
        {
            return ExtractExeIconPng(exePath, 128);
        }

        public static byte[] ExtractExeIconPng(string exePath, int size)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return null;
            if (size <= 0) size = 128;
            try
            {
                IntPtr[] hIcons = new IntPtr[1];
                uint[] ids = new uint[1];
                uint extracted = PrivateExtractIcons(exePath, 0, size, size, hIcons, ids, 1, 0);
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
                if (bmp == null && exePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (Icon ico = new Icon(exePath, size, size))
                        {
                            bmp = ico.ToBitmap();
                        }
                    }
                    catch { }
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
                        return ms.ToArray();
                    }
                }
            }
            catch (Exception ex) { AppLogger.LogError("ExtractExeIconPng", ex); }
            return null;
        }

        private static string FindDiscordExecutablePath()
        {
            string discordDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
            string rootExe = Path.Combine(discordDir, "Discord.exe");
            if (File.Exists(rootExe)) return rootExe;
            try
            {
                if (Directory.Exists(discordDir))
                {
                    string[] appDirs = Directory.GetDirectories(discordDir, "app-*");
                    Array.Sort(appDirs);
                    for (int i = appDirs.Length - 1; i >= 0; i--)
                    {
                        string candidate = Path.Combine(appDirs[i], "Discord.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }
            catch { }
            return "";
        }

        private static string ResolveBuiltinAppIconPath(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string key = id.Trim().ToLowerInvariant();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (key == "stremio")
            {
                if (!string.IsNullOrEmpty(AppConfig.StremioPath) && File.Exists(AppConfig.StremioPath))
                    return AppConfig.StremioPath;
                return "";
            }
            if (key == "discord")
            {
                string ico = Path.Combine(localApp, @"Discord\app.ico");
                if (File.Exists(ico)) return ico;
                return FindDiscordExecutablePath();
            }
            if (key == "ytmusic")
            {
                string waRoot = Path.Combine(localApp, @"Google\Chrome\User Data\Default\Web Applications");
                string exact = Path.Combine(waRoot, @"_crx_cinhimbnkkaeohfgghhklpknlkffjgod\YouTube Music.ico");
                if (File.Exists(exact)) return exact;
                try
                {
                    if (Directory.Exists(waRoot))
                    {
                        string[] subdirs = Directory.GetDirectories(waRoot);
                        for (int i = 0; i < subdirs.Length; i++)
                        {
                            string[] matches = Directory.GetFiles(subdirs[i], "*YouTube Music*.ico");
                            if (matches.Length > 0 && File.Exists(matches[0])) return matches[0];
                        }
                    }
                }
                catch { }
                return "";
            }
            if (key == "taskmgr")
            {
                string p = @"C:\Windows\System32\Taskmgr.exe";
                return File.Exists(p) ? p : "";
            }
            if (key == "explorer")
            {
                string p = @"C:\Windows\explorer.exe";
                return File.Exists(p) ? p : "";
            }
            if (key == "calc")
            {
                string p = @"C:\Windows\System32\calc.exe";
                return File.Exists(p) ? p : "";
            }
            if (key == "notepad")
            {
                string p = @"C:\Windows\System32\notepad.exe";
                return File.Exists(p) ? p : "";
            }
            if (key == "whatsapp" || key == "preset_whatsapp")
            {
                string exact = Path.Combine(localApp, @"Packages\Microsoft.Windows.ShellExperienceHost_cw5n1h2txyewy\LocalState\WhatsApp_9NKSQGP7F2NH.png");
                if (File.Exists(exact)) return exact;
                try
                {
                    string pkgsRoot = Path.Combine(localApp, "Packages");
                    if (Directory.Exists(pkgsRoot))
                    {
                        string[] hostDirs = Directory.GetDirectories(pkgsRoot, "Microsoft.Windows.ShellExperienceHost*");
                        for (int i = 0; i < hostDirs.Length; i++)
                        {
                            string lsDir = Path.Combine(hostDirs[i], "LocalState");
                            if (!Directory.Exists(lsDir)) continue;
                            string[] pngs = Directory.GetFiles(lsDir, "WhatsApp*.png");
                            if (pngs.Length > 0 && File.Exists(pngs[0])) return pngs[0];
                        }
                    }
                }
                catch { }
                try
                {
                    string waRoot = Path.Combine(localApp, @"Google\Chrome\User Data\Default\Web Applications");
                    if (Directory.Exists(waRoot))
                    {
                        string[] subdirs = Directory.GetDirectories(waRoot);
                        for (int i = 0; i < subdirs.Length; i++)
                        {
                            string[] icos = Directory.GetFiles(subdirs[i], "*WhatsApp*.ico");
                            if (icos.Length > 0 && File.Exists(icos[0])) return icos[0];
                        }
                    }
                }
                catch { }
                return "";
            }
            return "";
        }

        public static byte[] LoadCachedIconPng(string sourcePath)
        {
            return LoadCachedIconPng(sourcePath, 128);
        }

        public static byte[] LoadCachedIconPng(string sourcePath, int size)
        {
            if (string.IsNullOrEmpty(sourcePath)) return null;
            if (size <= 0) size = 128;
            DateTime mtime;
            try
            {
                mtime = File.GetLastWriteTimeUtc(sourcePath);
            }
            catch
            {
                return null;
            }
            string cacheKey = sourcePath + "|" + mtime.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + size.ToString(CultureInfo.InvariantCulture);
            lock (CustomIconLock)
            {
                byte[] cached;
                if (CustomIconCache.TryGetValue(cacheKey, out cached)) return cached;
            }

            byte[] png = null;
            if (sourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    FileInfo fi = new FileInfo(sourcePath);
                    if (fi.Exists && fi.Length > 0 && fi.Length <= 524288)
                    {
                        png = File.ReadAllBytes(sourcePath);
                    }
                }
                catch (Exception ex) { AppLogger.LogError("GetCustomButtonIconPng.Png", ex); }
            }
            else
            {
                png = ExtractExeIconPng(sourcePath, size);
            }

            if (png != null && png.Length > 0)
            {
                lock (CustomIconLock)
                {
                    if (CustomIconCache.Count > 64) CustomIconCache.Clear();
                    CustomIconCache[cacheKey] = png;
                }
            }
            return png;
        }

        public static byte[] GetButtonIconPng(AppConfig.CustomButtonConfig btn)
        {
            if (btn == null) return null;
            string sourcePath = "";
            string iconPath = (btn.Icon ?? "").Trim().Trim('"', '\'');
            if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
            {
                sourcePath = iconPath;
            }
            else if (string.Equals(btn.Kind, "app", StringComparison.OrdinalIgnoreCase))
            {
                string targetPath = (btn.Target ?? "").Trim().Trim('"', '\'');
                if (!string.IsNullOrEmpty(targetPath) && File.Exists(targetPath))
                {
                    sourcePath = targetPath;
                }
            }
            if (string.IsNullOrEmpty(sourcePath))
            {
                sourcePath = ResolveBuiltinAppIconPath(btn.Id);
            }
            if (string.IsNullOrEmpty(sourcePath) && !string.IsNullOrEmpty(btn.Icon))
            {
                sourcePath = ResolveBuiltinAppIconPath(btn.Icon);
            }
            return LoadCachedIconPng(sourcePath);
        }

        private static byte[] GetCustomButtonIconPng(string btnId)
        {
            if (string.IsNullOrEmpty(btnId)) return null;
            string cleanId = btnId.Trim();
            AppConfig.CustomButtonConfig btn = AppConfig.FindCustomButton(cleanId);
            if (btn != null)
            {
                return GetButtonIconPng(btn);
            }
            string sourcePath = ResolveBuiltinAppIconPath(cleanId);
            return LoadCachedIconPng(sourcePath);
        }

        private static bool ExecuteMacroCombo(string combo)
        {
            if (string.IsNullOrEmpty(combo)) return false;
            string[] tokens = combo.Split(new char[] { '+', '-' }, StringSplitOptions.RemoveEmptyEntries);
            List<byte> mods = new List<byte>();
            List<byte> keys = new List<byte>();
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i].Trim().ToUpperInvariant();
                if (t == "CTRL" || t == "CONTROL") { if (!mods.Contains(VK_CONTROL)) mods.Add(VK_CONTROL); continue; }
                if (t == "ALT") { if (!mods.Contains(VK_MENU)) mods.Add(VK_MENU); continue; }
                if (t == "SHIFT") { if (!mods.Contains(VK_SHIFT)) mods.Add(VK_SHIFT); continue; }
                if (t == "WIN" || t == "LWIN" || t == "META" || t == "SUPER") { if (!mods.Contains(VK_LWIN)) mods.Add(VK_LWIN); continue; }

                byte vk = 0;
                if (t.Length == 1 && t[0] >= 'A' && t[0] <= 'Z') vk = (byte)t[0];
                else if (t.Length == 1 && t[0] >= '0' && t[0] <= '9') vk = (byte)t[0];
                else if (t == "SPACE") vk = 0x20;
                else if (t == "ENTER" || t == "RETURN") vk = 0x0D;
                else if (t == "ESC" || t == "ESCAPE") vk = 0x1B;
                else if (t == "TAB") vk = VK_TAB;
                else if (t == "PRINTSCREEN" || t == "PRTSC" || t == "SNAPSHOT") vk = VK_SNAPSHOT;
                else if (t == "DEL" || t == "DELETE") vk = 0x2E;
                else if (t == "BACKSPACE" || t == "BKSP") vk = 0x08;
                else if (t == "INS" || t == "INSERT") vk = 0x2D;
                else if (t == "HOME") vk = 0x24;
                else if (t == "END") vk = 0x23;
                else if (t == "PGUP" || t == "PAGEUP") vk = 0x21;
                else if (t == "PGDN" || t == "PAGEDOWN") vk = 0x22;
                else if (t == "LEFT") vk = 0x25;
                else if (t == "UP") vk = 0x26;
                else if (t == "RIGHT") vk = 0x27;
                else if (t == "DOWN") vk = 0x28;
                else if (t == "PLUS" || t == "ADD") vk = 0x6B;
                else if (t == "MINUS" || t == "SUBTRACT") vk = 0x6D;
                else if (t.StartsWith("F") && t.Length <= 3)
                {
                    int fn;
                    if (int.TryParse(t.Substring(1), out fn) && fn >= 1 && fn <= 12) vk = (byte)(0x6F + fn);
                }
                if (vk != 0) keys.Add(vk);
            }
            if (keys.Count == 0 && mods.Count == 0) return false;
            for (int i = 0; i < mods.Count; i++) keybd_event(mods[i], 0, 0, UIntPtr.Zero);
            for (int i = 0; i < keys.Count; i++) keybd_event(keys[i], 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            for (int i = keys.Count - 1; i >= 0; i--) keybd_event(keys[i], 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            for (int i = mods.Count - 1; i >= 0; i--) keybd_event(mods[i], 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            return true;
        }

        private static bool ResolveBuiltinUseSecondary(string id, bool defaultSecondary)
        {
            AppConfig.CustomButtonConfig btn = AppConfig.FindCustomButton(id);
            if (btn == null || string.IsNullOrEmpty(btn.Monitor)) return defaultSecondary;
            string m = btn.Monitor.Trim().ToLowerInvariant();
            if (m == "primary") return false;
            if (m == "secondary") return true;
            return defaultSecondary;
        }

        private static void FocusFirstWindow(List<IntPtr> wins, bool useSecondary, bool placeOnMonitor)
        {
            if (wins == null || wins.Count == 0) return;
            IntPtr h = wins[0];
            if (h == IntPtr.Zero) return;
            try
            {
                if (placeOnMonitor)
                {
                    PlaceWindowOnScreen(h, useSecondary, true);
                }
                else
                {
                    ShowWindow(h, SW_RESTORE);
                    SetForegroundWindow(h);
                }
            }
            catch { }
        }

        private static List<IntPtr> FindWhatsAppWindows()
        {
            List<IntPtr> list = new List<IntPtr>();
            list.AddRange(FindVisibleWindowsForProcess("WhatsApp", null, false));
            list.AddRange(FindVisibleWindowsForProcess("WhatsApp.Root", null, false));
            list.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "WhatsApp"));
            return DedupeHandles(list);
        }

        private static List<IntPtr> DedupeHandles(List<IntPtr> handles)
        {
            List<IntPtr> result = new List<IntPtr>();
            if (handles == null) return result;
            HashSet<long> seen = new HashSet<long>();
            for (int i = 0; i < handles.Count; i++)
            {
                IntPtr h = handles[i];
                if (h == IntPtr.Zero) continue;
                long key = h.ToInt64();
                if (seen.Add(key)) result.Add(h);
            }
            return result;
        }

        private static string HandleAction(string actionId)
        {
            return HandleAction(actionId, "toggle");
        }

        private static string HandleAction(string actionId, string mode)
        {
            string id = (actionId ?? "").Trim().ToLowerInvariant();
            string m = (mode ?? "toggle").Trim().ToLowerInvariant();
            if (m != "open" && m != "close") m = "toggle";
            InvalidateStatsCache();
            ForceAppRefresh = true;
            try
            {
                if (id == "steam")
                {
                    List<IntPtr> wins = FindVisibleSteamWindows();
                    if (wins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(wins, ResolveBuiltinUseSecondary("steam", true), false);
                            return "{\"ok\":true,\"message\":\"Steam ya está abierto\"}";
                        }
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        lock (StatsLock) { AppSteam = false; }
                        return "{\"ok\":true,\"message\":\"Steam minimizado a la bandeja\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Steam ya está cerrado\"}";
                    StartDetached(AppConfig.SteamPath);
                    WaitAndPlaceAsync(FindVisibleSteamWindows, ResolveBuiltinUseSecondary("steam", true), true);
                    return "{\"ok\":true,\"message\":\"Abriendo Steam\"}";
                }
                if (id == "discord")
                {
                    if (DemoSimulator.Enabled)
                    {
                        if (m == "open")
                        {
                            DemoSimulator.SetDiscordOpen(true);
                            return "{\"ok\":true,\"message\":\"Demo: Discord ya está abierto\"}";
                        }
                        if (m == "close")
                        {
                            DemoSimulator.SetDiscordOpen(false);
                            return "{\"ok\":true,\"message\":\"Demo: Discord minimizado\"}";
                        }
                        bool openNow = DemoSimulator.ToggleDiscordOpen();
                        InvalidateStatsCache();
                        return "{\"ok\":true,\"message\":\"" + (openNow ? "Demo: Abriendo Discord" : "Demo: Discord minimizado") + "\"}";
                    }
                    List<IntPtr> wins = FindVisibleWindowsForProcess("Discord", null, true);
                    List<IntPtr> allWins = wins.Count > 0 ? wins : FindVisibleWindowsForProcess("Discord", null, false);
                    if (allWins.Count > 0 && m == "open")
                    {
                        FocusFirstWindow(allWins, ResolveBuiltinUseSecondary("discord", true), false);
                        return "{\"ok\":true,\"message\":\"Discord ya está abierto\"}";
                    }
                    if (wins.Count > 0)
                    {
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        lock (StatsLock) { AppDiscord = false; }
                        return "{\"ok\":true,\"message\":\"Discord minimizado a la bandeja\"}";
                    }
                    if (m == "close")
                    {
                        if (allWins.Count > 0)
                        {
                            CloseWindowHandles(allWins);
                            lock (StatsLock) { AppDiscord = false; }
                            return "{\"ok\":true,\"message\":\"Cerrando Discord\"}";
                        }
                        if (IsProcessRunning("Discord"))
                        {
                            CloseProcessCleanly("Discord");
                            lock (StatsLock) { AppDiscord = false; }
                            return "{\"ok\":true,\"message\":\"Cerrando Discord\"}";
                        }
                        return "{\"ok\":true,\"message\":\"Discord ya está cerrado\"}";
                    }
                    string exeToRun = FindDiscordExecutablePath();
                    if (string.IsNullOrEmpty(exeToRun)) return "{\"ok\":false,\"message\":\"No se encontró Discord.exe\"}";
                    ProcessStartInfo psi = new ProcessStartInfo(exeToRun);
                    psi.WorkingDirectory = Path.GetDirectoryName(exeToRun);
                    psi.UseShellExecute = true;
                    StartDetached(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("Discord", null, false); }, ResolveBuiltinUseSecondary("discord", true), true);
                    return "{\"ok\":true,\"message\":\"Abriendo Discord\"}";
                }
                if (id == "stremio")
                {
                    if (IsProcessRunning("stremio") || IsProcessRunning("stremio-shell"))
                    {
                        if (m == "open")
                        {
                            List<IntPtr> sw = FindVisibleWindowsForProcess("stremio", null, false);
                            if (sw.Count == 0) sw = FindVisibleWindowsForProcess("stremio-shell", null, false);
                            FocusFirstWindow(sw, ResolveBuiltinUseSecondary("stremio", false), false);
                            return "{\"ok\":true,\"message\":\"Stremio ya está abierto\"}";
                        }
                        CloseProcessCleanly("stremio", "stremio-shell", "stremio-runtime");
                        lock (StatsLock) { AppStremio = false; }
                        lock (StremioAudioLock) { LastStremioOpen = false; }
                        bool restored = AppConfig.StremioAutoAudio ? RestoreStremioAudioIfNeeded() : false;
                        return "{\"ok\":true,\"message\":\"Cerrando Stremio" + (restored ? " · Audio restaurado" : "") + "\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Stremio ya está cerrado\"}";

                    if (string.IsNullOrEmpty(AppConfig.StremioPath) || !File.Exists(AppConfig.StremioPath))
                    {
                        return "{\"ok\":false,\"message\":\"No se encontró Stremio\"}";
                    }

                    bool switched = false;
                    if (AppConfig.StremioAutoAudio)
                    {
                        string curDev = AudioManager.GetDefaultPlaybackDeviceId();
                        string altDev = AudioManager.FindPlaybackDeviceIdByName(AppConfig.StremioAudioDevice);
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
                    }
                    lock (StremioAudioLock)
                    {
                        StremioLaunchUtc = DateTime.UtcNow;
                        LastStremioOpen = true;
                    }

                    StartDetached(AppConfig.StremioPath);
                    if (AppConfig.StremioMonitor2Fullscreen)
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try
                            {
                                for (int i = 0; i < 60 && Running; i++)
                                {
                                    List<IntPtr> w = FindVisibleWindowsForProcess("stremio", null, false);
                                    if (w.Count == 0) w = FindVisibleWindowsForProcess("stremio-shell", null, false);
                                    if (w.Count > 0)
                                    {
                                        IntPtr targetHwnd = w[0];
                                        bool stremioUseSec = ResolveBuiltinUseSecondary("stremio", false);
                                        PlaceWindowOnScreen(targetHwnd, stremioUseSec, true);
                                        Thread.Sleep(3000);
                                        if (!Running || !IsWindow(targetHwnd) || !IsWindowVisible(targetHwnd)) break;
                                        ShowWindow(targetHwnd, SW_MAXIMIZE);
                                        SetForegroundWindow(targetHwnd);
                                        Thread.Sleep(250);
                                        if (!Running || !IsWindow(targetHwnd) || !IsWindowVisible(targetHwnd)) break;
                                        keybd_event(VK_F, 0, 0, UIntPtr.Zero);
                                        Thread.Sleep(50);
                                        keybd_event(VK_F, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                                        break;
                                    }
                                    Thread.Sleep(250);
                                }
                            }
                            catch { }
                        });
                    }
                    else
                    {
                        AppConfig.CustomButtonConfig stremioBtn = AppConfig.FindCustomButton("stremio");
                        string stremioMon = (stremioBtn != null && stremioBtn.Monitor != null) ? stremioBtn.Monitor.Trim().ToLowerInvariant() : "auto";
                        if (stremioMon == "primary" || stremioMon == "secondary")
                        {
                            bool stremioUseSec = ResolveBuiltinUseSecondary("stremio", true);
                            WaitAndPlaceAsync(delegate
                            {
                                List<IntPtr> w = FindVisibleWindowsForProcess("stremio", null, false);
                                if (w.Count == 0) w = FindVisibleWindowsForProcess("stremio-shell", null, false);
                                return w;
                            }, stremioUseSec, true);
                        }
                    }
                    return "{\"ok\":true,\"message\":\"Abriendo Stremio" + (switched ? " · " + Esc(AppConfig.StremioAudioDevice) : "") + "\"}";
                }
                if (id == "swgoh")
                {
                    if (IsProcessRunning("SWGoH"))
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(FindVisibleWindowsForProcess("SWGoH", null, false), ResolveBuiltinUseSecondary("swgoh", false), false);
                            return "{\"ok\":true,\"message\":\"SWGoH ya está abierto\"}";
                        }
                        CloseProcessCleanly("SWGoH");
                        lock (StatsLock) { AppSwgoh = false; }
                        lock (SwgohEaLock) { LastSwgohOpen = false; }
                        if (AppConfig.SwgohHideEaApp) HideEaDesktopAfterSwgohCloseAsync();
                        return "{\"ok\":true,\"message\":\"Cerrando SWGoH\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"SWGoH ya está cerrado\"}";
                    lock (SwgohEaLock) { SwgohLaunchUtc = DateTime.UtcNow; }
                    ProcessStartInfo psi = new ProcessStartInfo(AppConfig.SwgohPath);
                    psi.WorkingDirectory = Path.GetDirectoryName(AppConfig.SwgohPath);
                    psi.UseShellExecute = true;
                    StartDetached(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("SWGoH", null, false); }, ResolveBuiltinUseSecondary("swgoh", false), true);
                    return "{\"ok\":true,\"message\":\"Abriendo SWGoH\"}";
                }
                if (id == "ytmusic")
                {
                    List<IntPtr> wins = FindVisibleWindowsForProcess("chrome", "YouTube Music", false);
                    if (wins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(wins, ResolveBuiltinUseSecondary("ytmusic", true), false);
                            return "{\"ok\":true,\"message\":\"YouTube Music ya está abierto\"}";
                        }
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        lock (StatsLock) { AppYtMusic = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando YouTube Music\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"YouTube Music ya está cerrado\"}";
                    string chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
                    if (!File.Exists(chrome)) chrome = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
                    ProcessStartInfo psi = new ProcessStartInfo(chrome, "--profile-directory=Default --app-id=cinhimbnkkaeohfgghhklpknlkffjgod");
                    psi.UseShellExecute = true;
                    StartDetached(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("chrome", "YouTube Music", false); }, ResolveBuiltinUseSecondary("ytmusic", true), true);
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
                        if (m == "open")
                        {
                            FocusFirstWindow(wins, ResolveBuiltinUseSecondary("taskmgr", true), false);
                            return "{\"ok\":true,\"message\":\"Administrador de tareas ya está abierto\"}";
                        }
                        for (int i = 0; i < wins.Count; i++) PostMessage(wins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        CloseProcessCleanly("Taskmgr");
                        lock (StatsLock) { AppTaskMgr = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando Administrador de tareas\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Administrador de tareas ya está cerrado\"}";
                    ProcessStartInfo psi = new ProcessStartInfo("taskmgr.exe");
                    psi.UseShellExecute = true;
                    psi.WindowStyle = ProcessWindowStyle.Maximized;
                    StartDetached(psi);
                    WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess("Taskmgr", null, false); }, ResolveBuiltinUseSecondary("taskmgr", true), true);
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
                if (id == "snip")
                {
                    SendWinShiftKey(VK_S);
                    return "{\"ok\":true,\"message\":\"Recorte de pantalla\"}";
                }
                if (id == "clipboard")
                {
                    SendWinKey(VK_V);
                    return "{\"ok\":true,\"message\":\"Portapapeles\"}";
                }
                if (id == "alttab")
                {
                    SendAltKey(VK_TAB);
                    return "{\"ok\":true,\"message\":\"Cambiar ventana\"}";
                }
                if (id == "closewin")
                {
                    SendAltKey(VK_F4);
                    return "{\"ok\":true,\"message\":\"Cerrando ventana activa\"}";
                }
                if (id == "playpause")
                {
                    if (!MediaManager.Control("playpause")) SendMediaKey(VK_MEDIA_PLAY_PAUSE);
                    return "{\"ok\":true,\"message\":\"Play / Pausa\"}";
                }
                if (id == "nexttrack")
                {
                    if (!MediaManager.Control("next")) SendMediaKey(VK_MEDIA_NEXT_TRACK);
                    return "{\"ok\":true,\"message\":\"Siguiente pista\"}";
                }
                if (id == "prevtrack")
                {
                    if (!MediaManager.Control("prev")) SendMediaKey(VK_MEDIA_PREV_TRACK);
                    return "{\"ok\":true,\"message\":\"Pista anterior\"}";
                }
                if (id == "volmute")
                {
                    bool muted = AudioManager.ToggleMasterMute();
                    lock (StatsLock) { MasterMuted = muted; }
                    return "{\"ok\":true,\"muted\":" + (muted ? "true" : "false") + ",\"message\":\"" + (muted ? "PC silenciada" : "Sonido restaurado") + "\"}";
                }
                if (id == "explorer")
                {
                    List<IntPtr> expWins = FindVisibleWindowsByClass("CabinetWClass", null);
                    if (expWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(expWins, false, false);
                            return "{\"ok\":true,\"message\":\"Explorador ya está abierto\"}";
                        }
                        CloseWindowHandles(expWins);
                        return "{\"ok\":true,\"message\":\"Cerrando Explorador\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Explorador ya está cerrado\"}";
                    StartDetached("explorer.exe");
                    return "{\"ok\":true,\"message\":\"Abriendo Explorador\"}";
                }
                if (id == "downloads")
                {
                    List<IntPtr> dlWins = new List<IntPtr>();
                    dlWins.AddRange(FindVisibleWindowsByClass("CabinetWClass", "Descargas"));
                    dlWins.AddRange(FindVisibleWindowsByClass("CabinetWClass", "Downloads"));
                    if (dlWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(dlWins, false, false);
                            return "{\"ok\":true,\"message\":\"Descargas ya está abierto\"}";
                        }
                        CloseWindowHandles(dlWins);
                        return "{\"ok\":true,\"message\":\"Cerrando Descargas\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Descargas ya está cerrado\"}";
                    string dlDir = Directory.Exists(@"E:\Descargas")
                        ? @"E:\Descargas"
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                    StartDetached(new ProcessStartInfo("explorer.exe", dlDir));
                    return "{\"ok\":true,\"message\":\"Abriendo Descargas\"}";
                }
                if (id == "calc")
                {
                    List<IntPtr> calcWins = new List<IntPtr>();
                    calcWins.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Calculadora"));
                    calcWins.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Calculator"));
                    calcWins.AddRange(FindVisibleWindowsForProcess("CalculatorApp", null, false));
                    calcWins.AddRange(FindVisibleWindowsForProcess("Calculator", null, false));
                    if (calcWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(calcWins, false, false);
                            return "{\"ok\":true,\"message\":\"Calculadora ya está abierta\"}";
                        }
                        CloseWindowHandles(calcWins);
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            Thread.Sleep(300);
                            try
                            {
                                List<IntPtr> rem = FindVisibleWindowsByClass("ApplicationFrameWindow", "Calculadora");
                                rem.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Calculator"));
                                if (rem.Count > 0) CloseProcessCleanly("CalculatorApp", "Calculator");
                            }
                            catch { }
                        });
                        return "{\"ok\":true,\"message\":\"Cerrando Calculadora\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Calculadora ya está cerrada\"}";
                    StartDetached("calc.exe");
                    return "{\"ok\":true,\"message\":\"Abriendo Calculadora\"}";
                }
                if (id == "notepad")
                {
                    List<IntPtr> npWins = new List<IntPtr>();
                    npWins.AddRange(FindVisibleWindowsForProcess("Notepad", null, false));
                    npWins.AddRange(FindVisibleWindowsForProcess("notepad", null, false));
                    if (npWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(npWins, false, false);
                            return "{\"ok\":true,\"message\":\"Bloc de notas ya está abierto\"}";
                        }
                        CloseWindowHandles(npWins);
                        return "{\"ok\":true,\"message\":\"Cerrando Bloc de notas\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Bloc de notas ya está cerrado\"}";
                    StartDetached("notepad.exe");
                    return "{\"ok\":true,\"message\":\"Abriendo Bloc de notas\"}";
                }
                if (id == "settings")
                {
                    List<IntPtr> setWins = new List<IntPtr>();
                    setWins.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Configuración"));
                    setWins.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Settings"));
                    setWins.AddRange(FindVisibleWindowsForProcess("SystemSettings", null, false));
                    if (setWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(setWins, false, false);
                            return "{\"ok\":true,\"message\":\"Configuración ya está abierta\"}";
                        }
                        CloseWindowHandles(setWins);
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            Thread.Sleep(350);
                            try
                            {
                                List<IntPtr> rem = FindVisibleWindowsByClass("ApplicationFrameWindow", "Configuración");
                                rem.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Settings"));
                                rem.AddRange(FindVisibleWindowsForProcess("SystemSettings", null, false));
                                if (rem.Count > 0) CloseProcessCleanly("SystemSettings");
                            }
                            catch { }
                        });
                        lock (StatsLock) { AppSettings = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando Configuración\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Configuración ya está cerrada\"}";
                    ProcessStartInfo setPsi = new ProcessStartInfo("ms-settings:");
                    setPsi.UseShellExecute = true;
                    StartDetached(setPsi);
                    return "{\"ok\":true,\"message\":\"Abriendo Configuración\"}";
                }
                if (id == "whatsapp" || id == "preset_whatsapp")
                {
                    List<IntPtr> waWins = FindWhatsAppWindows();
                    if (waWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(waWins, false, false);
                            return "{\"ok\":true,\"message\":\"WhatsApp ya está abierto\"}";
                        }
                        CloseWindowHandles(waWins);
                        return "{\"ok\":true,\"message\":\"Cerrando WhatsApp\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"WhatsApp ya está cerrado\"}";
                    ProcessStartInfo waPsi = new ProcessStartInfo("whatsapp:");
                    waPsi.UseShellExecute = true;
                    StartDetached(waPsi);
                    return "{\"ok\":true,\"message\":\"Abriendo WhatsApp\"}";
                }
                if (id == "spotify")
                {
                    List<IntPtr> spWins = FindVisibleWindowsForProcess("Spotify", null, false);
                    if (spWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(spWins, false, false);
                            return "{\"ok\":true,\"message\":\"Spotify ya está abierto\"}";
                        }
                        CloseWindowHandles(spWins);
                        return "{\"ok\":true,\"message\":\"Cerrando Spotify\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Spotify ya está cerrado\"}";
                    ProcessStartInfo spPsi = new ProcessStartInfo("spotify:");
                    spPsi.UseShellExecute = true;
                    StartDetached(spPsi);
                    return "{\"ok\":true,\"message\":\"Abriendo Spotify\"}";
                }
                if (id == "bluetooth")
                {
                    ProcessStartInfo btPsi = new ProcessStartInfo("explorer.exe", "ms-actioncenter:controlcenter/bluetooth");
                    btPsi.UseShellExecute = true;
                    StartDetached(btPsi);
                    return "{\"ok\":true,\"message\":\"Menú Bluetooth\"}";
                }
                if (id == "xbox")
                {
                    List<IntPtr> xboxWins = new List<IntPtr>();
                    xboxWins.AddRange(FindVisibleWindowsForProcess("XboxPcApp", null, false));
                    xboxWins.AddRange(FindVisibleWindowsForProcess("XboxPcAppFT", null, false));
                    xboxWins.AddRange(FindVisibleWindowsByClass("ApplicationFrameWindow", "Xbox"));
                    if (xboxWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(xboxWins, false, false);
                            return "{\"ok\":true,\"message\":\"Xbox ya está abierto\"}";
                        }
                        CloseWindowHandles(xboxWins);
                        lock (StatsLock) { AppXbox = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando Xbox\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Xbox ya está cerrado\"}";
                    StartDetached(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App"));
                    return "{\"ok\":true,\"message\":\"Abriendo Xbox\"}";
                }
                if (id == "epic")
                {
                    List<IntPtr> epicWins = FindVisibleWindowsForProcess("EpicGamesLauncher", null, false);
                    if (epicWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(epicWins, false, false);
                            return "{\"ok\":true,\"message\":\"Epic Games ya está abierto\"}";
                        }
                        CloseWindowHandles(epicWins);
                        lock (StatsLock) { AppEpic = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando Epic Games\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Epic Games ya está cerrado\"}";
                    string epicLocal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Epic Games\Launcher\EpicGamesLauncher.exe");
                    string epicPf = @"C:\Program Files (x86)\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe";
                    string epicExe = File.Exists(epicLocal) ? epicLocal : (File.Exists(epicPf) ? epicPf : "");
                    if (!string.IsNullOrEmpty(epicExe))
                    {
                        ProcessStartInfo epicPsi = new ProcessStartInfo(epicExe);
                        epicPsi.WorkingDirectory = Path.GetDirectoryName(epicExe);
                        epicPsi.UseShellExecute = true;
                        StartDetached(epicPsi);
                    }
                    else
                    {
                        ProcessStartInfo epicUri = new ProcessStartInfo("com.epicgames.launcher://");
                        epicUri.UseShellExecute = true;
                        StartDetached(epicUri);
                    }
                    return "{\"ok\":true,\"message\":\"Abriendo Epic Games\"}";
                }
                if (id == "ea")
                {
                    List<IntPtr> eaWins = FindVisibleWindowsForProcess("EADesktop", null, false);
                    if (eaWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(eaWins, false, false);
                            return "{\"ok\":true,\"message\":\"EA App ya está abierta\"}";
                        }
                        CloseWindowHandles(eaWins);
                        lock (StatsLock) { AppEa = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando EA App\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"EA App ya está cerrada\"}";
                    try
                    {
                        ProcessStartInfo eaUri = new ProcessStartInfo("origin2://library/open");
                        eaUri.UseShellExecute = true;
                        StartDetached(eaUri);
                    }
                    catch
                    {
                        string eaLauncher = @"C:\Program Files\Electronic Arts\EA Desktop\EA Desktop\EALauncher.exe";
                        string eaDesktop = @"C:\Program Files\Electronic Arts\EA Desktop\EA Desktop\EADesktop.exe";
                        string eaExe = File.Exists(eaLauncher) ? eaLauncher : (File.Exists(eaDesktop) ? eaDesktop : "");
                        if (string.IsNullOrEmpty(eaExe)) return "{\"ok\":false,\"message\":\"No se encontró EA App\"}";
                        ProcessStartInfo eaPsi = new ProcessStartInfo(eaExe);
                        eaPsi.WorkingDirectory = Path.GetDirectoryName(eaExe);
                        eaPsi.UseShellExecute = true;
                        StartDetached(eaPsi);
                    }
                    return "{\"ok\":true,\"message\":\"Abriendo EA App\"}";
                }
                if (id == "ubisoft")
                {
                    List<IntPtr> ubiWins = new List<IntPtr>();
                    ubiWins.AddRange(FindVisibleWindowsForProcess("upc", null, false));
                    ubiWins.AddRange(FindVisibleWindowsForProcess("UbisoftConnect", null, false));
                    if (ubiWins.Count > 0)
                    {
                        if (m == "open")
                        {
                            FocusFirstWindow(ubiWins, false, false);
                            return "{\"ok\":true,\"message\":\"Ubisoft Connect ya está abierto\"}";
                        }
                        CloseWindowHandles(ubiWins);
                        lock (StatsLock) { AppUbisoft = false; }
                        return "{\"ok\":true,\"message\":\"Cerrando Ubisoft Connect\"}";
                    }
                    if (m == "close") return "{\"ok\":true,\"message\":\"Ubisoft Connect ya está cerrado\"}";
                    string ubiExe = @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\UbisoftConnect.exe";
                    if (File.Exists(ubiExe))
                    {
                        ProcessStartInfo ubiPsi = new ProcessStartInfo(ubiExe);
                        ubiPsi.WorkingDirectory = Path.GetDirectoryName(ubiExe);
                        ubiPsi.UseShellExecute = true;
                        StartDetached(ubiPsi);
                    }
                    else
                    {
                        ProcessStartInfo ubiUri = new ProcessStartInfo("uplay://");
                        ubiUri.UseShellExecute = true;
                        StartDetached(ubiUri);
                    }
                    return "{\"ok\":true,\"message\":\"Abriendo Ubisoft Connect\"}";
                }
                if (id == "phone_usbtether" || id == "phone_wifi" || id == "phone_data" ||
                    id == "phone_bt" || id == "phone_screenoff" || id == "phone_screenshot" ||
                    id == "phone_notifs")
                {
                    string pResp = UsbPhoneWatcher.HandlePhoneAction(id);
                    if (id == "phone_usbtether") InvalidateStatsCache();
                    return pResp;
                }
                if (id == "demo")
                {
                    bool next = !DemoSimulator.Enabled;
                    DemoSimulator.SetEnabled(next);
                    AppConfig.Save(BaseDir);
                    return "{\"ok\":true,\"demoMode\":" + (next ? "true" : "false") + ",\"message\":\"" + (next ? "Modo Demo activado" : "Modo Demo desactivado") + "\"}";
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
                        try { UsbPhoneWatcher.NotifyPhoneTvPower("off", true); } catch { }
                        Thread.Sleep(400);
                        try { Application.SetSuspendState(PowerState.Suspend, false, false); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Suspendiendo PC...\"}";
                }
                if (id == "restart")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try { UsbPhoneWatcher.NotifyPhoneTvPower("off", true); } catch { }
                        Thread.Sleep(400);
                        try { StartDetached(new ProcessStartInfo("shutdown", "/r /t 0")); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Reiniciando PC...\"}";
                }
                if (id == "shutdown")
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try { UsbPhoneWatcher.NotifyPhoneTvPower("off", true); } catch { }
                        Thread.Sleep(400);
                        try { StartDetached(new ProcessStartInfo("shutdown", "/s /t 0")); } catch { }
                    });
                    return "{\"ok\":true,\"message\":\"Apagando PC...\"}";
                }
                AppConfig.CustomButtonConfig customBtn = AppConfig.FindCustomButton((actionId ?? "").Trim());
                if (customBtn != null && !string.IsNullOrEmpty(customBtn.Target))
                {
                    string kind = (customBtn.Kind ?? "").Trim().ToLowerInvariant();
                    string target = customBtn.Target.Trim();
                    string label = string.IsNullOrEmpty(customBtn.Label) ? customBtn.Id : customBtn.Label;
                    if (kind == "url")
                    {
                        if (target.StartsWith("spotify:", StringComparison.OrdinalIgnoreCase))
                        {
                            List<IntPtr> spWins = FindVisibleWindowsForProcess("Spotify", null, false);
                            if (spWins.Count > 0)
                            {
                                if (m == "open")
                                {
                                    FocusFirstWindow(spWins, false, false);
                                    return "{\"ok\":true,\"message\":\"" + Esc(label) + " ya está abierto\"}";
                                }
                                CloseWindowHandles(spWins);
                                return "{\"ok\":true,\"message\":\"Cerrando " + Esc(label) + "\"}";
                            }
                            if (m == "close") return "{\"ok\":true,\"message\":\"" + Esc(label) + " ya está cerrado\"}";
                            ProcessStartInfo spPsi = new ProcessStartInfo(target);
                            spPsi.UseShellExecute = true;
                            StartDetached(spPsi);
                            return "{\"ok\":true,\"message\":\"Abriendo " + Esc(label) + "\"}";
                        }
                        if (target.StartsWith("whatsapp:", StringComparison.OrdinalIgnoreCase))
                        {
                            List<IntPtr> waWins = FindWhatsAppWindows();
                            if (waWins.Count > 0)
                            {
                                if (m == "open")
                                {
                                    FocusFirstWindow(waWins, false, false);
                                    return "{\"ok\":true,\"message\":\"" + Esc(label) + " ya está abierto\"}";
                                }
                                CloseWindowHandles(waWins);
                                return "{\"ok\":true,\"message\":\"Cerrando " + Esc(label) + "\"}";
                            }
                            if (m == "close") return "{\"ok\":true,\"message\":\"" + Esc(label) + " ya está cerrado\"}";
                            ProcessStartInfo waPsi = new ProcessStartInfo(target);
                            waPsi.UseShellExecute = true;
                            StartDetached(waPsi);
                            return "{\"ok\":true,\"message\":\"Abriendo " + Esc(label) + "\"}";
                        }
                        if (m == "close")
                        {
                            return "{\"ok\":false,\"message\":\"No puedo cerrar " + Esc(label) + "\"}";
                        }
                        if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                            target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                            target.Contains("://") ||
                            Regex.IsMatch(target, "^[a-zA-Z][a-zA-Z0-9+.-]*:$"))
                        {
                            ProcessStartInfo urlPsi = new ProcessStartInfo(target);
                            urlPsi.UseShellExecute = true;
                            StartDetached(urlPsi);
                            return "{\"ok\":true,\"message\":\"Abriendo " + Esc(label) + "\"}";
                        }
                        return "{\"ok\":false,\"message\":\"URL no válida\"}";
                    }
                    if (kind == "app")
                    {
                        if (!File.Exists(target))
                        {
                            return "{\"ok\":false,\"message\":\"No se encontró: " + Esc(target) + "\"}";
                        }
                        string procName = Path.GetFileNameWithoutExtension(target);
                        string mon = (customBtn.Monitor ?? "auto").Trim().ToLowerInvariant();
                        List<IntPtr> openWins = FindVisibleWindowsForProcess(procName, null, true);
                        List<IntPtr> minWins = FindVisibleWindowsForProcess(procName, null, false);
                        if (m == "open")
                        {
                            if (openWins.Count > 0)
                            {
                                FocusFirstWindow(openWins, mon == "secondary", (mon == "primary" || mon == "secondary"));
                                return "{\"ok\":true,\"message\":\"" + Esc(label) + " ya está abierto\"}";
                            }
                            if (minWins.Count > 0)
                            {
                                FocusFirstWindow(minWins, mon == "secondary", (mon == "primary" || mon == "secondary"));
                                return "{\"ok\":true,\"message\":\"Enfocando " + Esc(label) + "\"}";
                            }
                        }
                        else if (m == "close")
                        {
                            List<IntPtr> allAppWins = new List<IntPtr>();
                            allAppWins.AddRange(openWins);
                            allAppWins.AddRange(minWins);
                            allAppWins = DedupeHandles(allAppWins);
                            if (allAppWins.Count > 0)
                            {
                                CloseWindowHandles(allAppWins);
                                return "{\"ok\":true,\"message\":\"Cerrando " + Esc(label) + "\"}";
                            }
                            if (IsProcessRunning(procName))
                            {
                                CloseProcessCleanly(procName);
                                return "{\"ok\":true,\"message\":\"Cerrando " + Esc(label) + "\"}";
                            }
                            return "{\"ok\":true,\"message\":\"" + Esc(label) + " ya está cerrado\"}";
                        }
                        else
                        {
                            if (openWins.Count > 0)
                            {
                                for (int i = 0; i < openWins.Count; i++) PostMessage(openWins[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                                return "{\"ok\":true,\"message\":\"Cerrando " + Esc(label) + "\"}";
                            }
                            if (minWins.Count > 0)
                            {
                                FocusFirstWindow(minWins, mon == "secondary", (mon == "primary" || mon == "secondary"));
                                return "{\"ok\":true,\"message\":\"Enfocando " + Esc(label) + "\"}";
                            }
                        }
                        ProcessStartInfo appPsi = new ProcessStartInfo(target);
                        appPsi.WorkingDirectory = Path.GetDirectoryName(target);
                        appPsi.UseShellExecute = true;
                        StartDetached(appPsi);
                        if (mon == "primary" || mon == "secondary")
                        {
                            bool useSec = (mon == "secondary");
                            string capProc = procName;
                            WaitAndPlaceAsync(delegate { return FindVisibleWindowsForProcess(capProc, null, false); }, useSec, true);
                        }
                        return "{\"ok\":true,\"message\":\"Abriendo " + Esc(label) + "\"}";
                    }
                    if (kind == "macro")
                    {
                        if (ExecuteMacroCombo(target))
                        {
                            return "{\"ok\":true,\"message\":\"Macro: " + Esc(label) + "\"}";
                        }
                        return "{\"ok\":false,\"message\":\"Macro no válida: " + Esc(target) + "\"}";
                    }
                }
                return "{\"ok\":false,\"message\":\"Acción desconocida\"}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("HandleAction:" + id, ex);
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
                        string raw = pairs[i].Substring(eq + 1);
                        try
                        {
                            return Uri.UnescapeDataString(raw.Replace('+', ' '));
                        }
                        catch (UriFormatException)
                        {
                            return raw;
                        }
                    }
                }
            }
            return "";
        }

        private static bool ReadHttpRequest(NetworkStream stream, out string headers, out string body)
        {
            headers = null;
            body = "";
            byte[] chunk = new byte[2048];
            using (MemoryStream ms = new MemoryStream(4096))
            {
                int headerEnd = -1;
                while (ms.Length < 32768)
                {
                    int n;
                    try
                    {
                        n = stream.Read(chunk, 0, chunk.Length);
                    }
                    catch
                    {
                        return false;
                    }
                    if (n <= 0)
                    {
                        if (ms.Length == 0) return false;
                        break;
                    }
                    ms.Write(chunk, 0, n);
                    byte[] arr = ms.GetBuffer();
                    int len = (int)ms.Length;
                    for (int i = Math.Max(3, len - n); i < len; i++)
                    {
                        if (arr[i - 3] == 13 && arr[i - 2] == 10 && arr[i - 1] == 13 && arr[i] == 10)
                        {
                            headerEnd = i + 1;
                            break;
                        }
                    }
                    if (headerEnd > 0) break;
                }
                if (ms.Length == 0 || headerEnd < 0) return false;

                byte[] allBuf = ms.GetBuffer();
                int totalRead = (int)ms.Length;
                headers = Encoding.ASCII.GetString(allBuf, 0, headerEnd);

                int contentLength = 0;
                string[] hLines = headers.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < hLines.Length; i++)
                {
                    if (hLines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    {
                        int cl;
                        if (!int.TryParse(hLines[i].Substring("Content-Length:".Length).Trim(), out cl) || cl < 0 || cl > 262144)
                        {
                            return false;
                        }
                        contentLength = cl;
                    }
                }

                if (contentLength > 0)
                {
                    using (MemoryStream bodyMs = new MemoryStream(contentLength))
                    {
                        int already = totalRead - headerEnd;
                        if (already > 0)
                        {
                            bodyMs.Write(allBuf, headerEnd, Math.Min(already, contentLength));
                        }
                        while (bodyMs.Length < contentLength)
                        {
                            int rem = contentLength - (int)bodyMs.Length;
                            int toRead = Math.Min(rem, chunk.Length);
                            int rn;
                            try
                            {
                                rn = stream.Read(chunk, 0, toRead);
                            }
                            catch
                            {
                                return false;
                            }
                            if (rn <= 0) return false;
                            bodyMs.Write(chunk, 0, rn);
                        }
                        if (bodyMs.Length < contentLength) return false;
                        if (bodyMs.Length > 0)
                        {
                            body = Encoding.UTF8.GetString(bodyMs.GetBuffer(), 0, (int)bodyMs.Length);
                        }
                    }
                }
                return true;
            }
        }

        private static bool IsAllowedCorsOrigin(string origin)
        {
            if (string.IsNullOrEmpty(origin)) return false;
            if (origin.IndexOf('\r') >= 0 || origin.IndexOf('\n') >= 0) return false;

            Uri uri;
            if (!Uri.TryCreate(origin, UriKind.Absolute, out uri)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return false;
            if (uri.AbsolutePath != "/") return false;

            string scheme = uri.Scheme.ToLowerInvariant();
            if (scheme != "http" && scheme != "https") return false;
            if (origin.IndexOf('/', scheme.Length + 3) >= 0 || origin.IndexOf('?') >= 0 || origin.IndexOf('#') >= 0 || origin.IndexOf('@') >= 0) return false;

            string host = uri.Host;
            if (string.IsNullOrEmpty(host)) return false;

            if (string.Equals(host, "appassets.androidplatform.net", StringComparison.OrdinalIgnoreCase))
            {
                return uri.IsDefaultPort;
            }

            if (scheme != "http") return false;

            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            IPAddress ip;
            if (IPAddress.TryParse(host, out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            {
                if (!string.Equals(ip.ToString(), host, StringComparison.Ordinal)) return false;
                byte[] b = ip.GetAddressBytes();
                if (b[0] == 127 && b[1] == 0 && b[2] == 0 && b[3] == 1) return true;
                if (b[0] == 192 && b[1] == 168) return true;
                if (b[0] == 10) return true;
                if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            }
            return false;
        }

        private static string FindChromeExecutablePath()
        {
            string pf = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
            if (File.Exists(pf)) return pf;
            string pf86 = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
            if (File.Exists(pf86)) return pf86;
            try
            {
                string local = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Google\Chrome\Application\chrome.exe"
                );
                if (File.Exists(local)) return local;
            }
            catch { }
            return "";
        }

        private static List<IntPtr> FindNormalChromeWindows()
        {
            List<IntPtr> all = FindVisibleWindowsForProcess("chrome", null, false);
            List<IntPtr> result = new List<IntPtr>();
            for (int i = 0; i < all.Count; i++)
            {
                IntPtr h = all[i];
                if (h == IntPtr.Zero) continue;
                try
                {
                    int len = GetWindowTextLength(h);
                    if (len <= 0) continue;
                    StringBuilder sb = new StringBuilder(len + 1);
                    GetWindowText(h, sb, sb.Capacity);
                    string title = sb.ToString();
                    if (string.IsNullOrEmpty(title)) continue;
                    if (title.IndexOf("YouTube Music", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (title.IndexOf("Picture in picture", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (title.IndexOf("Imagen en imagen", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    result.Add(h);
                }
                catch { }
            }
            return result;
        }

        private static void OpenUrlOnSecondaryMonitor(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            Screen secondary = GetTargetScreen(true);
            string chromeExe = FindChromeExecutablePath();
            if (string.IsNullOrEmpty(chromeExe))
            {
                ProcessStartInfo fallback = new ProcessStartInfo(url);
                fallback.UseShellExecute = true;
                StartDetached(fallback);
                return;
            }

            List<IntPtr> chromeWins = FindNormalChromeWindows();
            IntPtr secHwnd = IntPtr.Zero;
            Screen[] allScreens = Screen.AllScreens;
            bool singleMonitor = (allScreens == null || allScreens.Length <= 1);
            for (int i = 0; i < chromeWins.Count; i++)
            {
                try
                {
                    Screen ws = Screen.FromHandle(chromeWins[i]);
                    if (singleMonitor || string.Equals(ws.DeviceName, secondary.DeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        secHwnd = chromeWins[i];
                        break;
                    }
                }
                catch { }
            }

            if (secHwnd != IntPtr.Zero)
            {
                try
                {
                    if (IsIconic(secHwnd)) ShowWindow(secHwnd, SW_RESTORE);
                    SetForegroundWindow(secHwnd);
                }
                catch { }
                Thread.Sleep(80);
                ProcessStartInfo tabPsi = new ProcessStartInfo(chromeExe, "\"" + url + "\"");
                tabPsi.UseShellExecute = false;
                StartDetached(tabPsi);
                return;
            }

            HashSet<long> existing = new HashSet<long>();
            for (int i = 0; i < chromeWins.Count; i++)
            {
                existing.Add(chromeWins[i].ToInt64());
            }
            string args = "--new-window --window-position=" + secondary.WorkingArea.Left + "," + secondary.WorkingArea.Top + " \"" + url + "\"";
            ProcessStartInfo winPsi = new ProcessStartInfo(chromeExe, args);
            winPsi.UseShellExecute = false;
            StartDetached(winPsi);

            WaitAndPlaceAsync(delegate
            {
                List<IntPtr> nowWins = FindNormalChromeWindows();
                List<IntPtr> added = new List<IntPtr>();
                for (int i = 0; i < nowWins.Count; i++)
                {
                    if (!existing.Contains(nowWins[i].ToInt64()))
                    {
                        added.Add(nowWins[i]);
                    }
                }
                return added;
            }, true, true);
        }

        private static string HandleWebSearch(string engine, string query)
        {
            string q = (query ?? "").Trim();
            if (string.IsNullOrEmpty(q))
            {
                return "{\"ok\":false,\"message\":\"Falta la consulta de búsqueda\"}";
            }
            if (q.Length > 500) q = q.Substring(0, 500);

            string eng = (engine ?? "google").Trim().ToLowerInvariant();
            string url;
            string label;
            if (eng == "gemini")
            {
                url = "https://gemini.google.com/app#pcmon_q=" + Uri.EscapeDataString(q);
                label = "Gemini";
            }
            else if (eng == "youtube")
            {
                url = "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(q);
                label = "YouTube";
            }
            else
            {
                eng = "google";
                url = "https://www.google.com/search?q=" + Uri.EscapeDataString(q);
                label = "Google";
            }

            try
            {
                OpenUrlOnSecondaryMonitor(url);
                string shortQ = q.Length > 60 ? (q.Substring(0, 57) + "...") : q;
                return "{\"ok\":true,\"engine\":\"" + Esc(eng) + "\",\"message\":\"Buscando en " + label + ": " + Esc(shortQ) + "\"}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("HandleWebSearch", ex);
                return "{\"ok\":false,\"message\":\"No se pudo abrir Chrome\"}";
            }
        }

        private static bool IsExclusiveWriteRoute(string path)
        {
            return path == "/api/pip/hide" || path == "/api/pip/stop" ||
                   path == "/api/media/playpause" || path == "/api/media/seek" ||
                   path == "/api/volume" || path == "/api/volume/step" ||
                   path == "/api/volume/mute" || path == "/api/audio/select" ||
                   path == "/api/audio/appvol" || path == "/api/audio/appmute" ||
                   path == "/api/action" || path == "/api/search" || path == "/api/games/launch" ||
                   path == "/api/discord/action" || path == "/api/demo/toggle" ||
                   path == "/api/demo/event" || path == "/api/sessions/clear" ||
                   path == "/api/sessions/delete" ||
                   path == "/api/temps/sample" || path == "/api/temps/clear" ||
                   path == "/api/bluetooth/toggle" || path == "/api/bluetooth/radio";
        }

        private static bool IsAuthorizedForWrite(string[] headerLines, string query)
        {
            string required = AppConfig.ApiToken;
            if (string.IsNullOrEmpty(required)) return true;

            string token = GetQueryParam(query, "token");
            if (string.IsNullOrEmpty(token))
            {
                for (int i = 1; i < headerLines.Length; i++)
                {
                    if (headerLines[i].StartsWith("X-PCMonitor-Token:", StringComparison.OrdinalIgnoreCase))
                    {
                        token = headerLines[i].Substring("X-PCMonitor-Token:".Length).Trim();
                        break;
                    }
                }
            }
            return string.Equals(token, required, StringComparison.Ordinal);
        }

        private static void HandleClient(object obj)
        {
            TcpClient client = (TcpClient)obj;
            NetworkStream stream = null;
            bool handedOffToPip = false;
            try
            {
                client.NoDelay = true;
                client.SendTimeout = 4000;
                stream = client.GetStream();
                for (int reqCount = 0; reqCount < 100 && Running; reqCount++)
                    {
                        client.ReceiveTimeout = (reqCount == 0) ? 3000 : 15000;
                        string request;
                        string reqBody;
                        if (!ReadHttpRequest(stream, out request, out reqBody) || string.IsNullOrEmpty(request)) break;

                        string[] lines = request.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length == 0) break;
                        string[] reqParts = lines[0].Split(' ');
                        string method = reqParts.Length >= 1 ? reqParts[0].ToUpperInvariant() : "GET";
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
                        bool hasBody = !string.IsNullOrEmpty(reqBody);
                        string origin = "";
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
                            else if (ln.StartsWith("Origin:", StringComparison.OrdinalIgnoreCase))
                            {
                                origin = ln.Substring("Origin:".Length).Trim();
                            }
                        }
                        string allowedOrigin = (!string.IsNullOrEmpty(origin) && IsAllowedCorsOrigin(origin)) ? origin : null;
                        bool originDisallowed = (!string.IsNullOrEmpty(origin) && allowedOrigin == null);
                        bool keepAlive = !hasConnClose && !hasBody;

                        if (method == "OPTIONS")
                        {
                            SendResponse(stream, "204 No Content", "text/plain", new byte[0], false, keepAlive, 0, allowedOrigin);
                            if (!keepAlive) break;
                            continue;
                        }

                        if (path == "/api/stats")
                        {
                            string pageStr = GetQueryParam(query, "page");
                            int pg;
                            if (!string.IsNullOrEmpty(pageStr) && int.TryParse(pageStr, out pg))
                            {
                                if (pg < 0) pg = 0;
                                if (pg > 3) pg = 3;
                                LastClientPage = pg;
                            }
                            TouchClient();
                            bool useGzip;
                            byte[] payload = GetStatsBytesCached(acceptGzip, out useGzip);
                            WriteHttpResponse(stream, "200 OK", "application/json; charset=utf-8", payload, useGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/diag")
                        {
                            double uptimeSec = (DateTime.UtcNow - StartedUtc).TotalSeconds;
                            long hits, misses;
                            lock (StatsCacheLock) { hits = StatsCacheHits; misses = StatsCacheMisses; }
                            string json = AppLogger.BuildDiagJson(
                                uptimeSec,
                                IsClientActive(),
                                IsNvidiaProcessRunning(),
                                hits,
                                misses,
                                Interlocked.Read(ref ProcessSnapshotCount),
                                UsbPhoneWatcher.PhoneUsbConnected,
                                UsbPhoneWatcher.ConnectedPhoneSerial);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/widgets")
                        {
                            TouchClient();
                            bool useGzip;
                            byte[] payload = WidgetManager.GetCachedWidgetsBytes(acceptGzip, out useGzip);
                            WriteHttpResponse(stream, "200 OK", "application/json; charset=utf-8", payload, useGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/league")
                        {
                            string slug = GetQueryParam(query, "slug");
                            string json = WidgetManager.GetLeagueDetailJson(slug);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/match/summary")
                        {
                            string evId = GetQueryParam(query, "event");
                            string json = WidgetManager.GetMatchSummaryJson(evId);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/pip/status")
                        {
                            string json = PipManager.GetStatusJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/pip/stream")
                        {
                            TouchClient();
                            string mode = GetQueryParam(query, "mode");
                            TcpClient pipClient = client;
                            NetworkStream pipStream = stream;
                            string pipOrigin = allowedOrigin;
                            Thread pipThread = new Thread(delegate()
                            {
                                try
                                {
                                    PipManager.StreamMjpeg(pipClient, pipStream, mode, pipOrigin);
                                }
                                catch { }
                                finally
                                {
                                    try { if (pipStream != null) pipStream.Dispose(); } catch { }
                                    try { if (pipClient != null) pipClient.Close(); } catch { }
                                }
                            });
                            pipThread.Name = "PipStream";
                            pipThread.IsBackground = true;
                            handedOffToPip = true;
                            try
                            {
                                pipThread.Start();
                            }
                            catch
                            {
                                handedOffToPip = false;
                                throw;
                            }
                            return;
                        }
                        else if (path == "/api/media/cover")
                        {
                            string mime;
                            byte[] img = MediaManager.GetCoverBytes(out mime);
                            if (img != null && img.Length > 0)
                            {
                                SendResponse(stream, "200 OK", mime, img, false, keepAlive, 0, allowedOrigin);
                            }
                            else
                            {
                                SendResponse(stream, "204 No Content", "text/plain", new byte[0], false, keepAlive, 0, allowedOrigin);
                            }
                        }
                        else if (path == "/api/icon/swgoh")
                        {
                            byte[] img = GetSwgohIconPng();
                            if (img != null && img.Length > 0)
                            {
                                SendResponse(stream, "200 OK", "image/png", img, false, keepAlive, 3600, allowedOrigin);
                            }
                            else
                            {
                                SendResponse(stream, "404 Not Found", "text/plain", new byte[0], false, keepAlive, 0, allowedOrigin);
                            }
                        }
                        else if (path == "/api/icon/custom")
                        {
                            string cid = GetQueryParam(query, "id");
                            byte[] img = GetCustomButtonIconPng(cid);
                            if (img != null && img.Length > 0)
                            {
                                SendResponse(stream, "200 OK", "image/png", img, false, keepAlive, 3600, allowedOrigin);
                            }
                            else
                            {
                                SendResponse(stream, "404 Not Found", "text/plain", new byte[0], false, keepAlive, 0, allowedOrigin);
                            }
                        }
                        else if (path == "/api/audio/devices")
                        {
                            string json = AudioManager.GetPlaybackDevicesJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/audio/sessions")
                        {
                            bool ytMusicOpen;
                            lock (StatsLock) { ytMusicOpen = AppYtMusic; }
                            string json = AudioManager.GetAppSessionsJson(LastActiveApp, ytMusicOpen);
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/bluetooth/devices")
                        {
                            string json = BluetoothManager.GetDevicesJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/games")
                        {
                            string json = GameLauncherManager.GetLibraryJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/games/cover")
                        {
                            string gid = GetQueryParam(query, "id");
                            string mime;
                            byte[] img = GameLauncherManager.GetCoverBytes(gid, out mime);
                            if (img != null && img.Length > 0)
                            {
                                SendResponse(stream, "200 OK", mime, img, false, keepAlive, 3600, allowedOrigin);
                            }
                            else
                            {
                                SendResponse(stream, "404 Not Found", "text/plain", new byte[0], false, keepAlive, 0, allowedOrigin);
                            }
                        }
                        else if (path == "/api/discord/details")
                        {
                            string json = DemoSimulator.Enabled ? DemoSimulator.BuildDiscordJson() : DiscordRpcManager.BuildJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/prefs/backup" && method == "GET")
                        {
                            string json = PrefsBackupManager.GetBackupJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/sessions" && method == "GET")
                        {
                            string json = GameSessionsManager.GetSessionsJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/api/temps/history" && method == "GET")
                        {
                            string json = DemoSimulator.Enabled ? DemoSimulator.BuildTempHistoryJson() : TempHistoryManager.GetHistoryJson();
                            SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (IsExclusiveWriteRoute(path) ||
                                 ((path == "/api/prefs/backup" || path == "/api/sessions") && method == "POST"))
                        {
                            if (method != "POST")
                            {
                                SendResponse(stream, "405 Method Not Allowed", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":false,\"error\":\"Usar POST\"}"), false, keepAlive, 0, allowedOrigin);
                                if (!keepAlive) break;
                                continue;
                            }
                            if (originDisallowed)
                            {
                                SendResponse(stream, "403 Forbidden", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":false,\"error\":\"Origen no permitido\"}"), false, keepAlive, 0, null);
                                if (!keepAlive) break;
                                continue;
                            }
                            if (!IsAuthorizedForWrite(lines, query))
                            {
                                SendResponse(stream, "401 Unauthorized", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":false,\"error\":\"Token requerido\"}"), false, keepAlive, 0, allowedOrigin);
                                if (!keepAlive) break;
                                continue;
                            }
                            TouchClient();

                            if (path == "/api/pip/hide")
                            {
                                bool hide = GetQueryParam(query, "state") == "1";
                                PipManager.SetHiddenOnPc(hide);
                                string json = PipManager.GetStatusJson();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/pip/stop")
                            {
                                bool restore = GetQueryParam(query, "restore") == "1";
                                PipManager.StopStream(restore);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/media/playpause")
                            {
                                if (!MediaManager.Control("playpause")) SendMediaKey(VK_MEDIA_PLAY_PAUSE);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0, allowedOrigin);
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
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0, allowedOrigin);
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
                                    InvalidateStatsCache();
                                }
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/volume/step")
                            {
                                int delta;
                                int newVol;
                                lock (StatsLock) { newVol = MasterVol; }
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
                                    InvalidateStatsCache();
                                }
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true,\"volume\":" + newVol + "}"), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/volume/mute")
                            {
                                bool m = AudioManager.ToggleMasterMute();
                                lock (StatsLock) { MasterMuted = m; }
                                InvalidateStatsCache();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true,\"muted\":" + (m ? "true" : "false") + "}"), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/audio/select")
                            {
                                string devId = GetQueryParam(query, "id");
                                string devName = AudioManager.SelectPlaybackDevice(devId);
                                string resp = "{\"ok\":true,\"message\":\"Audio: " + Esc(devName) + "\"}";
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/audio/appvol")
                            {
                                string proc = GetQueryParam(query, "proc");
                                int lvl;
                                if (int.TryParse(GetQueryParam(query, "level"), out lvl))
                                {
                                    AudioManager.SetAppVolume(proc, lvl);
                                }
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"ok\":true}"), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/audio/appmute")
                            {
                                string proc = GetQueryParam(query, "proc");
                                string resp = AudioManager.ToggleAppMute(proc);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/bluetooth/toggle")
                            {
                                string addr = GetQueryParam(query, "addr");
                                string connStr = GetQueryParam(query, "connect").Trim().ToLowerInvariant();
                                bool connect = connStr == "1" || connStr == "true";
                                string resp = BluetoothManager.ToggleDeviceJson(addr, connect);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/bluetooth/radio")
                            {
                                string onStr = GetQueryParam(query, "on").Trim().ToLowerInvariant();
                                bool turnOn = onStr == "1" || onStr == "true";
                                string resp = BluetoothManager.SetRadioJson(turnOn);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/action")
                            {
                                string id = GetQueryParam(query, "id");
                                string mode = GetQueryParam(query, "mode");
                                string resp = HandleAction(id, mode);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/search")
                            {
                                string engine = GetQueryParam(query, "engine");
                                string q = GetQueryParam(query, "q");
                                string resp = HandleWebSearch(engine, q);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/games/launch")
                            {
                                string gid = GetQueryParam(query, "id");
                                string resp = GameLauncherManager.LaunchGame(gid);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/discord/action")
                            {
                                string cmd = GetQueryParam(query, "cmd").Trim().ToLowerInvariant();
                                string resp;
                                if (DemoSimulator.Enabled)
                                {
                                    string demoCid = GetQueryParam(query, "cid").Trim();
                                    if (string.IsNullOrEmpty(demoCid)) demoCid = GetQueryParam(query, "uid").Trim();
                                    resp = DemoSimulator.HandleDiscordAction(
                                        cmd,
                                        GetQueryParam(query, "level"),
                                        GetQueryParam(query, "uid"),
                                        GetQueryParam(query, "volume"),
                                        GetQueryParam(query, "mute"),
                                        demoCid);
                                    InvalidateStatsCache();
                                    SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                                    if (!keepAlive) break;
                                    continue;
                                }
                                if (cmd == "leave")
                                {
                                    bool ok = DiscordRpcManager.LeaveVoiceChannel();
                                    resp = "{\"ok\":" + (ok ? "true" : "false") + ",\"message\":\"" + (ok ? "Desconectado de voz" : "Sin canal de voz activo") + "\"}";
                                }
                                else if (cmd == "mute")
                                {
                                    if (DiscordRpcManager.IsConnected)
                                    {
                                        bool newM = DiscordRpcManager.ToggleMute();
                                        resp = "{\"ok\":true,\"discordMuted\":" + (newM ? "true" : "false") + ",\"message\":\"" + (newM ? "Discord: Silenciado" : "Discord: Mic activo") + "\"}";
                                    }
                                    else
                                    {
                                        SendCtrlShiftKey(VK_M);
                                        resp = "{\"ok\":true,\"message\":\"Discord: Silenciar (Ctrl+Shift+M)\"}";
                                    }
                                }
                                else if (cmd == "deafen")
                                {
                                    if (DiscordRpcManager.IsConnected)
                                    {
                                        bool newD = DiscordRpcManager.ToggleDeafen();
                                        resp = "{\"ok\":true,\"discordDeafened\":" + (newD ? "true" : "false") + ",\"message\":\"" + (newD ? "Discord: Ensordecido" : "Discord: Audio activo") + "\"}";
                                    }
                                    else
                                    {
                                        SendCtrlShiftKey(VK_D);
                                        resp = "{\"ok\":true,\"message\":\"Discord: Ensordecer (Ctrl+Shift+D)\"}";
                                    }
                                }
                                else if (cmd == "inputvol")
                                {
                                    int lvl;
                                    if (!int.TryParse(GetQueryParam(query, "level"), out lvl))
                                    {
                                        resp = "{\"ok\":false,\"error\":\"Nivel inválido\"}";
                                    }
                                    else
                                    {
                                        bool ok = DiscordRpcManager.SetInputVolume(lvl);
                                        if (!ok)
                                        {
                                            resp = "{\"ok\":false,\"error\":\"Discord no conectado\"}";
                                        }
                                        else
                                        {
                                            resp = "{\"ok\":true,\"inputVolume\":" + DiscordRpcManager.CurrentInputVolume + "}";
                                        }
                                    }
                                }
                                else if (cmd == "outputvol")
                                {
                                    int lvl;
                                    if (!int.TryParse(GetQueryParam(query, "level"), out lvl))
                                    {
                                        resp = "{\"ok\":false,\"error\":\"Nivel inválido\"}";
                                    }
                                    else
                                    {
                                        bool ok = DiscordRpcManager.SetOutputVolume(lvl);
                                        if (!ok)
                                        {
                                            resp = "{\"ok\":false,\"error\":\"Discord no conectado\"}";
                                        }
                                        else
                                        {
                                            resp = "{\"ok\":true,\"outputVolume\":" + DiscordRpcManager.CurrentOutputVolume + "}";
                                        }
                                    }
                                }
                                else if (cmd == "noise")
                                {
                                    bool ok = DiscordRpcManager.ToggleNoiseSuppression();
                                    if (!ok)
                                    {
                                        resp = "{\"ok\":false,\"error\":\"Discord no conectado\"}";
                                    }
                                    else
                                    {
                                        bool enabled = DiscordRpcManager.CurrentNoiseSuppression;
                                        resp = "{\"ok\":true,\"noiseSuppression\":" + (enabled ? "true" : "false") + ",\"message\":\"" + (enabled ? "Supresión de ruido activada" : "Supresión de ruido desactivada") + "\"}";
                                    }
                                }
                                else if (cmd == "uservoice")
                                {
                                    string uid = GetQueryParam(query, "uid").Trim();
                                    if (string.IsNullOrEmpty(uid))
                                    {
                                        resp = "{\"ok\":false,\"error\":\"UID requerido\"}";
                                    }
                                    else
                                    {
                                        int uvol = 100;
                                        string volStr = GetQueryParam(query, "volume");
                                        if (!string.IsNullOrEmpty(volStr)) int.TryParse(volStr, out uvol);
                                        if (uvol < 0) uvol = 0;
                                        if (uvol > 200) uvol = 200;
                                        string muteStr = GetQueryParam(query, "mute").Trim().ToLowerInvariant();
                                        bool umute = (muteStr == "1" || muteStr == "true");
                                        bool ok = DiscordRpcManager.SetUserVoice(uid, uvol, umute);
                                        resp = "{\"ok\":" + (ok ? "true" : "false") + ",\"uid\":\"" + Esc(uid) + "\",\"volume\":" + uvol + ",\"localMute\":" + (umute ? "true" : "false") + "}";
                                    }
                                }
                                else if (cmd == "join")
                                {
                                    string cid = GetQueryParam(query, "cid").Trim();
                                    if (string.IsNullOrEmpty(cid)) cid = GetQueryParam(query, "uid").Trim();
                                    if (string.IsNullOrEmpty(cid))
                                    {
                                        resp = "{\"ok\":false,\"error\":\"ID de canal requerido\"}";
                                    }
                                    else
                                    {
                                        bool ok = DiscordRpcManager.JoinVoiceChannel(cid);
                                        resp = "{\"ok\":" + (ok ? "true" : "false") + ",\"cid\":\"" + Esc(cid) + "\",\"message\":\"" + (ok ? "Conectando al canal..." : "Discord no conectado") + "\"}";
                                    }
                                }
                                else
                                {
                                    resp = "{\"ok\":false,\"error\":\"Comando desconocido\"}";
                                }
                                InvalidateStatsCache();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/demo/toggle")
                            {
                                string st = GetQueryParam(query, "state").Trim().ToLowerInvariant();
                                bool enable = (st == "1" || st == "true");
                                DemoSimulator.SetEnabled(enable);
                                AppConfig.Save(BaseDir);
                                InvalidateStatsCache();
                                string resp = "{\"ok\":true,\"enabled\":" + (DemoSimulator.Enabled ? "true" : "false") + "}";
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/demo/event")
                            {
                                string evType = GetQueryParam(query, "type").Trim().ToLowerInvariant();
                                string resp = DemoSimulator.TriggerEvent(evType);
                                InvalidateStatsCache();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/prefs/backup" && method == "POST")
                            {
                                string resp = PrefsBackupManager.SaveBackupJson(reqBody);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/sessions" && method == "POST")
                            {
                                string resp = GameSessionsManager.AddSessionJson(reqBody);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/sessions/clear")
                            {
                                string resp = GameSessionsManager.ClearSessions();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/sessions/delete")
                            {
                                long endedAt = 0;
                                long.TryParse(GetQueryParam(query, "endedAt"), NumberStyles.Integer, CultureInfo.InvariantCulture, out endedAt);
                                string game = GetQueryParam(query, "game");
                                string resp = GameSessionsManager.DeleteSession(endedAt, game);
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/temps/sample")
                            {
                                string resp = TempHistoryManager.TakeSampleNowJson();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else if (path == "/api/temps/clear")
                            {
                                string resp = TempHistoryManager.ClearHistoryJson();
                                SendResponse(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(resp), acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                        }
                        else if (path == "/" || path == "/index.html")
                        {
                            ServeFile(stream, Path.Combine(BaseDir, "index.html"), "text/html; charset=utf-8", acceptGzip, keepAlive, 0, allowedOrigin);
                        }
                        else if (path == "/manifest.json")
                        {
                            ServeFile(stream, Path.Combine(BaseDir, "manifest.json"), "application/manifest+json; charset=utf-8", acceptGzip, keepAlive, 86400, allowedOrigin);
                        }
                        else if (path == "/icon.svg")
                        {
                            ServeFile(stream, Path.Combine(BaseDir, "icon.svg"), "image/svg+xml", acceptGzip, keepAlive, 86400, allowedOrigin);
                        }
                        else if (path.StartsWith("/ui/"))
                        {
                            string fname = path.Substring("/ui/".Length);
                            if (Regex.IsMatch(fname, "^[a-zA-Z0-9._-]+\\.(css|js)$"))
                            {
                                string full = Path.Combine(Path.Combine(BaseDir, "ui"), fname);
                                string ctype = fname.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
                                    ? "text/css; charset=utf-8"
                                    : "application/javascript; charset=utf-8";
                                ServeFile(stream, full, ctype, acceptGzip, keepAlive, 0, allowedOrigin);
                            }
                            else
                            {
                                SendResponse(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found"), false, keepAlive, 0, allowedOrigin);
                            }
                        }
                        else
                        {
                            SendResponse(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found"), false, keepAlive, 0, allowedOrigin);
                        }

                    if (!keepAlive) break;
                }
            }
            catch { }
            finally
            {
                if (!handedOffToPip)
                {
                    try { if (stream != null) stream.Dispose(); } catch { }
                    try { client.Close(); } catch { }
                }
            }
        }

        private static void ServeFile(NetworkStream stream, string filePath, string contentType, bool allowGzip, bool keepAlive, int cacheSeconds, string allowedOrigin)
        {
            if (File.Exists(filePath))
            {
                byte[] data = File.ReadAllBytes(filePath);
                SendResponse(stream, "200 OK", contentType, data, allowGzip, keepAlive, cacheSeconds, allowedOrigin);
            }
            else
            {
                SendResponse(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("File not found: " + Path.GetFileName(filePath)), false, keepAlive, 0, allowedOrigin);
            }
        }

        private static void SendResponse(NetworkStream stream, string status, string contentType, byte[] body, bool allowGzip, bool keepAlive, int cacheSeconds, string allowedOrigin)
        {
            byte[] outBody = body;
            bool useGzip = false;
            if (allowGzip && body.Length >= 1024 && (
                contentType.StartsWith("application/json") ||
                contentType.StartsWith("text/") ||
                contentType.StartsWith("application/javascript") ||
                contentType.StartsWith("application/manifest+json") ||
                contentType.StartsWith("image/svg+xml")))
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

            WriteHttpResponse(stream, status, contentType, outBody, useGzip, keepAlive, cacheSeconds, allowedOrigin);
        }

        private static void WriteHttpResponse(NetworkStream stream, string status, string contentType, byte[] outBody, bool useGzip, bool keepAlive, int cacheSeconds, string allowedOrigin)
        {

            string cacheHdr = cacheSeconds > 0
                ? ("public, max-age=" + cacheSeconds)
                : "no-cache, no-store, must-revalidate";
            string connHdr = keepAlive
                ? "Connection: keep-alive\r\nKeep-Alive: timeout=15, max=100\r\n"
                : "Connection: close\r\n";
            string gzHdr = useGzip ? "Content-Encoding: gzip\r\n" : "";
            string varyHdr = useGzip ? "Vary: Accept-Encoding, Origin\r\n" : "Vary: Origin\r\n";
            string corsHdr = !string.IsNullOrEmpty(allowedOrigin)
                ? ("Access-Control-Allow-Origin: " + allowedOrigin + "\r\n" +
                   "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                   "Access-Control-Allow-Headers: Content-Type, X-PCMonitor-Token\r\n")
                : "";

            string headers =
                "HTTP/1.1 " + status + "\r\n" +
                "Content-Type: " + contentType + "\r\n" +
                gzHdr +
                varyHdr +
                "Content-Length: " + outBody.Length + "\r\n" +
                "Cache-Control: " + cacheHdr + "\r\n" +
                corsHdr +
                "Cross-Origin-Resource-Policy: cross-origin\r\n" +
                connHdr + "\r\n";
            byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
            stream.Write(headerBytes, 0, headerBytes.Length);
            if (outBody.Length > 0) stream.Write(outBody, 0, outBody.Length);
            stream.Flush();
        }

        private static string Fmt(double v, int dec)
        {
            if (v < 0 || double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("F" + dec, CultureInfo.InvariantCulture);
        }

        public static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
