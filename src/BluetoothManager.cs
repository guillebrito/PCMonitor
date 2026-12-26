using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Devices.Radios;
using Windows.Foundation;

namespace PCMonitor
{
    public static class BluetoothManager
    {
        // ============================================================
        // Win32 / BluetoothAPIs.dll
        // ============================================================
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint IOCTL_BTH_DISCONNECT_DEVICE = 0x0041000C;

        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_FIND_RADIO_PARAMS
        {
            public int dwSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_DEVICE_SEARCH_PARAMS
        {
            public int dwSize;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEMTIME
        {
            public ushort wYear;
            public ushort wMonth;
            public ushort wDayOfWeek;
            public ushort wDay;
            public ushort wHour;
            public ushort wMinute;
            public ushort wSecond;
            public ushort wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BLUETOOTH_DEVICE_INFO
        {
            public int dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            [MarshalAs(UnmanagedType.Bool)] public bool fConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string szName;
        }

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS pbtfrp, out IntPtr phRadio);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindNextRadio(IntPtr hFind, out IntPtr phRadio);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindRadioClose(IntPtr hFind);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS pbtsp, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(
            IntPtr hDevice,
            uint dwIoControlCode,
            ref ulong lpInBuffer,
            uint nInBufferSize,
            IntPtr lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);

        // ============================================================
        // SetupAPI (DEVPKEY_Bluetooth_Battery)
        // ============================================================
        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_ALLCLASSES = 0x00000004;
        private const uint DEVPROP_TYPE_BYTE = 0x00000003;
        private const uint DEVPROP_TYPE_UINT32 = 0x00000007;

        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        private static readonly DEVPROPKEY DEVPKEY_Bluetooth_Battery = new DEVPROPKEY
        {
            fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
            pid = 2
        };

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(
            IntPtr ClassGuid,
            [MarshalAs(UnmanagedType.LPWStr)] string Enumerator,
            IntPtr hwndParent,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiGetDeviceInstanceIdW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            StringBuilder DeviceInstanceId,
            int DeviceInstanceIdSize,
            out int RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiGetDevicePropertyW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            ref DEVPROPKEY PropertyKey,
            out uint PropertyType,
            byte[] PropertyBuffer,
            uint PropertyBufferSize,
            out uint RequiredSize,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        // ============================================================
        // Core Audio / DeviceTopology / IKsControl (KSPROPSETID_BtAudio)
        // ============================================================
        private const int eAll = 2;
        private const uint DEVICE_STATEMASK_ALL = 0x0000000F;
        private const int CLSCTX_ALL = 23;
        private const uint KSPROPERTY_ONESHOT_RECONNECT = 0;
        private const uint KSPROPERTY_ONESHOT_DISCONNECT = 1;
        private const uint KSPROPERTY_TYPE_GET = 0x00000001;

        private static readonly Guid KSPROPSETID_BtAudio = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");

        [StructLayout(LayoutKind.Sequential)]
        private struct KSPROPERTY
        {
            public Guid Set;
            public uint Id;
            public uint Flags;
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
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
            [PreserveSig] int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            [PreserveSig] int GetState(out uint pdwState);
        }

        [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDeviceTopology
        {
            [PreserveSig] int GetConnectorCount(out uint pCount);
            [PreserveSig] int GetConnector(uint nIndex, out IConnector ppConnector);
            [PreserveSig] int GetSubunitCount(out uint pCount);
            [PreserveSig] int GetSubunit(uint nIndex, out IntPtr ppSubunit);
            [PreserveSig] int GetPartById(uint nId, out IntPtr ppPart);
            [PreserveSig] int GetDeviceId([MarshalAs(UnmanagedType.LPWStr)] out string ppwstrDeviceId);
        }

        [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IConnector
        {
            [PreserveSig] int GetType(out int pType);
            [PreserveSig] int GetDataFlow(out int pFlow);
            [PreserveSig] int ConnectTo(IConnector pConnectTo);
            [PreserveSig] int Disconnect();
            [PreserveSig] int IsConnected([MarshalAs(UnmanagedType.Bool)] out bool pbConnected);
            [PreserveSig] int GetConnectedTo(out IConnector ppConTo);
            [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string ppwstrConnectorId);
            [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string ppwstrDeviceId);
        }

        [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IKsControl
        {
            [PreserveSig] int KsProperty(ref KSPROPERTY Property, uint PropertyLength, IntPtr PropertyData, uint DataLength, out uint BytesReturned);
            [PreserveSig] int KsMethod(IntPtr Method, uint MethodLength, IntPtr MethodData, uint DataLength, out uint BytesReturned);
            [PreserveSig] int KsEvent(IntPtr Event, uint EventLength, IntPtr EventData, uint DataLength, out uint BytesReturned);
        }

        private class BtDeviceEntry
        {
            public string Address;
            public string Name;
            public uint ClassOfDevice;
            public bool Connected;
            public int? Battery;
            public string Category;
        }

        // ============================================================
        // Helpers
        // ============================================================
        private static void ReleaseCom(object obj)
        {
            if (obj != null)
            {
                try { Marshal.ReleaseComObject(obj); } catch { }
            }
        }

        private static T AwaitOp<T>(IAsyncOperation<T> op, int timeoutMs)
        {
            if (op == null) return default(T);
            object sync = new object();
            bool done = false;
            bool disposed = false;
            ManualResetEvent ev = new ManualResetEvent(false);
            op.Completed = delegate(IAsyncOperation<T> asyncInfo, AsyncStatus status)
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
                    signaled = done || op.Status != AsyncStatus.Started;
                }
                if (!signaled)
                {
                    signaled = ev.WaitOne(timeoutMs);
                }
                if (!signaled && op.Status == AsyncStatus.Started)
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
            if (op.Status == AsyncStatus.Completed) return op.GetResults();
            return default(T);
        }

        private static string NormalizeMac(string addrHex)
        {
            if (string.IsNullOrEmpty(addrHex)) return "";
            StringBuilder sb = new StringBuilder(12);
            for (int i = 0; i < addrHex.Length; i++)
            {
                char c = addrHex[i];
                if (c == ':' || c == '-' || c == ' ') continue;
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex) return "";
                sb.Append(char.ToUpperInvariant(c));
            }
            return sb.Length == 12 ? sb.ToString() : "";
        }

        private static string FormatMac(ulong addr)
        {
            return addr.ToString("X12", CultureInfo.InvariantCulture);
        }

        private static string CategorizeDevice(uint cod, string name)
        {
            uint major = (cod >> 8) & 0x1F;
            uint minorSubtype = (cod >> 2) & 0x0F;
            string n = (name ?? "").ToLowerInvariant();

            if (major == 5 && (minorSubtype == 1 || minorSubtype == 2 || minorSubtype == 3))
            {
                return "gamepad";
            }
            if (n.IndexOf("controller", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("gamepad", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("joystick", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("xbox", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("dualsense", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("dualshock", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("8bitdo", StringComparison.Ordinal) >= 0)
            {
                return "gamepad";
            }
            if (major == 4 ||
                n.IndexOf("headset", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("headphone", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("bohne", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("airpods", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("buds", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("earbud", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("speaker", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("soundbar", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("parlante", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("auricular", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("jbl", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("bose", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("beats", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("soundcore", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("sennheiser", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("marshall", StringComparison.Ordinal) >= 0)
            {
                return "audio";
            }
            if (major == 2 ||
                n.IndexOf("galaxy", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("iphone", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("pixel", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("redmi", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("xiaomi", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("phone", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("samsung", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("motorola", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("oneplus", StringComparison.Ordinal) >= 0)
            {
                return "phone";
            }
            if (major == 5 ||
                n.IndexOf("keyboard", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("mouse", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("teclado", StringComparison.Ordinal) >= 0 ||
                n.IndexOf("trackpad", StringComparison.Ordinal) >= 0)
            {
                return "input";
            }
            return "device";
        }

        private static List<IntPtr> OpenRadioHandles()
        {
            List<IntPtr> handles = new List<IntPtr>();
            BLUETOOTH_FIND_RADIO_PARAMS rParams = new BLUETOOTH_FIND_RADIO_PARAMS();
            rParams.dwSize = Marshal.SizeOf(typeof(BLUETOOTH_FIND_RADIO_PARAMS));
            IntPtr hRadio = IntPtr.Zero;
            IntPtr hFind = IntPtr.Zero;
            try
            {
                hFind = BluetoothFindFirstRadio(ref rParams, out hRadio);
                if (hFind == IntPtr.Zero) return handles;
                do
                {
                    if (hRadio != IntPtr.Zero && hRadio != INVALID_HANDLE_VALUE)
                    {
                        handles.Add(hRadio);
                    }
                    hRadio = IntPtr.Zero;
                }
                while (BluetoothFindNextRadio(hFind, out hRadio));
            }
            catch { }
            finally
            {
                if (hFind != IntPtr.Zero)
                {
                    try { BluetoothFindRadioClose(hFind); } catch { }
                }
            }
            return handles;
        }

        private static void CloseRadioHandles(List<IntPtr> handles)
        {
            if (handles == null) return;
            for (int i = 0; i < handles.Count; i++)
            {
                try
                {
                    if (handles[i] != IntPtr.Zero && handles[i] != INVALID_HANDLE_VALUE)
                    {
                        CloseHandle(handles[i]);
                    }
                }
                catch { }
            }
        }

        private static Radio GetBluetoothRadio()
        {
            try
            {
                IReadOnlyList<Radio> radios = AwaitOp(Radio.GetRadiosAsync(), 4000);
                if (radios == null) return null;
                for (int i = 0; i < radios.Count; i++)
                {
                    Radio r = radios[i];
                    if (r != null && r.Kind == RadioKind.Bluetooth)
                    {
                        return r;
                    }
                }
            }
            catch { }
            return null;
        }

        private static readonly object RadioCacheLock = new object();
        private static bool CachedRadioOn = false;
        private static DateTime CachedRadioUtc = DateTime.MinValue;
        private const int RADIO_CACHE_TTL_MS = 2500;

        private static void UpdateCachedRadioOn(bool on)
        {
            lock (RadioCacheLock)
            {
                CachedRadioOn = on;
                CachedRadioUtc = DateTime.UtcNow;
            }
        }

        public static bool GetCachedRadioOn(bool forceRefresh)
        {
            if (!forceRefresh)
            {
                lock (RadioCacheLock)
                {
                    if ((DateTime.UtcNow - CachedRadioUtc).TotalMilliseconds < RADIO_CACHE_TTL_MS)
                    {
                        return CachedRadioOn;
                    }
                }
            }
            bool on = IsRadioOn();
            UpdateCachedRadioOn(on);
            return on;
        }

        private static bool IsRadioOn()
        {
            try
            {
                Radio r = GetBluetoothRadio();
                if (r != null) return r.State == RadioState.On;
            }
            catch { }

            // Fallback: check if BluetoothFindFirstRadio finds an active radio
            List<IntPtr> handles = OpenRadioHandles();
            bool hasHandle = handles.Count > 0;
            CloseRadioHandles(handles);
            return hasHandle;
        }

        private static Dictionary<string, BtDeviceEntry> EnumerateDevices()
        {
            Dictionary<string, BtDeviceEntry> map = new Dictionary<string, BtDeviceEntry>(StringComparer.OrdinalIgnoreCase);
            List<IntPtr> radios = OpenRadioHandles();
            try
            {
                List<IntPtr> targets = new List<IntPtr>();
                if (radios.Count > 0)
                {
                    targets.AddRange(radios);
                }
                else
                {
                    targets.Add(IntPtr.Zero);
                }

                for (int t = 0; t < targets.Count; t++)
                {
                    BLUETOOTH_DEVICE_SEARCH_PARAMS sp = new BLUETOOTH_DEVICE_SEARCH_PARAMS();
                    sp.dwSize = Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_SEARCH_PARAMS));
                    sp.fReturnAuthenticated = true;
                    sp.fReturnRemembered = true;
                    sp.fReturnUnknown = false;
                    sp.fReturnConnected = true;
                    sp.fIssueInquiry = false;
                    sp.cTimeoutMultiplier = 0;
                    sp.hRadio = targets[t];

                    BLUETOOTH_DEVICE_INFO info = new BLUETOOTH_DEVICE_INFO();
                    info.dwSize = Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO));

                    IntPtr hFind = BluetoothFindFirstDevice(ref sp, ref info);
                    if (hFind == IntPtr.Zero) continue;
                    try
                    {
                        do
                        {
                            if (info.Address == 0) continue;
                            string mac = FormatMac(info.Address);
                            BtDeviceEntry existing;
                            if (map.TryGetValue(mac, out existing))
                            {
                                existing.Connected = existing.Connected || info.fConnected;
                                if (string.IsNullOrEmpty(existing.Name) && !string.IsNullOrEmpty(info.szName))
                                {
                                    existing.Name = info.szName.Trim();
                                }
                                if (existing.ClassOfDevice == 0 && info.ulClassofDevice != 0)
                                {
                                    existing.ClassOfDevice = info.ulClassofDevice;
                                }
                            }
                            else
                            {
                                BtDeviceEntry entry = new BtDeviceEntry();
                                entry.Address = mac;
                                entry.Name = (info.szName ?? "").Trim();
                                if (string.IsNullOrEmpty(entry.Name)) entry.Name = "Bluetooth " + mac.Substring(8);
                                entry.ClassOfDevice = info.ulClassofDevice;
                                entry.Connected = info.fConnected;
                                entry.Battery = null;
                                map[mac] = entry;
                            }
                            info.dwSize = Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO));
                        }
                        while (BluetoothFindNextDevice(hFind, ref info));
                    }
                    finally
                    {
                        try { BluetoothFindDeviceClose(hFind); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.EnumerateDevices", ex);
            }
            finally
            {
                CloseRadioHandles(radios);
            }

            foreach (KeyValuePair<string, BtDeviceEntry> kv in map)
            {
                kv.Value.Category = CategorizeDevice(kv.Value.ClassOfDevice, kv.Value.Name);
            }
            return map;
        }

        private static void PopulateBatteries(Dictionary<string, BtDeviceEntry> devices)
        {
            if (devices == null || devices.Count == 0) return;

            IntPtr devInfoSet = IntPtr.Zero;
            try
            {
                devInfoSet = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
                if (devInfoSet == IntPtr.Zero || devInfoSet == INVALID_HANDLE_VALUE) return;

                SP_DEVINFO_DATA data = new SP_DEVINFO_DATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));

                StringBuilder idBuf = new StringBuilder(512);
                byte[] propBuf = new byte[8];
                DEVPROPKEY batKey = DEVPKEY_Bluetooth_Battery;

                for (uint i = 0; SetupDiEnumDeviceInfo(devInfoSet, i, ref data); i++)
                {
                    idBuf.Length = 0;
                    int reqChars;
                    if (!SetupDiGetDeviceInstanceIdW(devInfoSet, ref data, idBuf, idBuf.Capacity, out reqChars))
                    {
                        continue;
                    }
                    string instId = idBuf.ToString();
                    if (string.IsNullOrEmpty(instId)) continue;
                    if (!instId.StartsWith("BTH", StringComparison.OrdinalIgnoreCase)) continue;

                    string matchedMac = null;
                    foreach (string mac in devices.Keys)
                    {
                        if (instId.IndexOf(mac, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matchedMac = mac;
                            break;
                        }
                    }
                    if (matchedMac == null) continue;

                    uint propType;
                    uint reqSize;
                    if (!SetupDiGetDevicePropertyW(devInfoSet, ref data, ref batKey, out propType, propBuf, (uint)propBuf.Length, out reqSize, 0))
                    {
                        continue;
                    }

                    int pct = -1;
                    if (propType == DEVPROP_TYPE_BYTE && reqSize >= 1)
                    {
                        pct = propBuf[0];
                    }
                    else if (propType == DEVPROP_TYPE_UINT32 && reqSize >= 4)
                    {
                        uint v = BitConverter.ToUInt32(propBuf, 0);
                        if (v <= 100) pct = (int)v;
                    }

                    if (pct >= 0 && pct <= 100)
                    {
                        devices[matchedMac].Battery = pct;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.PopulateBatteries", ex);
            }
            finally
            {
                if (devInfoSet != IntPtr.Zero && devInfoSet != INVALID_HANDLE_VALUE)
                {
                    try { SetupDiDestroyDeviceInfoList(devInfoSet); } catch { }
                }
            }
        }

        private static bool IsDeviceConnected(string mac)
        {
            Dictionary<string, BtDeviceEntry> map = EnumerateDevices();
            BtDeviceEntry entry;
            if (map.TryGetValue(mac, out entry))
            {
                return entry.Connected;
            }
            return false;
        }

        private static bool TryKsAudioToggle(string mac, bool connect)
        {
            bool anySent = false;
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection collection = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (enumerator.EnumAudioEndpoints(eAll, DEVICE_STATEMASK_ALL, out collection) < 0 || collection == null)
                {
                    return false;
                }
                uint count;
                if (collection.GetCount(out count) < 0) return false;

                Guid iidTopology = typeof(IDeviceTopology).GUID;
                Guid iidKsControl = typeof(IKsControl).GUID;

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice endpoint = null;
                    object topoObj = null;
                    IDeviceTopology topo = null;
                    IConnector conn = null;
                    IMMDevice hwDev = null;
                    object ksObj = null;
                    IKsControl ks = null;
                    try
                    {
                        if (collection.Item(i, out endpoint) < 0 || endpoint == null) continue;
                        if (endpoint.Activate(ref iidTopology, CLSCTX_ALL, IntPtr.Zero, out topoObj) < 0 || topoObj == null) continue;
                        topo = (IDeviceTopology)topoObj;

                        uint connCount;
                        if (topo.GetConnectorCount(out connCount) < 0 || connCount == 0) continue;
                        if (topo.GetConnector(0, out conn) < 0 || conn == null) continue;

                        string hwDevId;
                        if (conn.GetDeviceIdConnectedTo(out hwDevId) < 0 || string.IsNullOrEmpty(hwDevId)) continue;
                        if (hwDevId.IndexOf(mac, StringComparison.OrdinalIgnoreCase) < 0) continue;

                        if (enumerator.GetDevice(hwDevId, out hwDev) < 0 || hwDev == null) continue;
                        if (hwDev.Activate(ref iidKsControl, CLSCTX_ALL, IntPtr.Zero, out ksObj) < 0 || ksObj == null) continue;
                        ks = (IKsControl)ksObj;

                        KSPROPERTY prop = new KSPROPERTY();
                        prop.Set = KSPROPSETID_BtAudio;
                        prop.Id = connect ? KSPROPERTY_ONESHOT_RECONNECT : KSPROPERTY_ONESHOT_DISCONNECT;
                        prop.Flags = KSPROPERTY_TYPE_GET;

                        uint bytesReturned;
                        int hr = ks.KsProperty(ref prop, (uint)Marshal.SizeOf(typeof(KSPROPERTY)), IntPtr.Zero, 0, out bytesReturned);
                        if (hr >= 0)
                        {
                            anySent = true;
                        }
                    }
                    catch { }
                    finally
                    {
                        ReleaseCom(ks);
                        ReleaseCom(hwDev);
                        ReleaseCom(conn);
                        ReleaseCom(topo);
                        ReleaseCom(endpoint);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.TryKsAudioToggle", ex);
            }
            finally
            {
                ReleaseCom(collection);
                ReleaseCom(enumerator);
            }
            return anySent;
        }

        private static bool TryIoctlDisconnect(ulong mac)
        {
            bool anyOk = false;
            List<IntPtr> radios = OpenRadioHandles();
            try
            {
                for (int i = 0; i < radios.Count; i++)
                {
                    try
                    {
                        ulong addr = mac;
                        uint bytesRet;
                        if (DeviceIoControl(radios[i], IOCTL_BTH_DISCONNECT_DEVICE, ref addr, 8, IntPtr.Zero, 0, out bytesRet, IntPtr.Zero))
                        {
                            anyOk = true;
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                CloseRadioHandles(radios);
            }
            return anyOk;
        }

        private static bool TryWinRtConnect(ulong mac)
        {
            BluetoothDevice dev = null;
            try
            {
                dev = AwaitOp(BluetoothDevice.FromBluetoothAddressAsync(mac), 5000);
                if (dev == null) return false;
                RfcommDeviceServicesResult res = AwaitOp(dev.GetRfcommServicesAsync(BluetoothCacheMode.Uncached), 6000);
                return res != null;
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.TryWinRtConnect", ex);
                return false;
            }
            finally
            {
                if (dev != null)
                {
                    try { dev.Dispose(); } catch { }
                }
            }
        }

        // ============================================================
        // Public API
        // ============================================================
        public static string GetDevicesJson()
        {
            try
            {
                bool radioOn = IsRadioOn();
                UpdateCachedRadioOn(radioOn);
                Program.SetBluetoothState(radioOn);
                Dictionary<string, BtDeviceEntry> map = EnumerateDevices();
                PopulateBatteries(map);

                List<BtDeviceEntry> list = new List<BtDeviceEntry>(map.Values);
                list.Sort(delegate(BtDeviceEntry a, BtDeviceEntry b)
                {
                    if (a.Connected != b.Connected) return a.Connected ? -1 : 1;
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });

                StringBuilder sb = new StringBuilder(512);
                sb.Append("{\"ok\":true,\"radioOn\":");
                sb.Append(radioOn ? "true" : "false");
                sb.Append(",\"devices\":[");
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    BtDeviceEntry d = list[i];
                    sb.Append("{\"name\":\"");
                    sb.Append(Program.Esc(d.Name));
                    sb.Append("\",\"address\":\"");
                    sb.Append(Program.Esc(d.Address));
                    sb.Append("\",\"connected\":");
                    sb.Append(d.Connected ? "true" : "false");
                    sb.Append(",\"battery\":");
                    if (d.Battery.HasValue)
                    {
                        sb.Append(d.Battery.Value);
                    }
                    else
                    {
                        sb.Append("null");
                    }
                    sb.Append(",\"category\":\"");
                    sb.Append(Program.Esc(d.Category ?? "device"));
                    sb.Append("\"}");
                }
                sb.Append("]}");
                return sb.ToString();
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.GetDevicesJson", ex);
                return "{\"ok\":false,\"radioOn\":false,\"devices\":[],\"message\":\"" + Program.Esc(ex.Message) + "\"}";
            }
        }

        public static string SetRadioJson(bool turnOn)
        {
            try
            {
                Radio r = GetBluetoothRadio();
                if (r == null)
                {
                    return "{\"ok\":false,\"message\":\"No se encontro adaptador Bluetooth\"}";
                }
                RadioState target = turnOn ? RadioState.On : RadioState.Off;
                RadioAccessStatus access = AwaitOp(r.SetStateAsync(target), 5000);
                if (access != RadioAccessStatus.Allowed)
                {
                    bool cur = IsRadioOn();
                    UpdateCachedRadioOn(cur);
                    Program.SetBluetoothState(cur);
                    return "{\"ok\":false,\"radioOn\":" + (cur ? "true" : "false") + ",\"message\":\"Permiso denegado (" + Program.Esc(access.ToString()) + ")\"}";
                }
                Thread.Sleep(300);
                bool nowOn = IsRadioOn();
                UpdateCachedRadioOn(nowOn);
                Program.SetBluetoothState(nowOn);
                string msg = nowOn ? "Bluetooth encendido" : "Bluetooth apagado";
                return "{\"ok\":true,\"radioOn\":" + (nowOn ? "true" : "false") + ",\"message\":\"" + Program.Esc(msg) + "\"}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.SetRadioJson", ex);
                return "{\"ok\":false,\"message\":\"" + Program.Esc(ex.Message) + "\"}";
            }
        }

        public static string ToggleDeviceJson(string addrHex, bool connect)
        {
            try
            {
                string mac = NormalizeMac(addrHex);
                if (string.IsNullOrEmpty(mac))
                {
                    return "{\"ok\":false,\"connected\":false,\"message\":\"Direccion Bluetooth invalida\"}";
                }
                ulong macVal;
                if (!ulong.TryParse(mac, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out macVal))
                {
                    return "{\"ok\":false,\"connected\":false,\"message\":\"Direccion Bluetooth invalida\"}";
                }

                bool triggered = false;
                if (connect)
                {
                    triggered = TryKsAudioToggle(mac, true);
                    if (!triggered)
                    {
                        triggered = TryWinRtConnect(macVal);
                    }
                }
                else
                {
                    bool ksOk = TryKsAudioToggle(mac, false);
                    bool ioctlOk = TryIoctlDisconnect(macVal);
                    triggered = ksOk || ioctlOk;
                }

                Thread.Sleep(450);
                bool nowConnected = IsDeviceConnected(mac);
                if (connect && !nowConnected && triggered)
                {
                    Thread.Sleep(550);
                    nowConnected = IsDeviceConnected(mac);
                }

                bool ok = (nowConnected == connect) || triggered;
                string msg;
                if (connect)
                {
                    msg = nowConnected ? "Dispositivo conectado" : (triggered ? "Conexion solicitada" : "No se pudo conectar el dispositivo");
                }
                else
                {
                    msg = !nowConnected ? "Dispositivo desconectado" : (triggered ? "Desconexion solicitada" : "No se pudo desconectar el dispositivo");
                }

                return "{\"ok\":" + (ok ? "true" : "false") +
                       ",\"connected\":" + (nowConnected ? "true" : "false") +
                       ",\"message\":\"" + Program.Esc(msg) + "\"}";
            }
            catch (Exception ex)
            {
                AppLogger.LogError("BluetoothManager.ToggleDeviceJson", ex);
                return "{\"ok\":false,\"connected\":false,\"message\":\"" + Program.Esc(ex.Message) + "\"}";
            }
        }
    }
}
