using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.IO.MemoryMappedFiles;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PCMonitor
{
    static partial class Program
    {
        private static Process NvProc;
        private static readonly object NvProcLock = new object();

        // Cached telemetry
        private static readonly object StatsLock = new object();

        public sealed class NicAddressInfo
        {
            public readonly string Ip;
            public readonly string NicName;
            public readonly bool IsUsb;

            public NicAddressInfo(string ip, string nicName, bool isUsb)
            {
                Ip = ip;
                NicName = nicName;
                IsUsb = isUsb;
            }
        }

        public sealed class NicSnapshot
        {
            public readonly DateTime CapturedUtc;
            public readonly long TotalRx;
            public readonly long TotalTx;
            public readonly bool HasRxTx;
            public readonly bool HasRndisTether;
            public readonly NicAddressInfo[] LocalAddresses;

            public NicSnapshot(DateTime capturedUtc, long totalRx, long totalTx, bool hasRxTx, bool hasRndisTether, NicAddressInfo[] localAddresses)
            {
                CapturedUtc = capturedUtc;
                TotalRx = totalRx;
                TotalTx = totalTx;
                HasRxTx = hasRxTx;
                HasRndisTether = hasRndisTether;
                LocalAddresses = localAddresses ?? new NicAddressInfo[0];
            }
        }

        private static readonly object NicCacheLock = new object();
        private static NicSnapshot CachedNicSnapshot = null;
        private const double NicCacheTtlMs = 1100.0;

        public static NicSnapshot GetNicSnapshot(bool forceRefresh)
        {
            lock (NicCacheLock)
            {
                DateTime now = DateTime.UtcNow;
                if (!forceRefresh && CachedNicSnapshot != null && (now - CachedNicSnapshot.CapturedUtc).TotalMilliseconds < NicCacheTtlMs)
                {
                    return CachedNicSnapshot;
                }

                long totalRx = 0;
                long totalTx = 0;
                bool hasRxTx = false;
                bool hasRndis = false;
                List<NicAddressInfo> addrs = new List<NicAddressInfo>();

                try
                {
                    NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                    hasRxTx = true;
                    for (int i = 0; i < nics.Length; i++)
                    {
                        NetworkInterface ni = nics[i];
                        if (ni.OperationalStatus != OperationalStatus.Up) continue;

                        string desc = ((ni.Description ?? "") + " " + (ni.Name ?? "")).ToLowerInvariant();
                        if (!hasRndis && (desc.Contains("rndis") || desc.Contains("remote ndis")))
                        {
                            hasRndis = true;
                        }

                        NetworkInterfaceType niType = ni.NetworkInterfaceType;
                        if (niType != NetworkInterfaceType.Loopback)
                        {
                            if (!desc.Contains("virtual") && !desc.Contains("vmware") && !desc.Contains("vbox") && !desc.Contains("wsl"))
                            {
                                try
                                {
                                    IPInterfaceProperties props = ni.GetIPProperties();
                                    bool isUsb = desc.Contains("rndis") || desc.Contains("usb") || desc.Contains("remote ndis") || desc.Contains("apple") || desc.Contains("android");
                                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                                    {
                                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                                        {
                                            string ip = addr.Address.ToString();
                                            if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;
                                            addrs.Add(new NicAddressInfo(ip, ni.Name, isUsb));
                                        }
                                    }
                                }
                                catch { }
                            }

                            if (niType != NetworkInterfaceType.Tunnel)
                            {
                                try
                                {
                                    IPv4InterfaceStatistics st = ni.GetIPv4Statistics();
                                    totalRx += st.BytesReceived;
                                    totalTx += st.BytesSent;
                                }
                                catch { }
                            }
                        }
                    }
                }
                catch { }

                CachedNicSnapshot = new NicSnapshot(now, totalRx, totalTx, hasRxTx, hasRndis, addrs.ToArray());
                return CachedNicSnapshot;
            }
        }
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
        private static bool AppSettings = false;
        private static bool AppXbox = false;
        private static bool AppEpic = false;
        private static bool AppEa = false;
        private static bool AppUbisoft = false;
        private static bool AppPhoneUsbTether = false;
        private static bool AppBluetooth = false;

        public static void SetBluetoothState(bool on)
        {
            bool changed = false;
            lock (StatsLock)
            {
                if (AppBluetooth != on)
                {
                    AppBluetooth = on;
                    changed = true;
                }
            }
            if (changed) InvalidateStatsCache();
        }
        private static HashSet<string> ActiveCustomAppIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static List<GameLauncherManager.RunningGameInfo> ActiveRunningGames = new List<GameLauncherManager.RunningGameInfo>();
        private static volatile bool HasActiveRtssGame = false;

        private static readonly HashSet<string> RtssIgnoredApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "dwm", "explorer", "TabTip", "msedgewebview2", "SearchHost",
            "ShellExperienceHost", "StartMenuExperienceHost", "LockApp",
            "TextInputHost", "Discord", "steamwebhelper", "XboxPcTray",
            "NVIDIA Overlay"
        };

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private static long ProcessSnapshotCount = 0;

        // Stremio automatic audio switching + fullscreen tracking
        private static readonly object StremioAudioLock = new object();
        private static string PrevAudioBeforeStremio = "";
        private static bool StremioAudioSwitched = false;
        private static DateTime StremioLaunchUtc = DateTime.MinValue;
        private static bool LastStremioOpen = false;

        // SWGoH close -> automatically send EA App (EADesktop) popup window to system tray
        private static readonly object SwgohEaLock = new object();
        private static bool LastSwgohOpen = false;
        private static DateTime SwgohLaunchUtc = DateTime.MinValue;
        private static DateTime LastEaHideTriggerUtc = DateTime.MinValue;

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

        private const int DWMWA_CLOAKED = 14;

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        private static bool IsWindowCloaked(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return false;
            try
            {
                int cloaked = 0;
                int hr = DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, sizeof(int));
                return hr == 0 && cloaked != 0;
            }
            catch { return false; }
        }

        private static void StopNvidiaProcess()
        {
            lock (NvProcLock)
            {
                if (NvProc != null)
                {
                    try { if (!NvProc.HasExited) NvProc.Kill(); } catch { }
                }
            }
        }

        public static bool IsNvidiaProcessRunning()
        {
            lock (NvProcLock)
            {
                if (NvProc == null) return false;
                try { return !NvProc.HasExited; } catch { return false; }
            }
        }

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
            if (!AppConfig.SwgohHideEaApp) return;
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
                    for (int i = 0; i < 60; i++)
                    {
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
                                Thread.Sleep(450);
                                continue;
                            }
                        }
                        else if (sentClose)
                        {
                            cleanChecksAfterClose++;
                            if (cleanChecksAfterClose >= 5) return;
                        }
                        Thread.Sleep(200);
                    }
                }
                catch { }
            });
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
                bool active = IsClientActive();
                if (!active)
                {
                    WaitIdleOrWake(4000);
                    continue;
                }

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

                    if ((DateTime.UtcNow - lastDiskSpaceUtc).TotalSeconds >= 10)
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

                    if ((DateTime.UtcNow - lastNetUtc).TotalMilliseconds >= 1200)
                    {
                        NicSnapshot snap = GetNicSnapshot(false);
                        DateTime nowNet = snap.CapturedUtc;
                        if (snap.HasRxTx && nowNet != lastNetUtc)
                        {
                            long totalRx = snap.TotalRx;
                            long totalTx = snap.TotalTx;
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
                            lastNetUtc = nowNet;
                        }
                        else if (lastNetUtc == DateTime.MinValue)
                        {
                            lastNetUtc = DateTime.UtcNow;
                        }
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

                Thread.Sleep(650);
            }

            try { if (cpuCounter != null) cpuCounter.Dispose(); } catch { }
            try { if (diskCCounter != null) diskCCounter.Dispose(); } catch { }
            try { if (diskECounter != null) diskECounter.Dispose(); } catch { }
        }

        private static void MediaAndAudioLoop()
        {
            MediaManager.Init();
            int tick = 0;
            while (Running)
            {
                bool active = IsClientActive();
                if (!active)
                {
                    bool watchClose;
                    lock (StremioAudioLock) { watchClose = LastStremioOpen && AppConfig.StremioAutoAudio; }
                    if (!watchClose)
                    {
                        lock (SwgohEaLock) { watchClose = LastSwgohOpen && AppConfig.SwgohHideEaApp; }
                    }
                    if (watchClose)
                    {
                        try { RefreshAppStates(); } catch { }
                    }
                    WaitIdleOrWake(3000);
                    continue;
                }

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
                    // Adaptive refresh: every 2s on Page 1 (Deck), every 5s otherwise, or immediately on action
                    int appInterval = (LastClientPage == 1) ? 2 : 5;
                    if (ForceAppRefresh || (tick % appInterval == 0))
                    {
                        ForceAppRefresh = false;
                        RefreshAppStates();
                    }
                    tick++;
                }
                catch { }

                Thread.Sleep(1000);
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
                if (!IsWindowVisible(hWnd) || IsWindowCloaked(hWnd)) return true;
                if (requireNotMinimized && IsIconic(hWnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (!pids.Contains(pid)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                StringBuilder sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (!string.IsNullOrEmpty(titleContains) && title.IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) < 0) return true;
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

        // Single process snapshot + single EnumWindows pass (~90% less CPU than 8x GetProcessesByName + 4x EnumWindows)
        private static void RefreshAppStates()
        {
            HashSet<uint> steamPids = new HashSet<uint>();
            HashSet<uint> discordPids = new HashSet<uint>();
            HashSet<uint> chromePids = new HashSet<uint>();
            HashSet<uint> xboxPids = new HashSet<uint>();
            HashSet<uint> epicPids = new HashSet<uint>();
            HashSet<uint> eaPids = new HashSet<uint>();
            HashSet<uint> ubiPids = new HashSet<uint>();
            HashSet<uint> settingsPids = new HashSet<uint>();
            Dictionary<string, List<string>> customProcToIds = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<uint, List<string>> customPidToIds = new Dictionary<uint, List<string>>();
            Dictionary<uint, string> gameCandidateProcs = new Dictionary<uint, string>();
            List<AppConfig.CustomButtonConfig> btnSnap = AppConfig.GetCustomButtonsSnapshot();
            for (int b = 0; b < btnSnap.Count; b++)
            {
                AppConfig.CustomButtonConfig cb = btnSnap[b];
                if (cb == null || !cb.Enabled) continue;
                if (!string.Equals(cb.Kind, "app", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.IsNullOrEmpty(cb.Target) || string.IsNullOrEmpty(cb.Id)) continue;
                try
                {
                    string pn = Path.GetFileNameWithoutExtension(cb.Target.Trim());
                    if (string.IsNullOrEmpty(pn)) continue;
                    List<string> ids;
                    if (!customProcToIds.TryGetValue(pn, out ids))
                    {
                        ids = new List<string>();
                        customProcToIds[pn] = ids;
                    }
                    ids.Add(cb.Id);
                }
                catch { }
            }
            bool swgohOpen = false;
            bool stremioOpen = false;
            bool taskOpen = false;

            try
            {
                Process[] all = Process.GetProcesses();
                Interlocked.Increment(ref ProcessSnapshotCount);
                for (int i = 0; i < all.Length; i++)
                {
                    Process p = all[i];
                    try
                    {
                        string name = p.ProcessName;
                        uint pid = (uint)p.Id;
                        if (string.Equals(name, "steam", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(name, "steamwebhelper", StringComparison.OrdinalIgnoreCase))
                        {
                            steamPids.Add(pid);
                        }
                        else if (string.Equals(name, "Discord", StringComparison.OrdinalIgnoreCase))
                        {
                            discordPids.Add(pid);
                        }
                        else if (string.Equals(name, "chrome", StringComparison.OrdinalIgnoreCase))
                        {
                            chromePids.Add(pid);
                        }
                        else if (string.Equals(name, "XboxPcApp", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(name, "XboxPcAppFT", StringComparison.OrdinalIgnoreCase))
                        {
                            xboxPids.Add(pid);
                        }
                        else if (string.Equals(name, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase))
                        {
                            epicPids.Add(pid);
                        }
                        else if (string.Equals(name, "EADesktop", StringComparison.OrdinalIgnoreCase))
                        {
                            eaPids.Add(pid);
                        }
                        else if (string.Equals(name, "upc", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(name, "UbisoftConnect", StringComparison.OrdinalIgnoreCase))
                        {
                            ubiPids.Add(pid);
                        }
                        else if (string.Equals(name, "SystemSettings", StringComparison.OrdinalIgnoreCase))
                        {
                            settingsPids.Add(pid);
                        }
                        else if (string.Equals(name, "SWGoH", StringComparison.OrdinalIgnoreCase))
                        {
                            swgohOpen = true;
                        }
                        else if (string.Equals(name, "stremio", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(name, "stremio-shell", StringComparison.OrdinalIgnoreCase))
                        {
                            stremioOpen = true;
                        }
                        else if (string.Equals(name, "Taskmgr", StringComparison.OrdinalIgnoreCase))
                        {
                            taskOpen = true;
                        }
                        if (pid > 4) gameCandidateProcs[pid] = name;
                        if (customProcToIds.Count > 0)
                        {
                            List<string> cIds;
                            if (customProcToIds.TryGetValue(name, out cIds))
                            {
                                customPidToIds[pid] = cIds;
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
            catch { }

            bool steamOpen = false;
            bool discordOpen = false;
            bool ytOpen = false;
            bool settingsOpen = false;
            bool xboxOpen = false;
            bool epicOpen = false;
            bool eaOpen = false;
            bool ubiOpen = false;
            HashSet<string> activeCustom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            StringBuilder winClassSb = new StringBuilder(64);
            StringBuilder winTitleSb = new StringBuilder(256);

            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd) || IsWindowCloaked(hWnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);

                if (customPidToIds.Count > 0)
                {
                    List<string> cIds;
                    if (customPidToIds.TryGetValue(pid, out cIds) && GetWindowTextLength(hWnd) > 0)
                    {
                        for (int ci = 0; ci < cIds.Count; ci++) activeCustom.Add(cIds[ci]);
                    }
                }

                if (!steamOpen && steamPids.Contains(pid) && !IsIconic(hWnd))
                {
                    if (GetWindowTextLength(hWnd) > 0)
                    {
                        RECT r;
                        if (GetWindowRect(hWnd, out r) && (r.Right - r.Left) >= 200 && (r.Bottom - r.Top) >= 200)
                        {
                            steamOpen = true;
                        }
                    }
                }
                else if (!discordOpen && discordPids.Contains(pid) && !IsIconic(hWnd))
                {
                    if (GetWindowTextLength(hWnd) > 0)
                    {
                        discordOpen = true;
                    }
                }
                else if (!ytOpen && chromePids.Contains(pid))
                {
                    int len = GetWindowTextLength(hWnd);
                    if (len > 0)
                    {
                        winTitleSb.Clear();
                        if (winTitleSb.Capacity < len + 1) winTitleSb.EnsureCapacity(len + 1);
                        GetWindowText(hWnd, winTitleSb, winTitleSb.Capacity);
                        if (winTitleSb.ToString().IndexOf("YouTube Music", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ytOpen = true;
                        }
                    }
                }
                else if (!xboxOpen && xboxPids.Contains(pid))
                {
                    if (GetWindowTextLength(hWnd) > 0) xboxOpen = true;
                }
                else if (!epicOpen && epicPids.Contains(pid))
                {
                    if (GetWindowTextLength(hWnd) > 0) epicOpen = true;
                }
                else if (!eaOpen && eaPids.Contains(pid))
                {
                    if (GetWindowTextLength(hWnd) > 0) eaOpen = true;
                }
                else if (!ubiOpen && ubiPids.Contains(pid))
                {
                    if (GetWindowTextLength(hWnd) > 0) ubiOpen = true;
                }
                else if (!settingsOpen && settingsPids.Contains(pid) && !IsIconic(hWnd))
                {
                    if (GetWindowTextLength(hWnd) > 0)
                    {
                        RECT sr;
                        if (GetWindowRect(hWnd, out sr) && (sr.Right - sr.Left) >= 200 && (sr.Bottom - sr.Top) >= 200)
                        {
                            settingsOpen = true;
                        }
                    }
                }
                else if ((!settingsOpen && settingsPids.Count > 0) || !xboxOpen)
                {
                    winClassSb.Clear();
                    if (GetClassName(hWnd, winClassSb, winClassSb.Capacity) > 0 &&
                        string.Equals(winClassSb.ToString(), "ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase))
                    {
                        int len = GetWindowTextLength(hWnd);
                        if (len > 0)
                        {
                            winTitleSb.Clear();
                            if (winTitleSb.Capacity < len + 1) winTitleSb.EnsureCapacity(len + 1);
                            GetWindowText(hWnd, winTitleSb, winTitleSb.Capacity);
                            string title = winTitleSb.ToString().Trim();
                            if (!settingsOpen && settingsPids.Count > 0 && !IsIconic(hWnd) &&
                                (string.Equals(title, "Configuración", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(title, "Settings", StringComparison.OrdinalIgnoreCase)))
                            {
                                RECT sr;
                                if (GetWindowRect(hWnd, out sr) && (sr.Right - sr.Left) >= 200 && (sr.Bottom - sr.Top) >= 200)
                                {
                                    settingsOpen = true;
                                }
                            }
                            else if (!xboxOpen && title.IndexOf("Xbox", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                xboxOpen = true;
                            }
                        }
                    }
                }

                return true;
            }, IntPtr.Zero);

            bool phoneUsbTetherOn = UsbPhoneWatcher.IsUsbTetheringActiveOnWindows();
            bool bluetoothOn = BluetoothManager.GetCachedRadioOn(false);
            List<GameLauncherManager.RunningGameInfo> runningGames = GameLauncherManager.DetectRunningGames(gameCandidateProcs);
            lock (StatsLock)
            {
                AppSteam = steamOpen;
                AppDiscord = discordOpen;
                AppSwgoh = swgohOpen;
                AppStremio = stremioOpen;
                AppYtMusic = ytOpen;
                AppTaskMgr = taskOpen;
                AppSettings = settingsOpen;
                AppXbox = xboxOpen;
                AppEpic = epicOpen;
                AppEa = eaOpen;
                AppUbisoft = ubiOpen;
                AppPhoneUsbTether = phoneUsbTetherOn;
                AppBluetooth = bluetoothOn;
                ActiveCustomAppIds = activeCustom;
                ActiveRunningGames = runningGames;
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
            if (stremioClosed && AppConfig.StremioAutoAudio) RestoreStremioAudioIfNeeded();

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
            if (swgohClosed && AppConfig.SwgohHideEaApp) HideEaDesktopAfterSwgohCloseAsync();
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
                for (int i = 0; i < 200; i++)
                {
                    try
                    {
                        List<IntPtr> wins = finder();
                        if (wins != null && wins.Count > 0)
                        {
                            PlaceWindowOnScreen(wins[0], useSecondary, maximize);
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

        // On-demand nvidia-smi loop: only runs while a client is actively polling (0 process / 0 CPU when idle or on page >= 2 with no game)
        private static void NvidiaStreamLoop()
        {
            DateTime page2IdleSinceUtc = DateTime.MinValue;
            while (Running)
            {
                if (!IsClientActive())
                {
                    page2IdleSinceUtc = DateTime.MinValue;
                    StopNvidiaProcess();
                    WaitIdleOrWake(3000);
                    continue;
                }

                if (LastClientPage >= 2 && !HasActiveRtssGame)
                {
                    if (page2IdleSinceUtc == DateTime.MinValue) page2IdleSinceUtc = DateTime.UtcNow;
                    if ((DateTime.UtcNow - page2IdleSinceUtc).TotalSeconds >= 6.0)
                    {
                        StopNvidiaProcess();
                        Thread.Sleep(800);
                        continue;
                    }
                }
                else
                {
                    page2IdleSinceUtc = DateTime.MinValue;
                }

                Process p = null;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "nvidia-smi";
                    psi.Arguments = "--query-gpu=name,temperature.gpu,utilization.gpu,memory.used,memory.total,clocks.current.graphics,fan.speed,power.draw --format=csv,noheader,nounits -lms 1000";
                    psi.UseShellExecute = false;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = false;
                    psi.CreateNoWindow = true;

                    p = Process.Start(psi);
                    lock (NvProcLock) { NvProc = p; }
                    if (!Running) break;

                    while (Running && IsClientActive())
                    {
                        bool exited;
                        try { exited = p.HasExited; } catch { break; }
                        if (exited) break;

                        if (LastClientPage >= 2 && !HasActiveRtssGame)
                        {
                            if (page2IdleSinceUtc == DateTime.MinValue) page2IdleSinceUtc = DateTime.UtcNow;
                            if ((DateTime.UtcNow - page2IdleSinceUtc).TotalSeconds >= 6.0) break;
                        }
                        else
                        {
                            page2IdleSinceUtc = DateTime.MinValue;
                        }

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
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("NvidiaStreamLoop", ex);
                }
                finally
                {
                    lock (NvProcLock)
                    {
                        if (NvProc == p) NvProc = null;
                    }
                    if (p != null)
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                        try { p.Dispose(); } catch { }
                    }
                }

                if (Running && IsClientActive()) Thread.Sleep(3000);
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
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (ManagementObject mo = obj)
                        {
                            object cfg = mo["ConfiguredClockSpeed"];
                            if (cfg != null)
                            {
                                int v;
                                if (int.TryParse(cfg.ToString(), out v) && v > 0) return v;
                            }
                            object spd = mo["Speed"];
                            if (spd != null)
                            {
                                int v;
                                if (int.TryParse(spd.ToString(), out v) && v > 0) return v;
                            }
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
                        if (pos < 0 || pos + entrySize > acc.Capacity) break;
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
                    uint fgPid = 0;
                    IntPtr fg = GetForegroundWindow();
                    if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);

                    byte[] nameBuf = new byte[260];
                    uint bestTime = 0;
                    bool bestIsFg = false;

                    for (uint i = 0; i < appArrSize; i++)
                    {
                        long pos = appArrOffset + (long)i * appEntrySize;
                        if (pos < 0 || pos + appEntrySize > acc.Capacity) break;
                        uint pid = acc.ReadUInt32(pos);
                        if (pid == 0) continue;

                        uint t0 = acc.ReadUInt32(pos + 268);
                        uint t1 = acc.ReadUInt32(pos + 272);
                        if (t1 == 0) continue;
                        uint age = unchecked(nowTick - t1);
                        if (age > 2500) continue;

                        uint frames = acc.ReadUInt32(pos + 276);
                        uint ftUs = acc.ReadUInt32(pos + 280);
                        uint span = unchecked(t1 - t0);

                        double curFps = -1;
                        if (span > 0 && span <= 15000 && frames > 0)
                        {
                            curFps = (frames * 1000.0) / span;
                        }
                        if ((curFps <= 0 || curFps > 2000) && ftUs > 0)
                        {
                            curFps = 1000000.0 / ftUs;
                        }
                        if (curFps <= 0 || curFps > 2000) continue;

                        acc.ReadArray(pos + 4, nameBuf, 0, 260);
                        string exePath = ReadAnsiString(nameBuf, 0, 260);
                        string candidateApp = Path.GetFileNameWithoutExtension(exePath);
                        if (!string.IsNullOrEmpty(candidateApp) && RtssIgnoredApps.Contains(candidateApp)) continue;

                        bool isFg = (fgPid != 0 && pid == fgPid);
                        if ((isFg && !bestIsFg) || (isFg == bestIsFg && (bestTime == 0 || unchecked((int)(t1 - bestTime)) > 0)))
                        {
                            bestTime = t1;
                            bestIsFg = isFg;
                            fps = curFps;
                            frametime = (ftUs > 0 && ftUs < 10000000) ? (ftUs / 1000.0) : (1000.0 / curFps);
                            appName = candidateApp;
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

        public static void ReadCurrentThermalSnapshot(out double cpuTemp, out double cpuUsage, out double gpuTemp, out double gpuUsage)
        {
            cpuTemp = -1;
            cpuUsage = -1;
            gpuTemp = -1;
            gpuUsage = -1;

            Dictionary<string, double> ab = new Dictionary<string, double>();
            ReadAfterburner(ab);
            if (ab.Count > 0)
            {
                cpuTemp = GetAb(ab, "cpu temperature", "cpu package temperature");
                cpuUsage = GetAb(ab, "cpu usage");
                gpuTemp = GetAb(ab, "gpu temperature", "gpu1 temperature");
                gpuUsage = GetAb(ab, "gpu usage", "gpu1 usage");
            }

            if (gpuTemp < 0 || gpuUsage < 0)
            {
                bool gotCached = false;
                if (IsNvidiaProcessRunning())
                {
                    lock (StatsLock)
                    {
                        if (NvAvailable)
                        {
                            if (gpuTemp < 0 && NvGpuTemp >= 0) gpuTemp = NvGpuTemp;
                            if (gpuUsage < 0 && NvGpuUsage >= 0) gpuUsage = NvGpuUsage;
                            gotCached = (gpuTemp >= 0 && gpuUsage >= 0);
                        }
                    }
                }
                if (!gotCached)
                {
                    Process p = null;
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = "nvidia-smi";
                        psi.Arguments = "--query-gpu=temperature.gpu,utilization.gpu --format=csv,noheader,nounits";
                        psi.UseShellExecute = false;
                        psi.RedirectStandardOutput = true;
                        psi.RedirectStandardError = false;
                        psi.CreateNoWindow = true;
                        p = Process.Start(psi);
                        if (p != null)
                        {
                            string line = null;
                            object lineLock = new object();
                            p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                            {
                                if (e.Data != null)
                                {
                                    lock (lineLock)
                                    {
                                        if (line == null) line = e.Data;
                                    }
                                }
                            };
                            p.BeginOutputReadLine();
                            bool exited = p.WaitForExit(3000);
                            if (!exited)
                            {
                                try { p.Kill(); } catch { }
                            }
                            else
                            {
                                p.WaitForExit();
                            }
                            string capturedLine;
                            lock (lineLock) { capturedLine = line; }
                            if (exited && !string.IsNullOrEmpty(capturedLine))
                            {
                                string[] parts = capturedLine.Split(',');
                                if (parts.Length >= 2)
                                {
                                    double nt = ParseDouble(parts[0]);
                                    double nu = ParseDouble(parts[1]);
                                    if (gpuTemp < 0 && nt >= 0) gpuTemp = nt;
                                    if (gpuUsage < 0 && nu >= 0) gpuUsage = nu;
                                }
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        if (p != null)
                        {
                            try { if (!p.HasExited) p.Kill(); } catch { }
                            try { p.Dispose(); } catch { }
                        }
                    }
                }
            }

            if (cpuUsage < 0 && IsClientActive())
            {
                lock (StatsLock)
                {
                    if (CpuUsageWin >= 0) cpuUsage = CpuUsageWin;
                }
            }
        }

        public static string GetStatusSummary()
        {
            Dictionary<string, double> ab = new Dictionary<string, double>();
            ReadAfterburner(ab);
            bool nv;
            lock (StatsLock) { nv = NvAvailable; }
            return "NVIDIA: " + (nv ? "OK" : "No") + "   |   Afterburner: " + (ab.Count > 0 ? "OK" : "No") + "   |   USB: " + UsbPhoneWatcher.GetStatusText();
        }

        public static byte[] GetStatsBytesCached(bool acceptGzip, out bool usedGzip)
        {
            DateTime now = DateTime.UtcNow;
            long genAtStart;
            lock (StatsCacheLock)
            {
                if (CachedStatsUtf8 != null && (now - CachedStatsUtc).TotalMilliseconds < 250.0)
                {
                    StatsCacheHits++;
                    usedGzip = (acceptGzip && CachedStatsGzipUsed && CachedStatsGzip != null);
                    return usedGzip ? CachedStatsGzip : CachedStatsUtf8;
                }
                StatsCacheMisses++;
                genAtStart = StatsCacheGen;
            }

            string fresh = BuildStatsJson();
            byte[] utf8 = Encoding.UTF8.GetBytes(fresh);
            byte[] gz = null;
            bool gzOk = false;
            if (utf8.Length >= 1024)
            {
                using (MemoryStream gzMs = new MemoryStream())
                {
                    using (GZipStream gzStream = new GZipStream(gzMs, CompressionMode.Compress, true))
                    {
                        gzStream.Write(utf8, 0, utf8.Length);
                    }
                    byte[] compressed = gzMs.ToArray();
                    if (compressed.Length < utf8.Length)
                    {
                        gz = compressed;
                        gzOk = true;
                    }
                }
            }

            lock (StatsCacheLock)
            {
                if (StatsCacheGen == genAtStart)
                {
                    CachedStatsJson = fresh;
                    CachedStatsUtf8 = utf8;
                    CachedStatsGzip = gz;
                    CachedStatsGzipUsed = gzOk;
                    CachedStatsUtc = DateTime.UtcNow;
                }
            }
            usedGzip = (acceptGzip && gzOk && gz != null);
            return usedGzip ? gz : utf8;
        }

        public static string BuildStatsJson()
        {
            if (DemoSimulator.Enabled)
            {
                return DemoSimulator.BuildStatsJson(Interlocked.Read(ref CachedUiVersion), CurrentTheme, AppConfig.BuildClientConfigJson());
            }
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
            bool aSettings, aXbox, aEpic, aEa, aUbisoft, aPhoneUsbTether, aBluetooth;
            List<string> aCustomIds;
            List<GameLauncherManager.RunningGameInfo> aRunningGames;
            int mVol;

            LastActiveApp = activeApp ?? "";
            HasActiveRtssGame = (rtssFps > 0);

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
                aSettings = AppSettings;
                aXbox = AppXbox;
                aEpic = AppEpic;
                aEa = AppEa;
                aUbisoft = AppUbisoft;
                aPhoneUsbTether = AppPhoneUsbTether;
                aBluetooth = AppBluetooth;
                aCustomIds = new List<string>(ActiveCustomAppIds);
                aRunningGames = new List<GameLauncherManager.RunningGameInfo>(ActiveRunningGames);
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

            long tsMs = UnixTime.NowMs();
            long uiVer = Interlocked.Read(ref CachedUiVersion);

            long navSeq;
            int navSteps;
            GetRemoteNavState(out navSeq, out navSteps);

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"timestamp\":").Append(tsMs).Append(",");
            sb.Append("\"uiVersion\":").Append(uiVer).Append(",");
            sb.Append("\"theme\":\"").Append(Esc(CurrentTheme)).Append("\",");
            sb.Append("\"demoMode\":false,");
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
            sb.Append("\"taskmgr\":").Append(aTaskMgr ? "true" : "false").Append(",");
            sb.Append("\"settings\":").Append(aSettings ? "true" : "false").Append(",");
            sb.Append("\"xbox\":").Append(aXbox ? "true" : "false").Append(",");
            sb.Append("\"epic\":").Append(aEpic ? "true" : "false").Append(",");
            sb.Append("\"ea\":").Append(aEa ? "true" : "false").Append(",");
            sb.Append("\"ubisoft\":").Append(aUbisoft ? "true" : "false").Append(",");
            sb.Append("\"phone_usbtether\":").Append(aPhoneUsbTether ? "true" : "false").Append(",");
            sb.Append("\"bluetooth\":").Append(aBluetooth ? "true" : "false").Append(",");
            sb.Append("\"custom\":{");
            for (int ci = 0; ci < aCustomIds.Count; ci++)
            {
                if (ci > 0) sb.Append(",");
                sb.Append("\"").Append(Esc(aCustomIds[ci])).Append("\":true");
            }
            sb.Append("}");
            sb.Append("},");

            sb.Append("\"runningGames\":[");
            for (int ri = 0; ri < aRunningGames.Count; ri++)
            {
                if (ri > 0) sb.Append(",");
                sb.Append("{\"id\":\"").Append(Esc(aRunningGames[ri].Id))
                  .Append("\",\"platform\":\"").Append(Esc(aRunningGames[ri].Platform)).Append("\"}");
            }
            sb.Append("],");

            sb.Append("\"discord\":").Append(DiscordRpcManager.BuildJson()).Append(",");

            sb.Append("\"prefs\":").Append(AppConfig.BuildClientConfigJson()).Append(",");

            sb.Append("\"media\":").Append(MediaManager.BuildJson());

            sb.Append("}");
            return sb.ToString();
        }
    }
}
