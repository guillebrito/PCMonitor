using System;
using System.Drawing;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== SYSTEM TRAY APPLICATION CONTEXT ====================
    class MonitorAppContext : ApplicationContext
    {
        private NotifyIcon TrayIcon;
        private StatusForm StatusWin;
        private Icon AppIcon;
        private ContextMenuStrip TrayMenu;
        private DarkMenuRenderer MenuRenderer;
        private ToolStripMenuItem StartupMenuItem;
        private ToolStripMenuItem DemoMenuItem;
        private HotkeyWindow Hotkeys;

        public MonitorAppContext(bool startMinimized)
        {
            AppIcon = Program.CreateAppIcon();
            StatusWin = new StatusForm(AppIcon, this);
            try { Hotkeys = new HotkeyWindow(); } catch { }

            UiPalette p = UiPalette.FromTheme(Program.CurrentTheme);
            DarkColorTable ct = new DarkColorTable(p);
            MenuRenderer = new DarkMenuRenderer(ct, p);

            TrayMenu = new ContextMenuStrip();
            TrayMenu.Renderer = MenuRenderer;
            TrayMenu.BackColor = p.Card;
            TrayMenu.ForeColor = p.Text;
            TrayMenu.Opening += delegate { SyncDemoMenu(); SyncStartupMenu(); };

            ToolStripMenuItem openItem = new ToolStripMenuItem("Abrir PCMonitor");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { ShowMainWindow(); };
            TrayMenu.Items.Add(openItem);

            ToolStripMenuItem copyItem = new ToolStripMenuItem("Copiar URL USB");
            copyItem.Click += delegate
            {
                string primary;
                Program.GetLocalUrls(out primary);
                try { Clipboard.SetText(primary); } catch { }
            };
            TrayMenu.Items.Add(copyItem);

            DemoMenuItem = new ToolStripMenuItem("Modo Demo");
            DemoMenuItem.CheckOnClick = true;
            DemoMenuItem.Checked = DemoSimulator.Enabled;
            DemoMenuItem.Click += delegate
            {
                bool on = DemoMenuItem.Checked;
                DemoSimulator.SetEnabled(on);
                AppConfig.DemoMode = on;
                AppConfig.Save(Program.BaseDir);
                StatusWin.SyncDemoUi();
            };
            TrayMenu.Items.Add(DemoMenuItem);

            StartupMenuItem = new ToolStripMenuItem("Iniciar con Windows");
            StartupMenuItem.CheckOnClick = true;
            StartupMenuItem.Checked = Program.IsStartupEnabled();
            StartupMenuItem.Click += delegate
            {
                Program.SetStartupEnabled(StartupMenuItem.Checked);
                StatusWin.SyncStartupCheckbox();
            };
            TrayMenu.Items.Add(StartupMenuItem);

            TrayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Cerrar PCMonitor");
            exitItem.Click += delegate { ExitApp(); };
            TrayMenu.Items.Add(exitItem);

            TrayIcon = new NotifyIcon();
            TrayIcon.Icon = AppIcon;
            TrayIcon.Text = "PCMonitor - Activo en puerto " + Program.Port;
            TrayIcon.ContextMenuStrip = TrayMenu;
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

        public void SyncDemoMenu()
        {
            if (DemoMenuItem != null)
            {
                DemoMenuItem.Checked = DemoSimulator.Enabled;
            }
        }

        public void SyncMenuTheme(string themeId)
        {
            if (MenuRenderer == null || TrayMenu == null) return;
            UiPalette p = UiPalette.FromTheme(themeId);
            MenuRenderer.SetPalette(p);
            TrayMenu.BackColor = p.Card;
            TrayMenu.ForeColor = p.Text;
            TrayMenu.Invalidate();
        }

        public void ShowMainWindow()
        {
            StatusWin.RefreshInfo();
            StatusWin.SyncDemoUi();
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
}
