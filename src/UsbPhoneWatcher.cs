using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PCMonitor
{
    static class UsbPhoneWatcher
    {
        public static volatile bool PhoneUsbConnected = false;
        public static volatile string ConnectedPhoneSerial = "";
        public static volatile bool ReverseActive = false;

        private static readonly Regex SafeSerialRegex = new Regex("^[a-zA-Z0-9._:-]+$", RegexOptions.Compiled);
        private static readonly object StateLock = new object();
        private static readonly HashSet<string> LastAuthorizedSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static DateTime LastServerStartAttemptUtc = DateTime.MinValue;
        private static readonly object TetherToggleLock = new object();
        private static DateTime LastTetherToggleUtc = DateTime.MinValue;
        private static bool PendingTetherTarget = false;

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
                bool connected = false;
                try
                {
                    connected = ar.AsyncWaitHandle.WaitOne(1500);
                }
                finally
                {
                    try { ar.AsyncWaitHandle.Close(); } catch { }
                }
                if (!connected)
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
                                if (ser.Length > 0 && SafeSerialRegex.IsMatch(ser) && string.Equals(state, "device", StringComparison.OrdinalIgnoreCase))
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
            bool ok = RunAdbCommand("-s " + serial + " reverse tcp:8080 tcp:" + port, 8000);
            if (port != 8080)
            {
                bool okPort = RunAdbCommand("-s " + serial + " reverse tcp:" + port + " tcp:" + port, 8000);
                ok = ok && okPort;
            }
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

        public static void NotifyPhoneSuppressTvOff()
        {
            if (!AppConfig.AutoUsbAdb || string.IsNullOrEmpty(AppConfig.AdbPath) || !File.Exists(AppConfig.AdbPath))
            {
                return;
            }
            string ser = ConnectedPhoneSerial;
            if (string.IsNullOrEmpty(ser)) return;
            RunAdbCommand("-s " + ser + " shell am start -n com.guillebrito.pcmonitor/.MainActivity --es tv_suppress_off 1", 1500);
        }

        public static void NotifyPhoneTvPower(string action, bool blockingQuick)
        {
            if (!AppConfig.AutoUsbAdb || string.IsNullOrEmpty(AppConfig.AdbPath) || !File.Exists(AppConfig.AdbPath))
            {
                return;
            }
            string act = (action ?? "").Trim().ToLowerInvariant();
            if (act != "off" && act != "on") return;

            if (act == "off")
            {
                string ser = ConnectedPhoneSerial;
                if (string.IsNullOrEmpty(ser)) return;
                string cmd = "-s " + ser + " shell am start -n com.guillebrito.pcmonitor/.MainActivity --es tv_auto_ir off";
                if (blockingQuick)
                {
                    RunAdbCommand(cmd, 1800);
                }
                else
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        RunAdbCommand(cmd, 2500);
                    });
                }
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Thread.Sleep(1400);
                    string ser = ConnectedPhoneSerial;
                    if (string.IsNullOrEmpty(ser))
                    {
                        List<string> serials;
                        if (QueryAdbDevicesViaTcp(out serials) && serials.Count > 0)
                        {
                            ser = serials[0];
                            PhoneUsbConnected = true;
                            ConnectedPhoneSerial = ser;
                        }
                    }
                    if (string.IsNullOrEmpty(ser)) return;

                    lock (StateLock)
                    {
                        LastAuthorizedSerials.Clear();
                        LastAuthorizedSerials.Add(ser);
                    }
                    ApplyReverse(ser);
                    RunAdbCommand("-s " + ser + " shell input keyevent KEYCODE_WAKEUP", 5000);
                    RunAdbCommand("-s " + ser + " shell am start -n com.guillebrito.pcmonitor/.MainActivity --es tv_auto_ir on", 5000);
                    Program.TouchClient();
                }
                catch (Exception ex)
                {
                    AppLogger.LogError("UsbPhoneWatcher.NotifyPhoneTvPower", ex);
                }
            });
        }

        public static bool IsUsbTetheringActiveOnWindows()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface ni = nics[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    string text = ((ni.Description ?? "") + " " + (ni.Name ?? "")).ToLowerInvariant();
                    if (text.Contains("rndis") || text.Contains("remote ndis"))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static string RunAdbShellOutput(string serial, string shellArgs, int timeoutMs)
        {
            try
            {
                string adb = AppConfig.AdbPath;
                if (string.IsNullOrEmpty(adb) || !File.Exists(adb)) return "";

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = adb;
                psi.Arguments = "-s " + serial + " shell " + shellArgs;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = false;

                StringBuilder outputSb = new StringBuilder();
                object outLock = new object();
                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return "";
                    proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null)
                        {
                            lock (outLock)
                            {
                                if (outputSb.Length > 0) outputSb.AppendLine();
                                outputSb.Append(e.Data);
                            }
                        }
                    };
                    proc.BeginOutputReadLine();
                    if (!proc.WaitForExit(timeoutMs))
                    {
                        try { proc.Kill(); } catch { }
                        return "";
                    }
                    proc.WaitForExit();
                    lock (outLock)
                    {
                        return outputSb.ToString().Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("UsbPhoneWatcher.RunAdbShellOutput", ex);
                return "";
            }
        }

        public static string HandlePhoneAction(string id)
        {
            string ser = ConnectedPhoneSerial;
            if (string.IsNullOrEmpty(ser))
            {
                return "{\"ok\":false,\"message\":\"Celular no conectado por USB/ADB\"}";
            }
            if (!File.Exists(AppConfig.AdbPath))
            {
                return "{\"ok\":false,\"message\":\"ADB no encontrado\"}";
            }

            if (id == "phone_usbtether")
            {
                lock (TetherToggleLock)
                {
                    if ((DateTime.UtcNow - LastTetherToggleUtc).TotalSeconds < 3.5)
                    {
                        return "{\"ok\":true,\"active\":" + (PendingTetherTarget ? "true" : "false")
                            + ",\"message\":\"Cambiando USB Internet...\"}";
                    }
                }

                string fn = RunAdbShellOutput(ser, "svc usb getFunctions", 3000).ToLowerInvariant();
                bool currentlyOn = fn.Contains("rndis") || (string.IsNullOrEmpty(fn) && IsUsbTetheringActiveOnWindows());
                bool nextOn = !currentlyOn;
                string cmd = nextOn ? "shell svc usb setFunctions rndis" : "shell svc usb setFunctions";

                lock (TetherToggleLock)
                {
                    if ((DateTime.UtcNow - LastTetherToggleUtc).TotalSeconds < 3.5)
                    {
                        return "{\"ok\":true,\"active\":" + (PendingTetherTarget ? "true" : "false")
                            + ",\"message\":\"Cambiando USB Internet...\"}";
                    }
                    LastTetherToggleUtc = DateTime.UtcNow;
                    PendingTetherTarget = nextOn;
                }

                // Wait briefly so HTTP 200 reaches the phone before Android resets the USB gadget
                string capSer = ser;
                string capCmd = cmd;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        Thread.Sleep(180);
                        RunAdbCommand("-s " + capSer + " " + capCmd, 8000);
                    }
                    catch (Exception ex)
                    {
                        AppLogger.LogError("UsbPhoneWatcher.TetherToggle", ex);
                    }

                    int[] waits = new int[] { 1200, 1400, 1800, 2200 };
                    bool invalidatedOnce = false;
                    for (int i = 0; i < waits.Length; i++)
                    {
                        Thread.Sleep(waits[i]);
                        try
                        {
                            if (ApplyReverse(capSer) && !invalidatedOnce)
                            {
                                invalidatedOnce = true;
                                Program.InvalidateStatsCache();
                                break;
                            }
                        }
                        catch { }
                    }
                    Program.InvalidateStatsCache();
                });

                return "{\"ok\":true,\"active\":" + (nextOn ? "true" : "false")
                    + ",\"message\":\"" + (nextOn ? "Activando USB Internet..." : "Desactivando USB Internet...") + "\"}";
            }
            if (id == "phone_wifi")
            {
                string cur = RunAdbShellOutput(ser, "settings get global wifi_on", 4000);
                bool isOn = (cur == "1" || cur == "2");
                bool ok = RunAdbCommand("-s " + ser + (isOn ? " shell svc wifi disable" : " shell svc wifi enable"), 6000);
                if (!ok)
                {
                    return "{\"ok\":false,\"message\":\"No se pudo aplicar por ADB\"}";
                }
                return "{\"ok\":true,\"active\":" + (!isOn ? "true" : "false")
                    + ",\"message\":\"" + (!isOn ? "Wi-Fi celular activado" : "Wi-Fi celular desactivado") + "\"}";
            }
            if (id == "phone_data")
            {
                string cur = RunAdbShellOutput(ser, "settings get global mobile_data", 4000);
                bool isOn = (cur == "1");
                bool ok = RunAdbCommand("-s " + ser + (isOn ? " shell svc data disable" : " shell svc data enable"), 6000);
                if (!ok)
                {
                    return "{\"ok\":false,\"message\":\"No se pudo aplicar por ADB\"}";
                }
                return "{\"ok\":true,\"active\":" + (!isOn ? "true" : "false")
                    + ",\"message\":\"" + (!isOn ? "Datos móviles activados" : "Datos móviles desactivados") + "\"}";
            }
            if (id == "phone_bt")
            {
                string cur = RunAdbShellOutput(ser, "settings get global bluetooth_on", 4000);
                bool isOn = (cur == "1" || cur == "2");
                bool ok = RunAdbCommand("-s " + ser + (isOn ? " shell svc bluetooth disable" : " shell svc bluetooth enable"), 6000);
                if (!ok)
                {
                    return "{\"ok\":false,\"message\":\"No se pudo aplicar por ADB\"}";
                }
                return "{\"ok\":true,\"active\":" + (!isOn ? "true" : "false")
                    + ",\"message\":\"" + (!isOn ? "Bluetooth activado" : "Bluetooth desactivado") + "\"}";
            }
            if (id == "phone_screenoff")
            {
                bool ok = RunAdbCommand("-s " + ser + " shell input keyevent KEYCODE_SLEEP", 5000);
                return "{\"ok\":" + (ok ? "true" : "false") + ",\"message\":\"Pantalla del celular apagada\"}";
            }
            if (id == "phone_screenshot")
            {
                bool ok = RunAdbCommand("-s " + ser + " shell input keyevent 120", 5000);
                return "{\"ok\":" + (ok ? "true" : "false") + ",\"message\":\"Captura guardada en el celular\"}";
            }
            if (id == "phone_notifs")
            {
                bool ok = RunAdbCommand("-s " + ser + " shell cmd statusbar expand-notifications", 5000);
                return "{\"ok\":" + (ok ? "true" : "false") + ",\"message\":\"Notificaciones abiertas\"}";
            }
            return "{\"ok\":false,\"message\":\"Acción de celular desconocida\"}";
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
