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

        private static void ReleaseCom(object obj)
        {
            if (obj != null)
            {
                try { Marshal.ReleaseComObject(obj); } catch { }
            }
        }

        private static IAudioEndpointVolume GetEndpointVolume(int dataFlow, out IMMDeviceEnumerator enumerator, out IMMDevice device)
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            device = null;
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
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null;
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(eRender, out en, out dev);
                float scalar;
                vol.GetMasterVolumeLevelScalar(out scalar);
                vol.GetMute(out muted);
                pct = (int)Math.Round(scalar * 100.0f);
                return true;
            }
            catch { return false; }
            finally
            {
                ReleaseCom(vol);
                ReleaseCom(dev);
                ReleaseCom(en);
            }
        }

        public static void SetMasterVolume(int pct)
        {
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null;
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(eRender, out en, out dev);
                Guid ctx = Guid.Empty;
                vol.SetMute(false, ref ctx);
                vol.SetMasterVolumeLevelScalar(pct / 100.0f, ref ctx);
            }
            catch { }
            finally
            {
                ReleaseCom(vol);
                ReleaseCom(dev);
                ReleaseCom(en);
            }
        }

        public static bool ToggleMasterMute()
        {
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null;
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(eRender, out en, out dev);
                bool muted;
                vol.GetMute(out muted);
                Guid ctx = Guid.Empty;
                vol.SetMute(!muted, ref ctx);
                return !muted;
            }
            catch { return false; }
            finally
            {
                ReleaseCom(vol);
                ReleaseCom(dev);
                ReleaseCom(en);
            }
        }

        public static bool GetMicMute(out bool muted)
        {
            muted = false;
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null;
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(eCapture, out en, out dev);
                vol.GetMute(out muted);
                return true;
            }
            catch { return false; }
            finally
            {
                ReleaseCom(vol);
                ReleaseCom(dev);
                ReleaseCom(en);
            }
        }

        public static bool ToggleMicMute()
        {
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null;
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(eCapture, out en, out dev);
                bool muted;
                vol.GetMute(out muted);
                Guid ctx = Guid.Empty;
                vol.SetMute(!muted, ref ctx);
                return !muted;
            }
            catch { return false; }
            finally
            {
                ReleaseCom(vol);
                ReleaseCom(dev);
                ReleaseCom(en);
            }
        }

        private static string GetDeviceFriendlyName(IMMDevice dev)
        {
            IPropertyStore store = null;
            try
            {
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
            finally
            {
                ReleaseCom(store);
            }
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
}
