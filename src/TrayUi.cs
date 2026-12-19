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
