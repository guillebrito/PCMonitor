using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PCMonitor
{
    static class UsbPhoneWatcher
    {
        public static volatile bool PhoneUsbConnected = false;
        public static volatile string ConnectedPhoneSerial = "";
        public static volatile bool ReverseActive = false;

        private static readonly object StateLock = new object();
        private static readonly HashSet<string> LastAuthorizedSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static DateTime LastServerStartAttemptUtc = DateTime.MinValue;

        public static string GetStatusText()
        {
            if (!AppConfig.AutoUsbAdb) return "Desactivado";
            if (!File.Exists(AppConfig.AdbPath)) return "ADB no encontrado";
            if (PhoneUsbConnected)
            {
                string ser = ConnectedPhoneSerial;
                return "Conectado (" + ser + ")" + (ReverseActive ? " · IP fija OK" : "");
            }
            return "Desconectado";
        }

        private static bool ReadExact(NetworkStream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0) return false;
                total += read;
            }
            return true;
        }

        private static bool QueryAdbDevicesViaTcp(out List<string> serials)
        {
            serials = new List<string>();
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect("127.0.0.1", 5037, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(1500))
                {
                    try { client.Close(); } catch { }
                    return false;
                }
                client.EndConnect(ar);
                client.ReceiveTimeout = 1500;
                client.SendTimeout = 1500;

                using (NetworkStream stream = client.GetStream())
                {
                    byte[] req = Encoding.ASCII.GetBytes("000chost:devices");
                    stream.Write(req, 0, req.Length);
                    stream.Flush();

                    byte[] statusBuf = new byte[4];
                    if (!ReadExact(stream, statusBuf, 4)) return false;
                    string status = Encoding.ASCII.GetString(statusBuf);
                    if (!string.Equals(status, "OKAY", StringComparison.Ordinal)) return false;

                    byte[] lenBuf = new byte[4];
                    if (!ReadExact(stream, lenBuf, 4)) return false;
                    string lenHex = Encoding.ASCII.GetString(lenBuf);
                    int payloadLen = 0;
                    if (!int.TryParse(lenHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out payloadLen)) return false;
                    if (payloadLen < 0 || payloadLen > 65536) return false;

                    if (payloadLen > 0)
                    {
                        byte[] payloadBuf = new byte[payloadLen];
                        if (!ReadExact(stream, payloadBuf, payloadLen)) return false;
                        string output = Encoding.UTF8.GetString(payloadBuf);
                        string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string ln = lines[i].Trim();
                            int tabIdx = ln.IndexOf('\t');
                            if (tabIdx > 0)
                            {
                                string ser = ln.Substring(0, tabIdx).Trim();
                                string state = ln.Substring(tabIdx + 1).Trim();
                                if (ser.Length > 0 && string.Equals(state, "device", StringComparison.OrdinalIgnoreCase))
                                {
                                    serials.Add(ser);
                                }
                            }
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
            finally
            {
                if (client != null)
                {
                    try { client.Close(); } catch { }
                }
            }
        }

        private static bool RunAdbCommand(string arguments, int timeoutMs)
        {
            try
            {
                string adb = AppConfig.AdbPath;
                if (string.IsNullOrEmpty(adb) || !File.Exists(adb)) return false;

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = adb;
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = false;
                psi.RedirectStandardError = false;

                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return false;
                    if (!proc.WaitForExit(timeoutMs))
                    {
                        try { proc.Kill(); } catch { }
                        return false;
                    }
                    return proc.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("UsbPhoneWatcher.RunAdbCommand", ex);
                return false;
            }
        }

        private static void EnsureAdbServerRunning()
        {
            if ((DateTime.UtcNow - LastServerStartAttemptUtc).TotalSeconds < 15.0) return;
            LastServerStartAttemptUtc = DateTime.UtcNow;
            RunAdbCommand("start-server", 12000);
        }

        private static bool ApplyReverse(string serial)
        {
            int port = Program.Port;
            bool ok = RunAdbCommand("-s " + serial + " reverse tcp:" + port + " tcp:" + port, 8000);
            ReverseActive = ok;
            return ok;
        }

        private static void WakeAndLaunchPhone(string serial)
        {
            ApplyReverse(serial);
            RunAdbCommand("-s " + serial + " shell input keyevent KEYCODE_WAKEUP", 8000);
            RunAdbCommand("-s " + serial + " shell am start -n com.guillebrito.pcmonitor/.MainActivity", 8000);
            Program.TouchClient();
        }

        public static void ForceReapplyNow()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string ser = ConnectedPhoneSerial;
                if (!string.IsNullOrEmpty(ser) && AppConfig.AutoUsbAdb && File.Exists(AppConfig.AdbPath))
                {
                    ApplyReverse(ser);
                }
            });
        }

        public static void RunLoop()
        {
            DateTime lastReverseUtc = DateTime.MinValue;
            while (Program.Running)
            {
                try
                {
                    if (!AppConfig.AutoUsbAdb || string.IsNullOrEmpty(AppConfig.AdbPath) || !File.Exists(AppConfig.AdbPath))
                    {
                        PhoneUsbConnected = false;
                        ConnectedPhoneSerial = "";
                        ReverseActive = false;
                        lock (StateLock) { LastAuthorizedSerials.Clear(); }
                        Thread.Sleep(4000);
                        continue;
                    }

                    List<string> currentSerials;
                    bool serverOk = QueryAdbDevicesViaTcp(out currentSerials);
                    if (!serverOk)
                    {
                        EnsureAdbServerRunning();
                        serverOk = QueryAdbDevicesViaTcp(out currentSerials);
                    }

                    if (!serverOk)
                    {
                        PhoneUsbConnected = false;
                        ConnectedPhoneSerial = "";
                        ReverseActive = false;
                        lastReverseUtc = DateTime.MinValue;
                        lock (StateLock) { LastAuthorizedSerials.Clear(); }
                    }
                    else
                    {
                        List<string> newlyConnected = new List<string>();
                        lock (StateLock)
                        {
                            for (int i = 0; i < currentSerials.Count; i++)
                            {
                                if (!LastAuthorizedSerials.Contains(currentSerials[i]))
                                {
                                    newlyConnected.Add(currentSerials[i]);
                                }
                            }
                            LastAuthorizedSerials.Clear();
                            for (int i = 0; i < currentSerials.Count; i++)
                            {
                                LastAuthorizedSerials.Add(currentSerials[i]);
                            }
                        }

                        if (currentSerials.Count > 0)
                        {
                            string primarySerial = currentSerials[0];
                            PhoneUsbConnected = true;
                            ConnectedPhoneSerial = primarySerial;

                            if (newlyConnected.Count > 0)
                            {
                                for (int i = 0; i < newlyConnected.Count; i++)
                                {
                                    WakeAndLaunchPhone(newlyConnected[i]);
                                }
                                lastReverseUtc = DateTime.UtcNow;
                            }
                            else if ((DateTime.UtcNow - lastReverseUtc).TotalSeconds >= 30.0)
                            {
                                ApplyReverse(primarySerial);
                                lastReverseUtc = DateTime.UtcNow;
                            }
                        }
                        else
                        {
                            PhoneUsbConnected = false;
                            ConnectedPhoneSerial = "";
                            ReverseActive = false;
                            lastReverseUtc = DateTime.MinValue;
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("UsbPhoneWatcher.RunLoop", ex);
                }

                for (int i = 0; i < 5 && Program.Running; i++)
                {
                    Thread.Sleep(500);
                }
            }
        }
    }
}
