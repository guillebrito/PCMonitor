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
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint pcDevices);
            [PreserveSig] int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            [PreserveSig] int GetState(out uint pdwState);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pwszVal;
            [FieldOffset(16)] public IntPtr reserved2;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint cProps);
            [PreserveSig] int GetAt(uint iProp, out PROPERTYKEY pkey);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig] int GetChannelCount(out uint pnChannelCount);
            [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
            [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        private class PolicyConfigClientCom { }

        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(string pszDeviceName, IntPtr ppFormat);
            [PreserveSig] int GetDeviceFormat(string pszDeviceName, int bDefault, IntPtr ppFormat);
            [PreserveSig] int ResetDeviceFormat(string pszDeviceName);
            [PreserveSig] int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
            [PreserveSig] int GetProcessingPeriod(string pszDeviceName, int bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
            [PreserveSig] int SetProcessingPeriod(string pszDeviceName, IntPtr pmftPeriod);
            [PreserveSig] int GetShareMode(string pszDeviceName, IntPtr pMode);
            [PreserveSig] int SetShareMode(string pszDeviceName, IntPtr mode);
            [PreserveSig] int GetPropertyValue(string pszDeviceName, ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig] int SetPropertyValue(string pszDeviceName, ref PROPERTYKEY key, ref PROPVARIANT pv);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
            [PreserveSig] int SetEndpointVisibility(string pszDeviceName, int bVisible);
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
            if (enumerator.GetDefaultAudioEndpoint(dataFlow, eMultimedia, out device) < 0 || device == null)
            {
                return null;
            }
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object obj;
            if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out obj) < 0 || obj == null)
            {
                return null;
            }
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
                if (vol == null) return false;
                float scalar;
                if (vol.GetMasterVolumeLevelScalar(out scalar) < 0) return false;
                if (vol.GetMute(out muted) < 0) return false;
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
                if (vol == null) return;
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
                if (vol == null) return false;
                bool muted;
                if (vol.GetMute(out muted) < 0) return false;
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
                if (vol == null) return false;
                if (vol.GetMute(out muted) < 0) return false;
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
                if (vol == null) return false;
                bool muted;
                if (vol.GetMute(out muted) < 0) return false;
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
            PROPVARIANT pv = new PROPVARIANT();
            bool hasPv = false;
            try
            {
                if (dev == null) return "Dispositivo de audio";
                if (dev.OpenPropertyStore(0, out store) >= 0 && store != null)
                {
                    PROPERTYKEY pkey = new PROPERTYKEY();
                    pkey.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
                    pkey.pid = 14; // PKEY_Device_FriendlyName
                    if (store.GetValue(ref pkey, out pv) >= 0)
                    {
                        hasPv = true;
                        if (pv.vt == 31 && pv.pwszVal != IntPtr.Zero) // VT_LPWSTR
                        {
                            return Marshal.PtrToStringUni(pv.pwszVal);
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (hasPv)
                {
                    try { PropVariantClear(ref pv); } catch { }
                }
                ReleaseCom(store);
            }
            return "Dispositivo de audio";
        }

        public static string CyclePlaybackDevice()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice currentDev = null;
            IMMDeviceCollection col = null;
            IPolicyConfig policy = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                string currentId = "";
                try
                {
                    if (enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out currentDev) >= 0 && currentDev != null)
                    {
                        string tmpId;
                        if (currentDev.GetId(out tmpId) >= 0 && tmpId != null) currentId = tmpId;
                    }
                }
                catch { }
                finally
                {
                    ReleaseCom(currentDev);
                    currentDev = null;
                }

                if (enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col) < 0 || col == null)
                    return "Sin dispositivos";
                uint count;
                if (col.GetCount(out count) < 0 || count == 0)
                    return "Sin dispositivos";

                List<string> ids = new List<string>();
                List<string> names = new List<string>();
                int curIdx = -1;

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice d = null;
                    try
                    {
                        if (col.Item(i, out d) >= 0 && d != null)
                        {
                            string id;
                            if (d.GetId(out id) >= 0 && id != null)
                            {
                                string name = GetDeviceFriendlyName(d);
                                if (id == currentId) curIdx = ids.Count;
                                ids.Add(id);
                                names.Add(name);
                            }
                        }
                    }
                    finally
                    {
                        ReleaseCom(d);
                    }
                }

                if (ids.Count == 0) return "Sin dispositivos";

                int nextIdx = (curIdx + 1) % ids.Count;
                policy = (IPolicyConfig)new PolicyConfigClientCom();
                if (policy.SetDefaultEndpoint(ids[nextIdx], eConsole) < 0
                    || policy.SetDefaultEndpoint(ids[nextIdx], eMultimedia) < 0
                    || policy.SetDefaultEndpoint(ids[nextIdx], eCommunications) < 0)
                {
                    return "No se pudo cambiar";
                }

                string shortName = names[nextIdx];
                int paren = shortName.IndexOf('(');
                if (paren > 2) shortName = shortName.Substring(0, paren).Trim();
                return shortName;
            }
            catch
            {
                return "No se pudo cambiar";
            }
            finally
            {
                ReleaseCom(policy);
                ReleaseCom(col);
                ReleaseCom(currentDev);
                ReleaseCom(enumerator);
            }
        }

        public static string GetPlaybackDevicesJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[");
            IMMDeviceEnumerator enumerator = null;
            IMMDevice currentDev = null;
            IMMDeviceCollection col = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                string currentId = "";
                try
                {
                    if (enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out currentDev) >= 0 && currentDev != null)
                    {
                        string tmpId;
                        if (currentDev.GetId(out tmpId) >= 0 && tmpId != null) currentId = tmpId;
                    }
                }
                catch { }
                finally
                {
                    ReleaseCom(currentDev);
                    currentDev = null;
                }

                if (enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col) >= 0 && col != null)
                {
                    uint count;
                    if (col.GetCount(out count) >= 0)
                    {
                        int written = 0;
                        for (uint i = 0; i < count; i++)
                        {
                            IMMDevice d = null;
                            try
                            {
                                if (col.Item(i, out d) >= 0 && d != null)
                                {
                                    string id;
                                    if (d.GetId(out id) >= 0 && id != null)
                                    {
                                        string name = GetDeviceFriendlyName(d);
                                        if (written > 0) sb.Append(",");
                                        sb.Append("{\"id\":\"").Append(Program.Esc(id)).Append("\",");
                                        sb.Append("\"name\":\"").Append(Program.Esc(name)).Append("\",");
                                        sb.Append("\"isDefault\":").Append(id == currentId ? "true" : "false").Append("}");
                                        written++;
                                    }
                                }
                            }
                            finally
                            {
                                ReleaseCom(d);
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(col);
                ReleaseCom(currentDev);
                ReleaseCom(enumerator);
            }
            sb.Append("]");
            return sb.ToString();
        }

        public static string GetDefaultPlaybackDeviceId()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice currentDev = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out currentDev) < 0 || currentDev == null)
                    return "";
                string id;
                if (currentDev.GetId(out id) < 0) return "";
                return id ?? "";
            }
            catch { return ""; }
            finally
            {
                ReleaseCom(currentDev);
                ReleaseCom(enumerator);
            }
        }

        public static string FindPlaybackDeviceIdByName(string containsName)
        {
            if (string.IsNullOrEmpty(containsName)) return "";
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection col = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col) < 0 || col == null)
                    return "";
                uint count;
                if (col.GetCount(out count) < 0) return "";
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice d = null;
                    try
                    {
                        if (col.Item(i, out d) >= 0 && d != null)
                        {
                            string id;
                            if (d.GetId(out id) >= 0 && id != null)
                            {
                                string name = GetDeviceFriendlyName(d);
                                if (!string.IsNullOrEmpty(name) && name.IndexOf(containsName, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    return id;
                                }
                            }
                        }
                    }
                    finally
                    {
                        ReleaseCom(d);
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(col);
                ReleaseCom(enumerator);
            }
            return "";
        }

        public static string SelectPlaybackDevice(string targetId)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection col = null;
            IPolicyConfig policy = null;
            try
            {
                if (string.IsNullOrEmpty(targetId)) return "Inválido";
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                string matchedName = "Dispositivo cambiado";
                if (enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out col) >= 0 && col != null)
                {
                    uint count;
                    if (col.GetCount(out count) >= 0)
                    {
                        for (uint i = 0; i < count; i++)
                        {
                            IMMDevice d = null;
                            try
                            {
                                if (col.Item(i, out d) >= 0 && d != null)
                                {
                                    string id;
                                    if (d.GetId(out id) >= 0 && id == targetId)
                                    {
                                        matchedName = GetDeviceFriendlyName(d);
                                        break;
                                    }
                                }
                            }
                            finally
                            {
                                ReleaseCom(d);
                            }
                        }
                    }
                }

                policy = (IPolicyConfig)new PolicyConfigClientCom();
                if (policy.SetDefaultEndpoint(targetId, eConsole) < 0
                    || policy.SetDefaultEndpoint(targetId, eMultimedia) < 0
                    || policy.SetDefaultEndpoint(targetId, eCommunications) < 0)
                {
                    return "Error al cambiar audio";
                }

                int paren = matchedName.IndexOf('(');
                if (paren > 2) matchedName = matchedName.Substring(0, paren).Trim();
                return matchedName;
            }
            catch
            {
                return "Error al cambiar audio";
            }
            finally
            {
                ReleaseCom(policy);
                ReleaseCom(col);
                ReleaseCom(enumerator);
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
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out device) < 0 || device == null)
                    return null;
                Guid iid = typeof(IAudioSessionManager2).GUID;
                object obj;
                if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out obj) < 0 || obj == null)
                    return null;
                return (IAudioSessionManager2)obj;
            }
            finally
            {
                ReleaseCom(device);
                ReleaseCom(enumerator);
            }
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

            IAudioSessionManager2 mgr = null;
            IAudioSessionEnumerator en = null;
            try
            {
                mgr = GetSessionManager();
                if (mgr != null && mgr.GetSessionEnumerator(out en) >= 0 && en != null)
                {
                    int count = 0;
                    if (en.GetCount(out count) >= 0)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            IAudioSessionControl ctrl = null;
                            try
                            {
                                if (en.GetSession(i, out ctrl) < 0 || ctrl == null) continue;

                                int state = 0;
                                if (ctrl.GetState(out state) < 0 || state == 2) continue;

                                IAudioSessionControl2 c2 = ctrl as IAudioSessionControl2;
                                if (c2 == null) continue;
                                if (c2.IsSystemSoundsSession() == 0) continue;

                                uint pid = 0;
                                if (c2.GetProcessId(out pid) < 0 || pid == 0) continue;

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
                                if (sav.GetMasterVolume(out fVol) < 0) fVol = 1.0f;
                                if (sav.GetMute(out muted) < 0) muted = false;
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
                                ReleaseCom(ctrl);
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(en);
                ReleaseCom(mgr);
            }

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
            IAudioSessionManager2 mgr = null;
            IAudioSessionEnumerator en = null;
            try
            {
                mgr = GetSessionManager();
                if (mgr != null && mgr.GetSessionEnumerator(out en) >= 0 && en != null)
                {
                    int count = 0;
                    if (en.GetCount(out count) >= 0)
                    {
                        Guid ctx = Guid.Empty;
                        for (int i = 0; i < count; i++)
                        {
                            IAudioSessionControl ctrl = null;
                            try
                            {
                                if (en.GetSession(i, out ctrl) < 0 || ctrl == null) continue;
                                IAudioSessionControl2 c2 = ctrl as IAudioSessionControl2;
                                ISimpleAudioVolume sav = ctrl as ISimpleAudioVolume;
                                if (c2 == null || sav == null) continue;

                                uint pid = 0;
                                if (c2.GetProcessId(out pid) < 0 || pid == 0) continue;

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
                                ReleaseCom(ctrl);
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(en);
                ReleaseCom(mgr);
            }
        }

        public static string ToggleAppMute(string procKey)
        {
            if (string.IsNullOrEmpty(procKey)) return "{\"ok\":false,\"muted\":false}";
            bool? targetMute = null;
            IAudioSessionManager2 mgr = null;
            IAudioSessionEnumerator en = null;
            try
            {
                mgr = GetSessionManager();
                if (mgr != null && mgr.GetSessionEnumerator(out en) >= 0 && en != null)
                {
                    int count = 0;
                    if (en.GetCount(out count) >= 0)
                    {
                        Guid ctx = Guid.Empty;
                        for (int i = 0; i < count; i++)
                        {
                            IAudioSessionControl ctrl = null;
                            try
                            {
                                if (en.GetSession(i, out ctrl) < 0 || ctrl == null) continue;
                                IAudioSessionControl2 c2 = ctrl as IAudioSessionControl2;
                                ISimpleAudioVolume sav = ctrl as ISimpleAudioVolume;
                                if (c2 == null || sav == null) continue;

                                uint pid = 0;
                                if (c2.GetProcessId(out pid) < 0 || pid == 0) continue;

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
                                        if (sav.GetMute(out cur) >= 0)
                                        {
                                            targetMute = !cur;
                                        }
                                    }
                                    if (targetMute.HasValue)
                                    {
                                        sav.SetMute(targetMute.Value, ref ctx);
                                    }
                                }
                            }
                            catch { }
                            finally
                            {
                                ReleaseCom(ctrl);
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                ReleaseCom(en);
                ReleaseCom(mgr);
            }
            bool m = targetMute.HasValue ? targetMute.Value : false;
            return "{\"ok\":true,\"muted\":" + (m ? "true" : "false") + "}";
        }
    }
}
