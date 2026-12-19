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
    // ==================== SYSTEM TRAY & THEME-MATCHED STATUS WINDOW ====================
    class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_PRIOR = 0x21; // Page Up (RePag)
        private const uint VK_NEXT = 0x22;  // Page Down (AvPag)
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

    internal struct UiPalette
    {
        public string Id;
        public string DisplayName;
        public Color Bg;
        public Color Card;
        public Color Input;
        public Color Border;
        public Color Accent;
        public Color Accent2;
        public Color AccentText;
        public Color Text;
        public Color Muted;
        public Color BtnBg;
        public Color BtnHover;
        public Color DangerBg;
        public Color DangerBorder;
        public Color DangerText;

        public static UiPalette FromTheme(string themeId)
        {
            UiPalette p = new UiPalette();
            string id = (themeId ?? "oled").Trim().ToLowerInvariant();
            if (id == "amber")
            {
                p.Id = "amber";
                p.DisplayName = "CYBER AMBER";
                p.Bg = Color.FromArgb(14, 11, 7);          // #0E0B07
                p.Card = Color.FromArgb(27, 21, 14);       // #1B150E
                p.Input = Color.FromArgb(19, 15, 10);
                p.Border = Color.FromArgb(58, 44, 27);     // #3A2C1B
                p.Accent = Color.FromArgb(245, 158, 11);   // #F59E0B
                p.Accent2 = Color.FromArgb(251, 191, 36);  // #FBBF24
                p.AccentText = Color.FromArgb(20, 13, 3);
                p.Text = Color.FromArgb(247, 240, 228);
                p.Muted = Color.FromArgb(182, 162, 132);
                p.BtnBg = Color.FromArgb(38, 29, 18);
                p.BtnHover = Color.FromArgb(52, 40, 24);
                p.DangerBg = Color.FromArgb(58, 22, 20);
                p.DangerBorder = Color.FromArgb(150, 52, 44);
                p.DangerText = Color.FromArgb(255, 130, 118);
            }
            else if (id == "crimson")
            {
                p.Id = "crimson";
                p.DisplayName = "CRIMSON CARBON";
                p.Bg = Color.FromArgb(16, 9, 11);          // #10090B
                p.Card = Color.FromArgb(29, 17, 21);       // #1D1115
                p.Input = Color.FromArgb(21, 12, 15);
                p.Border = Color.FromArgb(59, 31, 39);     // #3B1F27
                p.Accent = Color.FromArgb(255, 61, 87);    // #FF3D57
                p.Accent2 = Color.FromArgb(251, 113, 133); // #FB7185
                p.AccentText = Color.FromArgb(26, 6, 10);
                p.Text = Color.FromArgb(248, 236, 240);
                p.Muted = Color.FromArgb(190, 156, 166);
                p.BtnBg = Color.FromArgb(42, 22, 28);
                p.BtnHover = Color.FromArgb(58, 30, 38);
                p.DangerBg = Color.FromArgb(64, 18, 26);
                p.DangerBorder = Color.FromArgb(165, 42, 62);
                p.DangerText = Color.FromArgb(255, 132, 150);
            }
            else
            {
                p.Id = "oled";
                p.DisplayName = "OLED NEON";
                p.Bg = Color.FromArgb(9, 13, 22);          // #090D16
                p.Card = Color.FromArgb(17, 24, 39);       // #111827
                p.Input = Color.FromArgb(12, 18, 30);
                p.Border = Color.FromArgb(31, 41, 55);     // #1F2937
                p.Accent = Color.FromArgb(0, 229, 255);    // #00E5FF
                p.Accent2 = Color.FromArgb(0, 230, 118);   // #00E676
                p.AccentText = Color.FromArgb(6, 16, 24);
                p.Text = Color.FromArgb(238, 243, 251);
                p.Muted = Color.FromArgb(152, 168, 194);
                p.BtnBg = Color.FromArgb(25, 35, 54);
                p.BtnHover = Color.FromArgb(34, 48, 72);
                p.DangerBg = Color.FromArgb(58, 20, 28);
                p.DangerBorder = Color.FromArgb(148, 42, 58);
                p.DangerText = Color.FromArgb(255, 118, 134);
            }
            return p;
        }
    }

    internal class CardPanel : Panel
    {
        public Color BorderColor = Color.FromArgb(31, 41, 55);
        public int BorderThickness = 1;

        public CardPanel()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(BorderColor, BorderThickness))
            {
                int off = BorderThickness > 1 ? 1 : 0;
                e.Graphics.DrawRectangle(pen, off, off, this.Width - 1 - off * 2, this.Height - 1 - off * 2);
            }
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        private UiPalette P;
        public DarkColorTable(UiPalette p) { P = p; }
        public void SetPalette(UiPalette p) { P = p; }

        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.Accent; } }
        public override Color MenuItemSelected { get { return P.BtnHover; } }
        public override Color MenuStripGradientBegin { get { return P.Card; } }
        public override Color MenuStripGradientEnd { get { return P.Card; } }
        public override Color ToolStripDropDownBackground { get { return P.Card; } }
        public override Color ImageMarginGradientBegin { get { return P.Card; } }
        public override Color ImageMarginGradientMiddle { get { return P.Card; } }
        public override Color ImageMarginGradientEnd { get { return P.Card; } }
        public override Color SeparatorDark { get { return P.Border; } }
        public override Color SeparatorLight { get { return P.Border; } }
        public override Color CheckBackground { get { return P.BtnBg; } }
        public override Color CheckSelectedBackground { get { return P.BtnHover; } }
        public override Color CheckPressedBackground { get { return P.Accent; } }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private UiPalette P;
        private DarkColorTable Table;

        public DarkMenuRenderer(DarkColorTable table, UiPalette p) : base(table)
        {
            Table = table;
            P = p;
        }

        public void SetPalette(UiPalette p)
        {
            P = p;
            Table.SetPalette(p);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = P.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            r.Inflate(-2, -2);
            using (SolidBrush b = new SolidBrush(P.Accent))
            {
                e.Graphics.FillRectangle(b, r);
            }
            using (Pen pen = new Pen(P.AccentText, 2f))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawLine(pen, r.Left + 3, r.Top + r.Height / 2, r.Left + r.Width / 2 - 1, r.Bottom - 4);
                e.Graphics.DrawLine(pen, r.Left + r.Width / 2 - 1, r.Bottom - 4, r.Right - 3, r.Top + 4);
            }
        }
    }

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

    class StatusForm : Form
    {
        private MonitorAppContext Ctx;
        private UiPalette Palette;

        // Chrome & custom navigation (DPI-proof, never clips tabs)
        private Panel TopAccentBar;
        private Label HeaderTitleLbl;
        private Label HeaderSubLbl;
        private Label ThemeBadgeLbl;
        private Label DemoBadgeLbl;

        private CardPanel NavStripPanel;
        private Button[] TopTabButtons;
        private Panel[] TopTabLines;
        private Panel ContentHostPanel;
        private Panel[] TopTabPanels;
        private int ActiveTopTab = 0;

        // Personalizacion sub-navigation
        private CardPanel SubNavPanel;
        private Button SubTabWeatherBtn;
        private Button SubTabDeckBtn;
        private Panel SubWeatherFootballPanel;
        private Panel SubDeckRulesPanel;
        private int ActiveSubTab = 0;

        // Theme tracking collections
        private List<CardPanel> Cards = new List<CardPanel>();
        private List<CardPanel> AccentCards = new List<CardPanel>();
        private List<Label> HeadingLabels = new List<Label>();
        private List<Label> MutedLabels = new List<Label>();
        private List<Label> BodyLabels = new List<Label>();
        private List<CheckBox> StyledChecks = new List<CheckBox>();
        private List<Button> SecondaryButtons = new List<Button>();
        private List<Button> PrimaryButtons = new List<Button>();
        private List<Button> DangerButtons = new List<Button>();
        private List<Control> InputControls = new List<Control>();
        private List<Panel> InputBorders = new List<Panel>();

        // Tab 1: Estado y Conexion
        private TextBox UrlBox;
        private Label StatusLabel;
        private ComboBox ThemeCombo;
        private CheckBox StartupCheck;
        private CheckBox AutoUsbCheck;
        private NumericUpDown SleepSecInput;
        private Button ReapplyUsbBtn;

        // Tab 2 -> Sub-tab 1: Clima y Futbol
        private CheckBox WeatherAutoCheck;
        private TextBox CitySearchBox;
        private Button CitySearchBtn;
        private Button SaveWeatherBtn;
        private ComboBox CityResultsCombo;
        private Label WeatherFeedbackLbl;
        private CheckedListBox TeamsCheckedList;
        private TextBox ExtraTeamsBox;
        private Button SaveTeamsBtn;
        private Label TeamsFeedbackLbl;

        // Tab 2 -> Sub-tab 2: Botonera y Reglas
        private List<AppConfig.CustomButtonConfig> WorkingButtons = new List<AppConfig.CustomButtonConfig>();
        private ListBox ButtonsListBox;
        private Button BtnMoveUp;
        private Button BtnMoveDown;
        private Button BtnAdd;
        private Button BtnDelete;
        private Button BtnRestoreDefaults;
        private Button BtnSaveDeck;
        private CheckBox BtnEnabledCheck;
        private TextBox BtnLabelBox;
        private ComboBox BtnKindCombo;
        private ComboBox BtnMonitorCombo;
        private Label BtnTargetLbl;
        private TextBox BtnTargetBox;
        private Button BtnBrowse;
        private Button BtnConfigureFree;
        private Label DeckFeedbackLbl;
        private CheckBox RuleStremioAudioCheck;
        private Button RuleStremioAudioRemoveBtn;
        private CheckBox RuleStremioMon2Check;
        private Button RuleStremioMon2RemoveBtn;
        private CheckBox RuleSwgohEaCheck;
        private Button RuleSwgohEaRemoveBtn;
        private Label RulesFeedbackLbl;
        private bool SuppressBtnEdit = false;
        private bool SuppressRuleEvents = false;

        // Tab 3: Simulador Demo
        private CheckBox DemoModeCheck;
        private Button DemoGoalBtn;
        private Button DemoYellowBtn;
        private Button DemoRedBtn;
        private Button DemoFinalBtn;
        private Button DemoGameEndBtn;
        private Label DemoFeedbackLbl;
        private bool SuppressDemoEvent = false;

        // Footer
        private Button CopyBtn;
        private Button HideBtn;
        private Button ExitBtn;

        private System.Windows.Forms.Timer RefreshTimer;
        private string PrimaryUrl = "";
        private string SelectedCityName = "";
        private string SelectedCityLat = "";
        private string SelectedCityLon = "";

        private static readonly string[] PresetTeams = new string[]
        {
            "Boca Juniors",
            "San Martín de Tucumán",
            "Argentina",
            "River Plate",
            "Independiente",
            "Racing Club",
            "San Lorenzo",
            "Atlético Tucumán",
            "Real Madrid",
            "Barcelona",
            "Inter Miami",
            "Brasil",
            "España"
        };

        public StatusForm(Icon icon, MonitorAppContext ctx)
        {
            Ctx = ctx;
            Palette = UiPalette.FromTheme(Program.CurrentTheme);
            SelectedCityName = AppConfig.WeatherCity;
            SelectedCityLat = AppConfig.WeatherLat;
            SelectedCityLon = AppConfig.WeatherLon;

            this.Icon = icon;
            this.Text = "PCMonitor — Panel de Control";
            this.ClientSize = new Size(620, 562);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;
            this.Font = new Font("Segoe UI", 9.0f);
            this.DoubleBuffered = true;

            BuildHeader();
            BuildNavigation();

            BuildTabConnection(TopTabPanels[0]);
            BuildTabCustomization(TopTabPanels[1]);
            BuildTabDemo(TopTabPanels[2]);
            BuildFooter();

            LoadButtonsFromConfig();
            LoadRulesFromConfig();
            LoadTeamsUi();
            SelectTopTab(0);
            SelectSubTab(0);
            ApplyFormTheme(Program.CurrentTheme);
            SyncDemoUi();

            RefreshTimer = new System.Windows.Forms.Timer();
            RefreshTimer.Interval = 2000;
            RefreshTimer.Tick += delegate
            {
                if (this.Visible)
                {
                    RefreshInfo();
                    SyncDemoUi();
                }
            };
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

        private void BuildHeader()
        {
            TopAccentBar = new Panel();
            TopAccentBar.Location = new Point(0, 0);
            TopAccentBar.Size = new Size(620, 3);
            this.Controls.Add(TopAccentBar);

            HeaderTitleLbl = new Label();
            HeaderTitleLbl.Text = "PCMonitor";
            HeaderTitleLbl.Font = new Font("Segoe UI", 15.5f, FontStyle.Bold);
            HeaderTitleLbl.Location = new Point(16, 12);
            HeaderTitleLbl.AutoSize = true;
            this.Controls.Add(HeaderTitleLbl);

            HeaderSubLbl = new Label();
            HeaderSubLbl.Text = "Panel de Control";
            HeaderSubLbl.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);
            HeaderSubLbl.Location = new Point(132, 18);
            HeaderSubLbl.AutoSize = true;
            this.Controls.Add(HeaderSubLbl);

            DemoBadgeLbl = new Label();
            DemoBadgeLbl.Text = "DEMO ACTIVO";
            DemoBadgeLbl.Font = new Font("Segoe UI", 7.8f, FontStyle.Bold);
            DemoBadgeLbl.TextAlign = ContentAlignment.MiddleCenter;
            DemoBadgeLbl.Location = new Point(392, 17);
            DemoBadgeLbl.Size = new Size(92, 22);
            DemoBadgeLbl.Visible = false;
            this.Controls.Add(DemoBadgeLbl);

            ThemeBadgeLbl = new Label();
            ThemeBadgeLbl.Text = Palette.DisplayName;
            ThemeBadgeLbl.Font = new Font("Segoe UI", 7.8f, FontStyle.Bold);
            ThemeBadgeLbl.TextAlign = ContentAlignment.MiddleCenter;
            ThemeBadgeLbl.Location = new Point(492, 17);
            ThemeBadgeLbl.Size = new Size(114, 22);
            this.Controls.Add(ThemeBadgeLbl);
        }

        private void BuildNavigation()
        {
            NavStripPanel = new CardPanel();
            NavStripPanel.Location = new Point(14, 58);
            NavStripPanel.Size = new Size(592, 36);
            NavStripPanel.BorderThickness = 1;
            this.Controls.Add(NavStripPanel);

            string[] titles = new string[] { "Estado y Conexión", "Personalización", "Simulador Demo" };
            int[] widths = new int[] { 196, 198, 196 };
            TopTabButtons = new Button[3];
            TopTabLines = new Panel[3];
            TopTabPanels = new Panel[3];

            ContentHostPanel = new Panel();
            ContentHostPanel.Location = new Point(14, 98);
            ContentHostPanel.Size = new Size(592, 404);
            this.Controls.Add(ContentHostPanel);

            int curX = 1;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button btn = new Button();
                btn.Text = titles[i];
                btn.FlatStyle = FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 0;
                btn.Cursor = Cursors.Hand;
                btn.UseVisualStyleBackColor = false;
                btn.Location = new Point(curX, 1);
                btn.Size = new Size(widths[i], 31);
                btn.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
                btn.Click += delegate { SelectTopTab(idx); };
                NavStripPanel.Controls.Add(btn);
                TopTabButtons[i] = btn;

                Panel line = new Panel();
                line.Location = new Point(curX, 32);
                line.Size = new Size(widths[i], 3);
                NavStripPanel.Controls.Add(line);
                TopTabLines[i] = line;

                Panel page = new Panel();
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                ContentHostPanel.Controls.Add(page);
                TopTabPanels[i] = page;

                curX += widths[i];
            }
        }

        private void SelectTopTab(int index)
        {
            ActiveTopTab = index;
            for (int i = 0; i < TopTabPanels.Length; i++)
            {
                TopTabPanels[i].Visible = (i == index);
            }
            UpdateNavColors();
        }

        private void SelectSubTab(int index)
        {
            ActiveSubTab = index;
            if (SubWeatherFootballPanel != null) SubWeatherFootballPanel.Visible = (index == 0);
            if (SubDeckRulesPanel != null) SubDeckRulesPanel.Visible = (index == 1);
            UpdateSubNavColors();
        }

        private void UpdateNavColors()
        {
            if (NavStripPanel != null)
            {
                NavStripPanel.BackColor = Palette.Card;
                NavStripPanel.BorderColor = Palette.Border;
                NavStripPanel.Invalidate();
            }
            if (ContentHostPanel != null)
            {
                ContentHostPanel.BackColor = Palette.Bg;
            }
            if (TopTabButtons == null) return;
            for (int i = 0; i < TopTabButtons.Length; i++)
            {
                bool active = (i == ActiveTopTab);
                TopTabButtons[i].BackColor = active ? Palette.Bg : Palette.Card;
                TopTabButtons[i].ForeColor = active ? Palette.Accent : Palette.Muted;
                TopTabButtons[i].FlatAppearance.MouseOverBackColor = active ? Palette.Bg : Palette.BtnHover;
                TopTabButtons[i].Font = new Font("Segoe UI", 9.2f, active ? FontStyle.Bold : FontStyle.Regular);
                TopTabLines[i].BackColor = active ? Palette.Accent : Palette.Border;
                if (TopTabPanels[i] != null) TopTabPanels[i].BackColor = Palette.Bg;
            }
        }

        private void UpdateSubNavColors()
        {
            if (SubNavPanel != null)
            {
                SubNavPanel.BackColor = Palette.Card;
                SubNavPanel.BorderColor = Palette.Border;
                SubNavPanel.Invalidate();
            }
            if (SubTabWeatherBtn != null)
            {
                bool a0 = (ActiveSubTab == 0);
                SubTabWeatherBtn.BackColor = a0 ? Palette.Accent : Palette.Card;
                SubTabWeatherBtn.ForeColor = a0 ? Palette.AccentText : Palette.Muted;
                SubTabWeatherBtn.FlatAppearance.MouseOverBackColor = a0 ? Palette.Accent2 : Palette.BtnHover;
                SubTabWeatherBtn.Font = new Font("Segoe UI", 8.8f, a0 ? FontStyle.Bold : FontStyle.Regular);
            }
            if (SubTabDeckBtn != null)
            {
                bool a1 = (ActiveSubTab == 1);
                SubTabDeckBtn.BackColor = a1 ? Palette.Accent : Palette.Card;
                SubTabDeckBtn.ForeColor = a1 ? Palette.AccentText : Palette.Muted;
                SubTabDeckBtn.FlatAppearance.MouseOverBackColor = a1 ? Palette.Accent2 : Palette.BtnHover;
                SubTabDeckBtn.Font = new Font("Segoe UI", 8.8f, a1 ? FontStyle.Bold : FontStyle.Regular);
            }
            if (SubWeatherFootballPanel != null) SubWeatherFootballPanel.BackColor = Palette.Bg;
            if (SubDeckRulesPanel != null) SubDeckRulesPanel.BackColor = Palette.Bg;
        }

        private CardPanel MakeCard(Control parent, int x, int y, int w, int h, string heading, bool accentBorder)
        {
            CardPanel card = new CardPanel();
            card.Location = new Point(x, y);
            card.Size = new Size(w, h);
            card.BorderThickness = accentBorder ? 2 : 1;
            parent.Controls.Add(card);
            if (accentBorder) AccentCards.Add(card);
            else Cards.Add(card);

            if (!string.IsNullOrEmpty(heading))
            {
                Label hdr = new Label();
                hdr.Text = heading;
                hdr.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                hdr.Location = new Point(14, 8);
                hdr.AutoSize = true;
                card.Controls.Add(hdr);
                HeadingLabels.Add(hdr);
            }
            return card;
        }

        private Label MakeMutedLabel(Control parent, string text, int x, int y, int w, int h)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Segoe UI", 8.4f, FontStyle.Regular);
            lbl.Location = new Point(x, y);
            if (w > 0 && h > 0) lbl.Size = new Size(w, h);
            else lbl.AutoSize = true;
            parent.Controls.Add(lbl);
            MutedLabels.Add(lbl);
            return lbl;
        }

        private Label MakeBodyLabel(Control parent, string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            lbl.Location = new Point(x, y);
            lbl.AutoSize = true;
            parent.Controls.Add(lbl);
            BodyLabels.Add(lbl);
            return lbl;
        }

        private CheckBox MakeCheck(Control parent, string text, int x, int y, int w)
        {
            CheckBox cb = new CheckBox();
            cb.Text = text;
            cb.Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            cb.Location = new Point(x, y);
            if (w > 0) cb.Size = new Size(w, 22);
            else cb.AutoSize = true;
            parent.Controls.Add(cb);
            StyledChecks.Add(cb);
            return cb;
        }

        private Button MakeButton(Control parent, string text, int x, int y, int w, int h, string style)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.FlatStyle = FlatStyle.Flat;
            btn.Cursor = Cursors.Hand;
            btn.Location = new Point(x, y);
            btn.Size = new Size(w, h);
            btn.UseVisualStyleBackColor = false;
            if (style == "primary")
            {
                btn.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                btn.FlatAppearance.BorderSize = 0;
                PrimaryButtons.Add(btn);
            }
            else if (style == "danger")
            {
                btn.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                btn.FlatAppearance.BorderSize = 1;
                DangerButtons.Add(btn);
            }
            else
            {
                btn.Font = new Font("Segoe UI", 8.6f, FontStyle.Regular);
                btn.FlatAppearance.BorderSize = 1;
                SecondaryButtons.Add(btn);
            }
            parent.Controls.Add(btn);
            return btn;
        }

        private void AttachDarkCombo(ComboBox cb)
        {
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = 20;
            cb.FlatStyle = FlatStyle.Flat;
            cb.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected ? Palette.BtnHover : Palette.Input;
                Color fg = selected ? Palette.Accent : Palette.Text;
                using (SolidBrush br = new SolidBrush(bg))
                {
                    e.Graphics.FillRectangle(br, e.Bounds);
                }
                object item = cb.Items[e.Index];
                string txt = item != null ? item.ToString() : "";
                TextRenderer.DrawText(
                    e.Graphics,
                    txt,
                    cb.Font,
                    new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height),
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                );
            };
            InputControls.Add(cb);
        }

        // ==================== TAB 1: ESTADO Y CONEXION ====================
        private void BuildTabConnection(Panel tab)
        {
            CardPanel connCard = MakeCard(tab, 12, 10, 568, 150, "CONEXIÓN DEL SERVIDOR", false);
            MakeMutedLabel(connCard, "Dirección del servidor (IP fija USB vía ADB primero):", 14, 32, 540, 18);

            Panel urlWrap = new Panel();
            urlWrap.Location = new Point(14, 52);
            urlWrap.Size = new Size(540, 66);
            urlWrap.Padding = new Padding(1);
            connCard.Controls.Add(urlWrap);
            InputBorders.Add(urlWrap);

            UrlBox = new TextBox();
            UrlBox.Multiline = true;
            UrlBox.ReadOnly = true;
            UrlBox.BorderStyle = BorderStyle.None;
            UrlBox.Font = new Font("Consolas", 9.8f, FontStyle.Bold);
            UrlBox.Dock = DockStyle.Fill;
            urlWrap.Controls.Add(UrlBox);

            StatusLabel = MakeMutedLabel(connCard, "Iniciando...", 14, 123, 540, 20);

            CardPanel sysCard = MakeCard(tab, 12, 172, 568, 220, "TEMA VISUAL Y SISTEMA", false);

            MakeBodyLabel(sysCard, "Tema (PC y celular):", 14, 42);
            ThemeCombo = new ComboBox();
            ThemeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            ThemeCombo.Location = new Point(172, 38);
            ThemeCombo.Size = new Size(382, 26);
            ThemeCombo.Items.Add("OLED Neon (Original)");
            ThemeCombo.Items.Add("Cyber Amber (Carbono & Ámbar)");
            ThemeCombo.Items.Add("Crimson Carbon (Rojo & Grafito)");
            if (Program.CurrentTheme == "amber") ThemeCombo.SelectedIndex = 1;
            else if (Program.CurrentTheme == "crimson") ThemeCombo.SelectedIndex = 2;
            else ThemeCombo.SelectedIndex = 0;
            AttachDarkCombo(ThemeCombo);
            ThemeCombo.SelectedIndexChanged += delegate
            {
                string nextTheme = "oled";
                if (ThemeCombo.SelectedIndex == 1) nextTheme = "amber";
                else if (ThemeCombo.SelectedIndex == 2) nextTheme = "crimson";
                Program.SetTheme(nextTheme);
                ApplyFormTheme(nextTheme);
            };
            sysCard.Controls.Add(ThemeCombo);

            StartupCheck = MakeCheck(sysCard, "Iniciar con Windows (minimizado en iconos ocultos)", 14, 78, 520);
            StartupCheck.Checked = Program.IsStartupEnabled();
            StartupCheck.CheckedChanged += delegate
            {
                Program.SetStartupEnabled(StartupCheck.Checked);
                Ctx.SyncStartupMenu();
            };

            AutoUsbCheck = MakeCheck(sysCard, "Detectar celular USB (IP fija ADB + encender pantalla)", 14, 106, 520);
            AutoUsbCheck.Checked = AppConfig.AutoUsbAdb;
            AutoUsbCheck.CheckedChanged += delegate
            {
                AppConfig.AutoUsbAdb = AutoUsbCheck.Checked;
                AppConfig.Save(Program.BaseDir);
                if (AutoUsbCheck.Checked) UsbPhoneWatcher.ForceReapplyNow();
                RefreshInfo();
            };

            MakeBodyLabel(sysCard, "Apagar pantalla al desconectar USB (seg):", 14, 140);
            SleepSecInput = new NumericUpDown();
            SleepSecInput.Minimum = 5;
            SleepSecInput.Maximum = 300;
            SleepSecInput.Value = Math.Max(5, Math.Min(300, AppConfig.DisconnectSleepSeconds));
            SleepSecInput.BorderStyle = BorderStyle.FixedSingle;
            SleepSecInput.Location = new Point(292, 137);
            SleepSecInput.Size = new Size(76, 24);
            SleepSecInput.ValueChanged += delegate
            {
                AppConfig.DisconnectSleepSeconds = (int)SleepSecInput.Value;
                AppConfig.Save(Program.BaseDir);
            };
            sysCard.Controls.Add(SleepSecInput);
            InputControls.Add(SleepSecInput);

            ReapplyUsbBtn = MakeButton(sysCard, "Forzar IP fija USB (ADB)", 14, 174, 210, 32, "secondary");
            ReapplyUsbBtn.Click += delegate
            {
                UsbPhoneWatcher.ForceReapplyNow();
                RefreshInfo();
            };
        }

        // ==================== TAB 2: PERSONALIZACION (SUB-TABS) ====================
        private void BuildTabCustomization(Panel tab)
        {
            SubNavPanel = new CardPanel();
            SubNavPanel.Location = new Point(12, 8);
            SubNavPanel.Size = new Size(568, 30);
            SubNavPanel.BorderThickness = 1;
            tab.Controls.Add(SubNavPanel);

            SubTabWeatherBtn = new Button();
            SubTabWeatherBtn.Text = "Clima y Fútbol";
            SubTabWeatherBtn.FlatStyle = FlatStyle.Flat;
            SubTabWeatherBtn.FlatAppearance.BorderSize = 0;
            SubTabWeatherBtn.Cursor = Cursors.Hand;
            SubTabWeatherBtn.UseVisualStyleBackColor = false;
            SubTabWeatherBtn.Location = new Point(1, 1);
            SubTabWeatherBtn.Size = new Size(283, 28);
            SubTabWeatherBtn.Click += delegate { SelectSubTab(0); };
            SubNavPanel.Controls.Add(SubTabWeatherBtn);

            SubTabDeckBtn = new Button();
            SubTabDeckBtn.Text = "Botonera y Reglas";
            SubTabDeckBtn.FlatStyle = FlatStyle.Flat;
            SubTabDeckBtn.FlatAppearance.BorderSize = 0;
            SubTabDeckBtn.Cursor = Cursors.Hand;
            SubTabDeckBtn.UseVisualStyleBackColor = false;
            SubTabDeckBtn.Location = new Point(284, 1);
            SubTabDeckBtn.Size = new Size(283, 28);
            SubTabDeckBtn.Click += delegate { SelectSubTab(1); };
            SubNavPanel.Controls.Add(SubTabDeckBtn);

            SubWeatherFootballPanel = new Panel();
            SubWeatherFootballPanel.Location = new Point(0, 42);
            SubWeatherFootballPanel.Size = new Size(592, 362);
            tab.Controls.Add(SubWeatherFootballPanel);

            SubDeckRulesPanel = new Panel();
            SubDeckRulesPanel.Location = new Point(0, 42);
            SubDeckRulesPanel.Size = new Size(592, 362);
            SubDeckRulesPanel.Visible = false;
            tab.Controls.Add(SubDeckRulesPanel);

            BuildSubWeatherAndFootball(SubWeatherFootballPanel);
            BuildSubDeckAndRules(SubDeckRulesPanel);
        }

        private void BuildSubWeatherAndFootball(Panel panel)
        {
            CardPanel weatherCard = MakeCard(panel, 12, 4, 568, 150, "CLIMA — CIUDAD", false);

            WeatherAutoCheck = MakeCheck(weatherCard, "Detectar ciudad automáticamente por IP", 14, 30, 420);
            WeatherAutoCheck.Checked = AppConfig.WeatherAuto;

            CitySearchBox = new TextBox();
            CitySearchBox.BorderStyle = BorderStyle.FixedSingle;
            CitySearchBox.Location = new Point(14, 56);
            CitySearchBox.Size = new Size(346, 24);
            CitySearchBox.Text = AppConfig.WeatherCity;
            weatherCard.Controls.Add(CitySearchBox);
            InputControls.Add(CitySearchBox);

            CitySearchBtn = MakeButton(weatherCard, "Buscar", 368, 55, 88, 26, "secondary");
            SaveWeatherBtn = MakeButton(weatherCard, "Guardar", 462, 55, 92, 26, "primary");

            CityResultsCombo = new ComboBox();
            CityResultsCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            CityResultsCombo.Location = new Point(14, 89);
            CityResultsCombo.Size = new Size(540, 25);
            AttachDarkCombo(CityResultsCombo);
            CityResultsCombo.SelectedIndexChanged += delegate
            {
                WidgetManager.CityOption opt = CityResultsCombo.SelectedItem as WidgetManager.CityOption;
                if (opt != null)
                {
                    SelectedCityName = opt.Name;
                    SelectedCityLat = opt.Lat;
                    SelectedCityLon = opt.Lon;
                    WeatherAutoCheck.Checked = false;
                }
            };
            weatherCard.Controls.Add(CityResultsCombo);

            WeatherFeedbackLbl = MakeMutedLabel(
                weatherCard,
                AppConfig.WeatherAuto ? "Modo actual: Automático por IP" : ("Ciudad guardada: " + AppConfig.WeatherCity),
                14, 121, 540, 18
            );

            WeatherAutoCheck.CheckedChanged += delegate
            {
                bool manual = !WeatherAutoCheck.Checked;
                CitySearchBox.Enabled = manual;
                CitySearchBtn.Enabled = manual;
                CityResultsCombo.Enabled = manual;
            };
            CitySearchBox.Enabled = !AppConfig.WeatherAuto;
            CitySearchBtn.Enabled = !AppConfig.WeatherAuto;
            CityResultsCombo.Enabled = !AppConfig.WeatherAuto;

            CitySearchBtn.Click += delegate
            {
                string q = CitySearchBox.Text.Trim();
                if (q.Length < 2)
                {
                    WeatherFeedbackLbl.Text = "Escribí al menos 2 letras para buscar.";
                    return;
                }
                CitySearchBtn.Enabled = false;
                WeatherFeedbackLbl.Text = "Buscando '" + q + "'...";
                ThreadPool.QueueUserWorkItem(delegate
                {
                    List<WidgetManager.CityOption> results = WidgetManager.SearchCities(q);
                    if (this.IsDisposed) return;
                    try
                    {
                        this.BeginInvoke(new MethodInvoker(delegate
                        {
                            CitySearchBtn.Enabled = !WeatherAutoCheck.Checked;
                            CityResultsCombo.Items.Clear();
                            for (int i = 0; i < results.Count; i++) CityResultsCombo.Items.Add(results[i]);
                            if (results.Count > 0)
                            {
                                CityResultsCombo.SelectedIndex = 0;
                                WeatherFeedbackLbl.Text = results.Count + " resultados. Elegí uno y tocá Guardar.";
                            }
                            else
                            {
                                WeatherFeedbackLbl.Text = "No se encontraron ciudades para '" + q + "'.";
                            }
                        }));
                    }
                    catch { }
                });
            };

            SaveWeatherBtn.Click += delegate
            {
                AppConfig.WeatherAuto = WeatherAutoCheck.Checked;
                if (!AppConfig.WeatherAuto)
                {
                    WidgetManager.CityOption opt = CityResultsCombo.SelectedItem as WidgetManager.CityOption;
                    if (opt != null)
                    {
                        SelectedCityName = opt.Name;
                        SelectedCityLat = opt.Lat;
                        SelectedCityLon = opt.Lon;
                    }
                    if (!string.IsNullOrEmpty(SelectedCityName))
                    {
                        AppConfig.WeatherCity = SelectedCityName;
                        AppConfig.WeatherLat = SelectedCityLat;
                        AppConfig.WeatherLon = SelectedCityLon;
                    }
                }
                AppConfig.Save(Program.BaseDir);
                WidgetManager.ForceWeatherRefresh();
                Program.InvalidateStatsCache();
                WeatherFeedbackLbl.Text = AppConfig.WeatherAuto ? "Guardado: Automático por IP (actualizando...)" : ("Guardado: " + AppConfig.WeatherCity + " (actualizando...)");
            };

            CardPanel footballCard = MakeCard(panel, 12, 162, 568, 194, "FÚTBOL — EQUIPOS EN \"LOS MÁS GRANDES\"", false);

            Panel teamsWrap = new Panel();
            teamsWrap.Location = new Point(14, 30);
            teamsWrap.Size = new Size(540, 88);
            teamsWrap.Padding = new Padding(1);
            footballCard.Controls.Add(teamsWrap);
            InputBorders.Add(teamsWrap);

            TeamsCheckedList = new CheckedListBox();
            TeamsCheckedList.CheckOnClick = true;
            TeamsCheckedList.MultiColumn = true;
            TeamsCheckedList.ColumnWidth = 256;
            TeamsCheckedList.BorderStyle = BorderStyle.None;
            TeamsCheckedList.Dock = DockStyle.Fill;
            teamsWrap.Controls.Add(TeamsCheckedList);

            MakeMutedLabel(footballCard, "Otros equipos (separados por coma):", 14, 124, 400, 16);

            ExtraTeamsBox = new TextBox();
            ExtraTeamsBox.BorderStyle = BorderStyle.FixedSingle;
            ExtraTeamsBox.Location = new Point(14, 141);
            ExtraTeamsBox.Size = new Size(396, 24);
            footballCard.Controls.Add(ExtraTeamsBox);
            InputControls.Add(ExtraTeamsBox);

            SaveTeamsBtn = MakeButton(footballCard, "Guardar equipos", 418, 140, 136, 26, "primary");
            TeamsFeedbackLbl = MakeMutedLabel(footballCard, "", 14, 169, 540, 18);

            SaveTeamsBtn.Click += delegate
            {
                List<string> selected = new List<string>();
                for (int i = 0; i < TeamsCheckedList.CheckedItems.Count; i++)
                {
                    string name = TeamsCheckedList.CheckedItems[i].ToString().Trim();
                    if (name.Length > 0) selected.Add(name);
                }
                string extraRaw = ExtraTeamsBox.Text ?? "";
                string[] extras = extraRaw.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < extras.Length; i++)
                {
                    string name = extras[i].Trim();
                    if (name.Length == 0) continue;
                    bool dup = false;
                    for (int j = 0; j < selected.Count; j++)
                    {
                        if (string.Equals(selected[j], name, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
                    }
                    if (!dup) selected.Add(name);
                }
                AppConfig.FavoriteTeams = string.Join(",", selected.ToArray());
                AppConfig.Save(Program.BaseDir);
                Program.InvalidateStatsCache();
                TeamsFeedbackLbl.Text = "Guardado (" + selected.Count + " equipo" + (selected.Count == 1 ? "" : "s") + "). Se actualiza en el celular.";
            };
        }

        private void BuildSubDeckAndRules(Panel panel)
        {
            CardPanel deckCard = MakeCard(panel, 12, 4, 568, 230, "BOTONES DE PANTALLA 2", false);
            DeckFeedbackLbl = MakeMutedLabel(deckCard, "Marcá la casilla para activar/desactivar", 266, 9, 288, 16);
            DeckFeedbackLbl.TextAlign = ContentAlignment.TopRight;

            Panel listFrame = new Panel();
            listFrame.Location = new Point(12, 28);
            listFrame.Size = new Size(300, 154);
            listFrame.Padding = new Padding(1);
            deckCard.Controls.Add(listFrame);
            InputBorders.Add(listFrame);

            ButtonsListBox = new ListBox();
            ButtonsListBox.Dock = DockStyle.Fill;
            ButtonsListBox.BorderStyle = BorderStyle.None;
            ButtonsListBox.DrawMode = DrawMode.OwnerDrawFixed;
            ButtonsListBox.ItemHeight = 25;
            ButtonsListBox.IntegralHeight = false;
            ButtonsListBox.DrawItem += ButtonsListBox_DrawItem;
            ButtonsListBox.SelectedIndexChanged += delegate { LoadSelectedButtonIntoEditor(); };
            ButtonsListBox.MouseDown += ButtonsListBox_MouseDown;
            listFrame.Controls.Add(ButtonsListBox);

            BtnMoveUp = MakeButton(deckCard, "Subir", 12, 190, 62, 29, "secondary");
            BtnMoveUp.Click += delegate { MoveSelectedButton(-1); };

            BtnMoveDown = MakeButton(deckCard, "Bajar", 78, 190, 62, 29, "secondary");
            BtnMoveDown.Click += delegate { MoveSelectedButton(1); };

            BtnAdd = MakeButton(deckCard, "+ Agregar botón", 144, 190, 102, 29, "secondary");
            BtnAdd.Click += delegate { AddCustomButton(); };

            BtnDelete = MakeButton(deckCard, "Eliminar", 250, 190, 62, 29, "danger");
            BtnDelete.Click += delegate { DeleteSelectedButton(); };

            // Right-side editor
            BtnEnabledCheck = MakeCheck(deckCard, "Habilitado en el celular", 326, 26, 224);
            BtnEnabledCheck.CheckedChanged += delegate { ApplyEditorToSelected(); };

            MakeMutedLabel(deckCard, "Etiqueta:", 326, 50, 120, 15);
            BtnLabelBox = new TextBox();
            BtnLabelBox.BorderStyle = BorderStyle.FixedSingle;
            BtnLabelBox.Location = new Point(326, 66);
            BtnLabelBox.Size = new Size(228, 22);
            BtnLabelBox.TextChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnLabelBox);
            InputControls.Add(BtnLabelBox);

            MakeMutedLabel(deckCard, "Tipo:", 326, 92, 100, 15);
            BtnKindCombo = new ComboBox();
            BtnKindCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            BtnKindCombo.Location = new Point(326, 108);
            BtnKindCombo.Size = new Size(122, 24);
            BtnKindCombo.Items.Add("Integrado");
            BtnKindCombo.Items.Add("Programa (.exe)");
            BtnKindCombo.Items.Add("Página Web");
            BtnKindCombo.Items.Add("Espacio libre");
            AttachDarkCombo(BtnKindCombo);
            BtnKindCombo.SelectedIndexChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnKindCombo);

            MakeMutedLabel(deckCard, "Monitor:", 456, 92, 96, 15);
            BtnMonitorCombo = new ComboBox();
            BtnMonitorCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            BtnMonitorCombo.Location = new Point(456, 108);
            BtnMonitorCombo.Size = new Size(98, 24);
            BtnMonitorCombo.Items.Add("Automático");
            BtnMonitorCombo.Items.Add("Principal");
            BtnMonitorCombo.Items.Add("Secundario");
            AttachDarkCombo(BtnMonitorCombo);
            BtnMonitorCombo.SelectedIndexChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnMonitorCombo);

            BtnTargetLbl = MakeMutedLabel(deckCard, "Destino (.exe o URL):", 326, 136, 220, 15);
            BtnTargetBox = new TextBox();
            BtnTargetBox.BorderStyle = BorderStyle.FixedSingle;
            BtnTargetBox.Location = new Point(326, 152);
            BtnTargetBox.Size = new Size(190, 22);
            BtnTargetBox.TextChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnTargetBox);
            InputControls.Add(BtnTargetBox);

            BtnBrowse = MakeButton(deckCard, "...", 520, 151, 34, 24, "secondary");
            BtnBrowse.Click += delegate { BrowseButtonTarget(); };

            BtnConfigureFree = MakeButton(deckCard, "Cambiar este botón...", 326, 151, 228, 26, "primary");
            BtnConfigureFree.Visible = false;
            BtnConfigureFree.Click += delegate { ConfigureFreeSlot(); };

            BtnRestoreDefaults = MakeButton(deckCard, "Restaurar pred.", 326, 190, 102, 29, "secondary");
            BtnRestoreDefaults.Click += delegate { RestoreDefaultButtons(); };

            BtnSaveDeck = MakeButton(deckCard, "Guardar botonera", 434, 190, 120, 29, "primary");
            BtnSaveDeck.Click += delegate { SaveButtonsToConfig(); };

            // Highlighted special rules card
            CardPanel rulesCard = MakeCard(panel, 12, 240, 568, 116, "REGLAS ESPECIALES CONFIGURADAS (A PEDIDO)", true);
            RulesFeedbackLbl = MakeMutedLabel(rulesCard, "", 354, 8, 200, 15);
            RulesFeedbackLbl.TextAlign = ContentAlignment.TopRight;

            RuleStremioAudioCheck = MakeCheck(rulesCard, "Stremio: cambiar audio a Altavoces 2.1 al abrir y restaurar al cerrar", 14, 28, 434);
            RuleStremioAudioCheck.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.StremioAutoAudio = RuleStremioAudioCheck.Checked;
                SaveRules("Audio 2.1 Stremio: " + (AppConfig.StremioAutoAudio ? "activa" : "desactivada"));
            };
            RuleStremioAudioRemoveBtn = MakeButton(rulesCard, "Quitar regla", 456, 27, 98, 23, "danger");
            RuleStremioAudioRemoveBtn.Click += delegate
            {
                AppConfig.StremioAutoAudio = false;
                LoadRulesFromConfig();
                SaveRules("Regla quitada");
            };

            RuleStremioMon2Check = MakeCheck(rulesCard, "Stremio: abrir en monitor secundario y presionar F (pantalla completa)", 14, 56, 434);
            RuleStremioMon2Check.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.StremioMonitor2Fullscreen = RuleStremioMon2Check.Checked;
                SaveRules("Monitor 2 Stremio: " + (AppConfig.StremioMonitor2Fullscreen ? "activa" : "desactivada"));
            };
            RuleStremioMon2RemoveBtn = MakeButton(rulesCard, "Quitar regla", 456, 55, 98, 23, "danger");
            RuleStremioMon2RemoveBtn.Click += delegate
            {
                AppConfig.StremioMonitor2Fullscreen = false;
                LoadRulesFromConfig();
                SaveRules("Regla quitada");
            };

            RuleSwgohEaCheck = MakeCheck(rulesCard, "SWGoH: ocultar automáticamente EA Desktop al cerrar el juego", 14, 84, 434);
            RuleSwgohEaCheck.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.SwgohHideEaApp = RuleSwgohEaCheck.Checked;
                SaveRules("Ocultar EA Desktop: " + (AppConfig.SwgohHideEaApp ? "activa" : "desactivada"));
            };
            RuleSwgohEaRemoveBtn = MakeButton(rulesCard, "Quitar regla", 456, 83, 98, 23, "danger");
            RuleSwgohEaRemoveBtn.Click += delegate
            {
                AppConfig.SwgohHideEaApp = false;
                LoadRulesFromConfig();
                SaveRules("Regla quitada");
            };
        }

        private void ButtonsListBox_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= WorkingButtons.Count) return;
            AppConfig.CustomButtonConfig btn = WorkingButtons[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            Color bg = selected ? Palette.BtnHover : Palette.Input;
            using (SolidBrush br = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(br, e.Bounds);
            }
            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(Palette.Accent))
                {
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
                }
            }

            Rectangle chk = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 5, 14, 14);
            using (SolidBrush cbg = new SolidBrush(btn.Enabled ? Palette.Accent : Palette.Card))
            {
                e.Graphics.FillRectangle(cbg, chk);
            }
            using (Pen cpen = new Pen(btn.Enabled ? Palette.Accent : Palette.Border, 1))
            {
                e.Graphics.DrawRectangle(cpen, chk);
            }
            if (btn.Enabled)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen tick = new Pen(Palette.AccentText, 2f))
                {
                    e.Graphics.DrawLine(tick, chk.Left + 3, chk.Top + 7, chk.Left + 6, chk.Bottom - 4);
                    e.Graphics.DrawLine(tick, chk.Left + 6, chk.Bottom - 4, chk.Right - 3, chk.Top + 4);
                }
                e.Graphics.SmoothingMode = SmoothingMode.Default;
            }

            bool isFree = string.Equals(btn.Kind, "free", StringComparison.OrdinalIgnoreCase);
            Color labelColor = !btn.Enabled ? Palette.Muted : (isFree ? Palette.Accent : Palette.Text);
            string labelText = string.IsNullOrEmpty(btn.Label) ? (isFree ? "Libre" : btn.Id) : btn.Label;
            using (Font f = new Font("Segoe UI", 8.8f, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    labelText,
                    f,
                    new Rectangle(e.Bounds.X + 28, e.Bounds.Y, 108, e.Bounds.Height),
                    labelColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                );
            }

            string meta;
            if (isFree)
            {
                meta = "[LIBRE] · Configurable";
            }
            else
            {
                meta = btn.Kind;
                if (!string.IsNullOrEmpty(btn.Monitor) && btn.Monitor != "auto")
                {
                    meta = meta + " · " + btn.Monitor;
                }
                if (!string.IsNullOrEmpty(btn.Target))
                {
                    string tgt = btn.Target;
                    if (tgt.Length > 24) tgt = "..." + tgt.Substring(tgt.Length - 21);
                    meta = meta + " · " + tgt;
                }
            }
            using (Font fm = new Font("Segoe UI", 7.6f, isFree ? FontStyle.Bold : FontStyle.Regular))
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    meta,
                    fm,
                    new Rectangle(e.Bounds.X + 136, e.Bounds.Y, e.Bounds.Width - 140, e.Bounds.Height),
                    isFree ? Palette.Accent2 : (selected ? Palette.Accent2 : Palette.Muted),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                );
            }

            using (Pen div = new Pen(Color.FromArgb(40, Palette.Border), 1))
            {
                e.Graphics.DrawLine(div, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
        }

        private void ButtonsListBox_MouseDown(object sender, MouseEventArgs e)
        {
            int idx = ButtonsListBox.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            if (e.X <= 26)
            {
                WorkingButtons[idx].Enabled = !WorkingButtons[idx].Enabled;
                ButtonsListBox.SelectedIndex = idx;
                LoadSelectedButtonIntoEditor();
                ButtonsListBox.Invalidate();
                DeckFeedbackLbl.Text = "Cambios sin guardar";
            }
        }

        private void LoadButtonsFromConfig()
        {
            WorkingButtons = AppConfig.GetCustomButtonsSnapshot();
            RefreshButtonsList(WorkingButtons.Count > 0 ? 0 : -1);
            DeckFeedbackLbl.Text = WorkingButtons.Count + " botones cargados";
        }

        private void RefreshButtonsList(int selectIdx)
        {
            ButtonsListBox.BeginUpdate();
            ButtonsListBox.Items.Clear();
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                ButtonsListBox.Items.Add(WorkingButtons[i].Label ?? WorkingButtons[i].Id);
            }
            ButtonsListBox.EndUpdate();
            if (selectIdx >= 0 && selectIdx < ButtonsListBox.Items.Count)
            {
                ButtonsListBox.SelectedIndex = selectIdx;
            }
            else if (ButtonsListBox.Items.Count > 0)
            {
                ButtonsListBox.SelectedIndex = 0;
            }
            LoadSelectedButtonIntoEditor();
        }

        private void LoadSelectedButtonIntoEditor()
        {
            SuppressBtnEdit = true;
            try
            {
                int idx = ButtonsListBox.SelectedIndex;
                bool has = idx >= 0 && idx < WorkingButtons.Count;
                BtnEnabledCheck.Enabled = has;
                BtnLabelBox.Enabled = has;
                BtnMonitorCombo.Enabled = has;
                BtnMoveUp.Enabled = has && idx > 0;
                BtnMoveDown.Enabled = has && idx < WorkingButtons.Count - 1;

                if (!has)
                {
                    BtnKindCombo.Enabled = false;
                    BtnTargetBox.Enabled = false;
                    BtnTargetBox.Visible = true;
                    BtnBrowse.Enabled = false;
                    BtnBrowse.Visible = true;
                    BtnConfigureFree.Visible = false;
                    BtnTargetLbl.Text = "Destino (.exe o URL):";
                    BtnDelete.Enabled = false;
                    BtnLabelBox.Text = "";
                    BtnTargetBox.Text = "";
                    return;
                }

                AppConfig.CustomButtonConfig b = WorkingButtons[idx];
                bool isBuiltin = string.Equals(b.Kind, "builtin", StringComparison.OrdinalIgnoreCase);
                bool isFree = string.Equals(b.Kind, "free", StringComparison.OrdinalIgnoreCase);
                bool isCore = IsCoreBuiltinId(b.Id);

                BtnEnabledCheck.Checked = b.Enabled;
                BtnLabelBox.Text = b.Label ?? "";
                BtnTargetBox.Text = b.Target ?? "";

                if (isFree) BtnKindCombo.SelectedIndex = 3;
                else if (string.Equals(b.Kind, "app", StringComparison.OrdinalIgnoreCase)) BtnKindCombo.SelectedIndex = 1;
                else if (string.Equals(b.Kind, "url", StringComparison.OrdinalIgnoreCase)) BtnKindCombo.SelectedIndex = 2;
                else BtnKindCombo.SelectedIndex = 0;

                if (string.Equals(b.Monitor, "primary", StringComparison.OrdinalIgnoreCase)) BtnMonitorCombo.SelectedIndex = 1;
                else if (string.Equals(b.Monitor, "secondary", StringComparison.OrdinalIgnoreCase)) BtnMonitorCombo.SelectedIndex = 2;
                else BtnMonitorCombo.SelectedIndex = 0;

                UpdateSlotEditorMode(isBuiltin, isFree);
                BtnDelete.Enabled = has;
            }
            finally
            {
                SuppressBtnEdit = false;
            }
        }

        private void UpdateSlotEditorMode(bool isBuiltin, bool isFree)
        {
            BtnKindCombo.Enabled = !isBuiltin;
            if (isFree || isBuiltin)
            {
                BtnTargetLbl.Text = isFree ? "Espacio libre (reemplazar aquí):" : "Botón predeterminado (reemplazar aquí):";
                BtnTargetBox.Visible = false;
                BtnTargetBox.Enabled = false;
                BtnBrowse.Visible = false;
                BtnBrowse.Enabled = false;
                BtnConfigureFree.Text = isFree ? "Configurar espacio..." : "Cambiar por otro botón...";
                BtnConfigureFree.Visible = true;
                BtnConfigureFree.Enabled = true;
            }
            else
            {
                BtnTargetLbl.Text = "Destino (.exe o URL):";
                BtnConfigureFree.Visible = false;
                BtnTargetBox.Visible = true;
                BtnBrowse.Visible = true;
                BtnTargetBox.Enabled = true;
                BtnBrowse.Enabled = true;
            }
        }

        private static bool IsCoreBuiltinId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            string k = id.Trim().ToLowerInvariant();
            return k == "steam" || k == "swgoh" || k == "stremio" || k == "ytmusic" ||
                   k == "discord" || k == "mutemic" ||
                   k == "taskmgr" || k == "audiohub" || k == "screenshot" || k == "power";
        }

        private void ApplyEditorToSelected()
        {
            if (SuppressBtnEdit) return;
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;

            AppConfig.CustomButtonConfig b = WorkingButtons[idx];
            b.Enabled = BtnEnabledCheck.Checked;
            b.Label = BtnLabelBox.Text.Trim();
            if (!string.Equals(b.Kind, "builtin", StringComparison.OrdinalIgnoreCase))
            {
                int kIdx = BtnKindCombo.SelectedIndex;
                if (kIdx == 3)
                {
                    b.Kind = "free";
                    b.Icon = "free";
                    b.Target = "";
                    UpdateSlotEditorMode(false, true);
                }
                else
                {
                    b.Kind = (kIdx == 2) ? "url" : "app";
                    b.Target = BtnTargetBox.Text.Trim();
                    if (string.Equals(b.Icon, "free", StringComparison.OrdinalIgnoreCase))
                    {
                        b.Icon = (b.Kind == "url") ? "web" : "app";
                    }
                    UpdateSlotEditorMode(false, false);
                }
            }
            int mIdx = BtnMonitorCombo.SelectedIndex;
            b.Monitor = (mIdx == 1) ? "primary" : ((mIdx == 2) ? "secondary" : "auto");
            ButtonsListBox.Invalidate();
            DeckFeedbackLbl.Text = "Cambios sin guardar";
        }

        private void ConfigureFreeSlot()
        {
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;

            using (AddButtonPresetDialog dlg = new AddButtonPresetDialog(Palette))
            {
                dlg.Text = "Cambiar / configurar botón";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.CreateFromScratch)
                {
                    string id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    WorkingButtons[idx] = new AppConfig.CustomButtonConfig(id, "Nuevo acceso", "app", "", true, "app", "auto");
                    RefreshButtonsList(idx);
                    DeckFeedbackLbl.Text = "Espacio listo (completá ruta/URL y guardá)";
                    BtnLabelBox.Focus();
                    BtnLabelBox.SelectAll();
                    return;
                }

                ButtonPreset preset = dlg.SelectedPreset;
                if (preset == null) return;

                if (string.Equals(preset.Kind, "free", StringComparison.OrdinalIgnoreCase))
                {
                    string freeId = WorkingButtons[idx].Id;
                    if (!freeId.StartsWith("free", StringComparison.OrdinalIgnoreCase))
                    {
                        freeId = "free_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                    }
                    WorkingButtons[idx] = new AppConfig.CustomButtonConfig(freeId, "Libre", "free", "", true, "free", "auto");
                    RefreshButtonsList(idx);
                    DeckFeedbackLbl.Text = "Espacio dejado libre (sin guardar)";
                    return;
                }

                if (string.Equals(preset.Kind, "builtin", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if (i != idx && string.Equals(WorkingButtons[i].Id, preset.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            WorkingButtons[i].Enabled = true;
                            RefreshButtonsList(i);
                            DeckFeedbackLbl.Text = "'" + preset.Label + "' ya estaba en la lista (habilitado)";
                            return;
                        }
                    }
                    WorkingButtons[idx] = new AppConfig.CustomButtonConfig(
                        preset.Id, preset.Label, "builtin", "", true, preset.Icon, "auto");
                    RefreshButtonsList(idx);
                    DeckFeedbackLbl.Text = "Espacio reemplazado por '" + preset.Label + "' (sin guardar)";
                }
                else
                {
                    string newId = preset.Id;
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if (i != idx && string.Equals(WorkingButtons[i].Id, newId, StringComparison.OrdinalIgnoreCase))
                        {
                            newId = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                            break;
                        }
                    }
                    WorkingButtons[idx] = new AppConfig.CustomButtonConfig(
                        newId, preset.Label, preset.Kind, preset.Target, true, preset.Icon, "auto");
                    RefreshButtonsList(idx);
                    DeckFeedbackLbl.Text = "Espacio reemplazado por '" + preset.Label + "' (sin guardar)";
                }
            }
        }

        private void MoveSelectedButton(int delta)
        {
            int idx = ButtonsListBox.SelectedIndex;
            int target = idx + delta;
            if (idx < 0 || target < 0 || target >= WorkingButtons.Count) return;

            AppConfig.CustomButtonConfig tmp = WorkingButtons[idx];
            WorkingButtons[idx] = WorkingButtons[target];
            WorkingButtons[target] = tmp;
            RefreshButtonsList(target);
            DeckFeedbackLbl.Text = "Orden modificado (sin guardar)";
        }

        private void AddCustomButton()
        {
            using (AddButtonPresetDialog dlg = new AddButtonPresetDialog(Palette))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.CreateFromScratch)
                {
                    string id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(id, "Nuevo acceso", "app", "", true, "app", "auto");
                    WorkingButtons.Add(b);
                    RefreshButtonsList(WorkingButtons.Count - 1);
                    DeckFeedbackLbl.Text = "Acceso creado (completá ruta o URL y guardá)";
                    BtnLabelBox.Focus();
                    BtnLabelBox.SelectAll();
                    return;
                }

                ButtonPreset preset = dlg.SelectedPreset;
                if (preset == null) return;

                if (string.Equals(preset.Kind, "builtin", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if (string.Equals(WorkingButtons[i].Id, preset.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            WorkingButtons[i].Enabled = true;
                            RefreshButtonsList(i);
                            DeckFeedbackLbl.Text = "'" + preset.Label + "' ya estaba en la lista (habilitado)";
                            return;
                        }
                    }
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(
                        preset.Id, preset.Label, "builtin", "", true, preset.Icon, "auto");
                    WorkingButtons.Add(b);
                    RefreshButtonsList(WorkingButtons.Count - 1);
                    DeckFeedbackLbl.Text = "'" + preset.Label + "' agregado (sin guardar)";
                }
                else if (string.Equals(preset.Kind, "free", StringComparison.OrdinalIgnoreCase))
                {
                    string freeId = "free_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(
                        freeId, "Libre", "free", "", true, "free", "auto");
                    WorkingButtons.Add(b);
                    RefreshButtonsList(WorkingButtons.Count - 1);
                    DeckFeedbackLbl.Text = "Espacio libre agregado (sin guardar)";
                }
                else
                {
                    string newId = preset.Id;
                    bool exists = false;
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if (string.Equals(WorkingButtons[i].Id, newId, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                    }
                    if (exists)
                    {
                        newId = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    }
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(
                        newId, preset.Label, preset.Kind, preset.Target, true, preset.Icon, "auto");
                    WorkingButtons.Add(b);
                    RefreshButtonsList(WorkingButtons.Count - 1);
                    DeckFeedbackLbl.Text = "'" + preset.Label + "' agregado (sin guardar)";
                }
            }
        }

        private void DeleteSelectedButton()
        {
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            WorkingButtons.RemoveAt(idx);
            RefreshButtonsList(WorkingButtons.Count > 0 ? Math.Max(0, Math.Min(idx, WorkingButtons.Count - 1)) : -1);
            DeckFeedbackLbl.Text = "Botón eliminado (sin guardar)";
        }

        private void BrowseButtonTarget()
        {
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            if (string.Equals(WorkingButtons[idx].Kind, "builtin", StringComparison.OrdinalIgnoreCase)) return;

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Seleccionar ejecutable";
                ofd.Filter = "Aplicaciones (*.exe)|*.exe|Todos los archivos (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    SuppressBtnEdit = true;
                    BtnKindCombo.SelectedIndex = 1;
                    WorkingButtons[idx].Kind = "app";
                    BtnTargetBox.Text = ofd.FileName;
                    WorkingButtons[idx].Target = ofd.FileName;
                    if (WorkingButtons[idx].Label == "Nuevo botón" || string.IsNullOrEmpty(WorkingButtons[idx].Label))
                    {
                        string name = Path.GetFileNameWithoutExtension(ofd.FileName);
                        BtnLabelBox.Text = name;
                        WorkingButtons[idx].Label = name;
                    }
                    SuppressBtnEdit = false;
                    ButtonsListBox.Invalidate();
                    DeckFeedbackLbl.Text = "Ejecutable asignado (sin guardar)";
                }
            }
        }

        private void RestoreDefaultButtons()
        {
            DialogResult res = MessageBox.Show(
                this,
                "¿Restaurar los 12 botones predeterminados de la botonera? Se quitarán los botones personalizados.",
                "Restaurar botonera",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );
            if (res != DialogResult.Yes) return;
            AppConfig.ResetDefaultButtons();
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadButtonsFromConfig();
            DeckFeedbackLbl.Text = "Predeterminados restaurados y guardados";
        }

        private void SaveButtonsToConfig()
        {
            List<AppConfig.CustomButtonConfig> toSave = new List<AppConfig.CustomButtonConfig>(WorkingButtons.Count);
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                AppConfig.CustomButtonConfig b = WorkingButtons[i];
                if (string.IsNullOrEmpty(b.Label)) b.Label = b.Id;
                toSave.Add(b.Clone());
            }
            AppConfig.CustomButtons = toSave;
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            DeckFeedbackLbl.Text = "Botonera guardada (" + toSave.Count + " botones)";
        }

        private void LoadRulesFromConfig()
        {
            SuppressRuleEvents = true;
            try
            {
                RuleStremioAudioCheck.Checked = AppConfig.StremioAutoAudio;
                RuleStremioMon2Check.Checked = AppConfig.StremioMonitor2Fullscreen;
                RuleSwgohEaCheck.Checked = AppConfig.SwgohHideEaApp;
                RuleStremioAudioRemoveBtn.Enabled = AppConfig.StremioAutoAudio;
                RuleStremioMon2RemoveBtn.Enabled = AppConfig.StremioMonitor2Fullscreen;
                RuleSwgohEaRemoveBtn.Enabled = AppConfig.SwgohHideEaApp;
            }
            finally
            {
                SuppressRuleEvents = false;
            }
        }

        private void SaveRules(string msg)
        {
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadRulesFromConfig();
            RulesFeedbackLbl.Text = msg;
        }

        // ==================== TAB 3: SIMULADOR DEMO ====================
        private void BuildTabDemo(Panel tab)
        {
            CardPanel demoCard = MakeCard(tab, 12, 10, 568, 214, "MODO DEMO / SIMULADOR", false);
            MakeMutedLabel(
                demoCard,
                "Simula telemetría (Cyberpunk 2077), sala de voz Discord, música, clima y partidos en vivo para probar alertas sin tocar datos reales.",
                14, 34, 540, 34
            );

            DemoModeCheck = MakeCheck(demoCard, "Activar Modo Demo / Simulador", 14, 74, 320);
            DemoModeCheck.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            DemoModeCheck.Checked = DemoSimulator.Enabled;
            DemoModeCheck.CheckedChanged += delegate
            {
                if (SuppressDemoEvent) return;
                bool on = DemoModeCheck.Checked;
                DemoSimulator.SetEnabled(on);
                AppConfig.DemoMode = on;
                AppConfig.Save(Program.BaseDir);
                SyncDemoUi();
                DemoFeedbackLbl.Text = on ? "Modo Demo ACTIVADO. El celular muestra datos simulados." : "Modo Demo desactivado. Volvió a telemetría real.";
            };

            MakeMutedLabel(demoCard, "Disparar evento de prueba:", 14, 102, 260, 16);

            DemoGoalBtn = MakeButton(demoCard, "+ Gol", 14, 120, 100, 30, "primary");
            DemoGoalBtn.Click += delegate { TriggerDemoEvent("goal"); };

            DemoYellowBtn = MakeButton(demoCard, "Amarilla", 124, 120, 100, 30, "secondary");
            DemoYellowBtn.Click += delegate { TriggerDemoEvent("yellow"); };

            DemoRedBtn = MakeButton(demoCard, "Roja", 234, 120, 100, 30, "danger");
            DemoRedBtn.Click += delegate { TriggerDemoEvent("red"); };

            DemoFinalBtn = MakeButton(demoCard, "Final", 344, 120, 100, 30, "secondary");
            DemoFinalBtn.Click += delegate { TriggerDemoEvent("final"); };

            DemoGameEndBtn = MakeButton(demoCard, "Fin Juego", 454, 120, 100, 30, "secondary");
            DemoGameEndBtn.Click += delegate { TriggerDemoEvent("game_end"); };

            Button demoGameStartBtn = MakeButton(demoCard, "Iniciar Juego", 14, 156, 126, 28, "secondary");
            demoGameStartBtn.Click += delegate { TriggerDemoEvent("game_start"); };

            Button demoVoiceBtn = MakeButton(demoCard, "Voz Discord", 150, 156, 126, 28, "secondary");
            demoVoiceBtn.Click += delegate { TriggerDemoEvent("discord_voice"); };

            Button demoDeafBtn = MakeButton(demoCard, "Ensordecer", 286, 156, 126, 28, "danger");
            demoDeafBtn.Click += delegate { TriggerDemoEvent("discord_deafen"); };

            Button demoResetBtn = MakeButton(demoCard, "Reiniciar Demo", 422, 156, 132, 28, "secondary");
            demoResetBtn.Click += delegate { TriggerDemoEvent("reset"); };

            DemoFeedbackLbl = MakeMutedLabel(demoCard, "Estado: " + (DemoSimulator.Enabled ? "Activo" : "Inactivo"), 14, 190, 540, 18);

            CardPanel infoCard = MakeCard(tab, 12, 234, 568, 118, "QUÉ INCLUYE LA SIMULACIÓN", false);
            MakeMutedLabel(
                infoCard,
                "• Telemetría animada: CPU/GPU/RAM/VRAM y FPS 95–145 en Cyberpunk 2077 (\"Fin Juego\" abre el resumen post-sesión).\n" +
                "• Discord Hub interactivo: sala \"Squad Noche\" con 4 integrantes, avatares, volúmenes por usuario y botón verde/rojo.\n" +
                "• Fútbol en vivo: Boca vs River, San Martín (T) vs Belgrano, Argentina vs Brasil, Real Madrid vs Barcelona y más.\n" +
                "• Clima Tucumán con pronóstico por hora y canción activa en el reproductor.",
                14, 32, 540, 78
            );
        }

        private void TriggerDemoEvent(string eventType)
        {
            if (!DemoSimulator.Enabled)
            {
                DemoSimulator.SetEnabled(true);
                AppConfig.DemoMode = true;
                AppConfig.Save(Program.BaseDir);
                SyncDemoUi();
            }
            string res = DemoSimulator.TriggerEvent(eventType);
            DemoFeedbackLbl.Text = "Evento '" + eventType + "' disparado: " + res;
        }

        // ==================== FOOTER ====================
        private void BuildFooter()
        {
            CopyBtn = MakeButton(this, "Copiar URL USB", 14, 514, 162, 34, "primary");
            CopyBtn.Click += delegate
            {
                try { Clipboard.SetText(PrimaryUrl); } catch { }
            };

            HideBtn = MakeButton(this, "Ocultar en bandeja", 188, 514, 168, 34, "secondary");
            HideBtn.Click += delegate { this.Hide(); };

            ExitBtn = MakeButton(this, "Cerrar app", 448, 514, 158, 34, "danger");
            ExitBtn.Click += delegate { Ctx.ExitApp(); };
        }

        // ==================== LIVE DYNAMIC THEME ====================
        public void ApplyFormTheme(string themeId)
        {
            Palette = UiPalette.FromTheme(themeId);

            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;
            TopAccentBar.BackColor = Palette.Accent;

            HeaderTitleLbl.ForeColor = Palette.Accent;
            HeaderSubLbl.ForeColor = Palette.Muted;

            ThemeBadgeLbl.Text = Palette.DisplayName;
            ThemeBadgeLbl.BackColor = Palette.Card;
            ThemeBadgeLbl.ForeColor = Palette.Accent;

            DemoBadgeLbl.BackColor = Palette.Accent2;
            DemoBadgeLbl.ForeColor = Palette.AccentText;

            UpdateNavColors();
            UpdateSubNavColors();

            for (int i = 0; i < Cards.Count; i++)
            {
                Cards[i].BackColor = Palette.Card;
                Cards[i].BorderColor = Palette.Border;
                Cards[i].Invalidate();
            }
            for (int i = 0; i < AccentCards.Count; i++)
            {
                AccentCards[i].BackColor = Palette.Card;
                AccentCards[i].BorderColor = Palette.Accent;
                AccentCards[i].Invalidate();
            }
            for (int i = 0; i < HeadingLabels.Count; i++)
            {
                HeadingLabels[i].ForeColor = Palette.Accent;
            }
            for (int i = 0; i < MutedLabels.Count; i++)
            {
                MutedLabels[i].ForeColor = Palette.Muted;
            }
            for (int i = 0; i < BodyLabels.Count; i++)
            {
                BodyLabels[i].ForeColor = Palette.Text;
            }
            for (int i = 0; i < StyledChecks.Count; i++)
            {
                StyledChecks[i].ForeColor = Palette.Text;
            }
            for (int i = 0; i < PrimaryButtons.Count; i++)
            {
                PrimaryButtons[i].BackColor = Palette.Accent;
                PrimaryButtons[i].ForeColor = Palette.AccentText;
                PrimaryButtons[i].FlatAppearance.MouseOverBackColor = Palette.Accent2;
            }
            for (int i = 0; i < SecondaryButtons.Count; i++)
            {
                SecondaryButtons[i].BackColor = Palette.BtnBg;
                SecondaryButtons[i].ForeColor = Palette.Text;
                SecondaryButtons[i].FlatAppearance.BorderColor = Palette.Border;
                SecondaryButtons[i].FlatAppearance.MouseOverBackColor = Palette.BtnHover;
            }
            for (int i = 0; i < DangerButtons.Count; i++)
            {
                DangerButtons[i].BackColor = Palette.DangerBg;
                DangerButtons[i].ForeColor = Palette.DangerText;
                DangerButtons[i].FlatAppearance.BorderColor = Palette.DangerBorder;
            }
            for (int i = 0; i < InputControls.Count; i++)
            {
                InputControls[i].BackColor = Palette.Input;
                InputControls[i].ForeColor = Palette.Text;
                InputControls[i].Invalidate();
            }
            for (int i = 0; i < InputBorders.Count; i++)
            {
                InputBorders[i].BackColor = Palette.Border;
            }

            if (UrlBox != null)
            {
                UrlBox.BackColor = Palette.Input;
                UrlBox.ForeColor = Palette.Accent2;
            }
            if (ButtonsListBox != null)
            {
                ButtonsListBox.BackColor = Palette.Input;
                ButtonsListBox.ForeColor = Palette.Text;
                ButtonsListBox.Invalidate();
            }
            if (TeamsCheckedList != null)
            {
                TeamsCheckedList.BackColor = Palette.Input;
                TeamsCheckedList.ForeColor = Palette.Text;
            }

            if (Ctx != null) Ctx.SyncMenuTheme(Palette.Id);
            this.Invalidate(true);
        }

        private void LoadTeamsUi()
        {
            string[] current = AppConfig.GetFavoriteTeamsList();
            TeamsCheckedList.Items.Clear();
            List<string> extras = new List<string>();

            for (int i = 0; i < PresetTeams.Length; i++)
            {
                bool isChecked = false;
                for (int j = 0; j < current.Length; j++)
                {
                    if (string.Equals(PresetTeams[i], current[j], StringComparison.OrdinalIgnoreCase)) { isChecked = true; break; }
                }
                TeamsCheckedList.Items.Add(PresetTeams[i], isChecked);
            }

            for (int j = 0; j < current.Length; j++)
            {
                bool inPreset = false;
                for (int i = 0; i < PresetTeams.Length; i++)
                {
                    if (string.Equals(PresetTeams[i], current[j], StringComparison.OrdinalIgnoreCase)) { inPreset = true; break; }
                }
                if (!inPreset) extras.Add(current[j]);
            }

            ExtraTeamsBox.Text = string.Join(", ", extras.ToArray());
            TeamsFeedbackLbl.Text = "Activos: " + current.Length + " equipo" + (current.Length == 1 ? "" : "s") + ".";
        }

        public void SyncStartupCheckbox()
        {
            StartupCheck.Checked = Program.IsStartupEnabled();
        }

        public void SyncDemoUi()
        {
            bool on = DemoSimulator.Enabled;
            SuppressDemoEvent = true;
            try
            {
                if (DemoModeCheck != null && DemoModeCheck.Checked != on)
                {
                    DemoModeCheck.Checked = on;
                }
            }
            finally
            {
                SuppressDemoEvent = false;
            }
            if (DemoBadgeLbl != null) DemoBadgeLbl.Visible = on;
            if (Ctx != null) Ctx.SyncDemoMenu();
        }

        public void RefreshInfo()
        {
            List<string> urls = Program.GetLocalUrls(out PrimaryUrl);
            UrlBox.Text = urls.Count > 0 ? string.Join(Environment.NewLine, urls.ToArray()) : PrimaryUrl;
            StatusLabel.Text = Program.GetStatusSummary();
        }
    }

    class ButtonPreset
    {
        public string Id;
        public string Label;
        public string Category;
        public string Description;
        public string Kind;
        public string Target;
        public string Icon;

        public ButtonPreset(string id, string label, string category, string description, string kind, string target, string icon)
        {
            Id = id;
            Label = label;
            Category = category;
            Description = description;
            Kind = kind;
            Target = target;
            Icon = icon;
        }
    }

    class AddButtonPresetDialog : Form
    {
        public ButtonPreset SelectedPreset = null;
        public bool CreateFromScratch = false;

        private UiPalette Palette;
        private ListBox PresetList;
        private Button AddBtn;
        private string ActiveCategory = "Todos";
        private List<Button> CatButtons = new List<Button>();
        private List<ButtonPreset> AllPresets = new List<ButtonPreset>();
        private List<ButtonPreset> FilteredPresets = new List<ButtonPreset>();

        public AddButtonPresetDialog(UiPalette palette)
        {
            Palette = palette;
            BuildPresets();

            this.Text = "Agregar botón a la Botonera";
            this.ClientSize = new Size(520, 470);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = palette.Bg;
            this.ForeColor = palette.Text;
            this.Font = new Font("Segoe UI", 9.0f);

            Label title = new Label();
            title.Text = "Elegí un botón predeterminado";
            title.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            title.ForeColor = palette.Accent;
            title.Location = new Point(16, 12);
            title.AutoSize = true;
            this.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "O creá un acceso directo propio a cualquier programa (.exe) o página web.";
            sub.ForeColor = palette.Muted;
            sub.Location = new Point(16, 36);
            sub.AutoSize = true;
            this.Controls.Add(sub);

            string[] cats = new string[] { "Todos", "Sistema", "Audio", "PCMonitor", "Apps y Webs" };
            int cx = 16;
            for (int i = 0; i < cats.Length; i++)
            {
                string cat = cats[i];
                Button cb = new Button();
                cb.Text = cat;
                cb.Tag = cat;
                cb.FlatStyle = FlatStyle.Flat;
                cb.FlatAppearance.BorderSize = 1;
                cb.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
                cb.Location = new Point(cx, 62);
                cb.Size = new Size(cat == "Apps y Webs" ? 104 : (cat == "PCMonitor" ? 88 : 74), 26);
                cb.Cursor = Cursors.Hand;
                cb.Click += delegate
                {
                    ActiveCategory = cat;
                    UpdateCategoryButtons();
                    RefilterList();
                };
                this.Controls.Add(cb);
                CatButtons.Add(cb);
                cx += cb.Width + 6;
            }

            Panel listFrame = new Panel();
            listFrame.Location = new Point(16, 98);
            listFrame.Size = new Size(488, 266);
            listFrame.BackColor = palette.Border;
            listFrame.Padding = new Padding(1);
            this.Controls.Add(listFrame);

            PresetList = new ListBox();
            PresetList.Dock = DockStyle.Fill;
            PresetList.BorderStyle = BorderStyle.None;
            PresetList.BackColor = palette.Card;
            PresetList.ForeColor = palette.Text;
            PresetList.DrawMode = DrawMode.OwnerDrawFixed;
            PresetList.ItemHeight = 42;
            PresetList.IntegralHeight = false;
            PresetList.DrawItem += DrawPresetItem;
            PresetList.SelectedIndexChanged += delegate
            {
                AddBtn.Enabled = (PresetList.SelectedIndex >= 0 && PresetList.SelectedIndex < FilteredPresets.Count);
            };
            PresetList.DoubleClick += delegate
            {
                ConfirmSelected();
            };
            listFrame.Controls.Add(PresetList);

            Button scratchBtn = new Button();
            scratchBtn.Text = "+ Crear acceso directo desde cero (.exe / URL)";
            scratchBtn.FlatStyle = FlatStyle.Flat;
            scratchBtn.BackColor = palette.Input;
            scratchBtn.ForeColor = palette.Accent;
            scratchBtn.FlatAppearance.BorderColor = palette.Accent;
            scratchBtn.FlatAppearance.BorderSize = 1;
            scratchBtn.Font = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            scratchBtn.Location = new Point(16, 376);
            scratchBtn.Size = new Size(488, 34);
            scratchBtn.Cursor = Cursors.Hand;
            scratchBtn.Click += delegate
            {
                CreateFromScratch = true;
                SelectedPreset = null;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.Controls.Add(scratchBtn);

            AddBtn = new Button();
            AddBtn.Text = "Agregar seleccionado";
            AddBtn.FlatStyle = FlatStyle.Flat;
            AddBtn.BackColor = palette.Accent;
            AddBtn.ForeColor = Color.FromArgb(8, 12, 18);
            AddBtn.FlatAppearance.BorderSize = 0;
            AddBtn.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            AddBtn.Location = new Point(256, 420);
            AddBtn.Size = new Size(154, 34);
            AddBtn.Cursor = Cursors.Hand;
            AddBtn.Click += delegate { ConfirmSelected(); };
            this.Controls.Add(AddBtn);

            Button cancelBtn = new Button();
            cancelBtn.Text = "Cancelar";
            cancelBtn.FlatStyle = FlatStyle.Flat;
            cancelBtn.BackColor = palette.BtnBg;
            cancelBtn.ForeColor = palette.Text;
            cancelBtn.FlatAppearance.BorderColor = palette.Border;
            cancelBtn.FlatAppearance.BorderSize = 1;
            cancelBtn.Font = new Font("Segoe UI", 9.0f);
            cancelBtn.Location = new Point(418, 420);
            cancelBtn.Size = new Size(86, 34);
            cancelBtn.Cursor = Cursors.Hand;
            cancelBtn.Click += delegate
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };
            this.Controls.Add(cancelBtn);

            UpdateCategoryButtons();
            RefilterList();
        }

        private void ConfirmSelected()
        {
            int idx = PresetList.SelectedIndex;
            if (idx < 0 || idx >= FilteredPresets.Count) return;
            SelectedPreset = FilteredPresets[idx];
            CreateFromScratch = false;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void UpdateCategoryButtons()
        {
            for (int i = 0; i < CatButtons.Count; i++)
            {
                Button cb = CatButtons[i];
                bool active = string.Equals(cb.Tag as string, ActiveCategory, StringComparison.OrdinalIgnoreCase);
                cb.BackColor = active ? Palette.Accent : Palette.Card;
                cb.ForeColor = active ? Color.FromArgb(8, 12, 18) : Palette.Muted;
                cb.FlatAppearance.BorderColor = active ? Palette.Accent : Palette.Border;
            }
        }

        private void RefilterList()
        {
            FilteredPresets.Clear();
            PresetList.BeginUpdate();
            try
            {
                PresetList.Items.Clear();
                for (int i = 0; i < AllPresets.Count; i++)
                {
                    ButtonPreset p = AllPresets[i];
                    if (ActiveCategory == "Todos" || string.Equals(p.Category, ActiveCategory, StringComparison.OrdinalIgnoreCase))
                    {
                        FilteredPresets.Add(p);
                        PresetList.Items.Add(p.Label);
                    }
                }
                if (FilteredPresets.Count > 0) PresetList.SelectedIndex = 0;
            }
            finally
            {
                PresetList.EndUpdate();
            }
            AddBtn.Enabled = (FilteredPresets.Count > 0);
        }

        private void DrawPresetItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= FilteredPresets.Count) return;
            ButtonPreset p = FilteredPresets[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            Color bg = selected ? Palette.BtnHover : Palette.Card;
            using (SolidBrush b = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
            }
            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(Palette.Accent))
                {
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8);
                }
            }
            using (Pen sep = new Pen(Palette.Border, 1))
            {
                e.Graphics.DrawLine(sep, e.Bounds.X + 8, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);
            }

            Rectangle titleRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 4, e.Bounds.Width - 110, 18);
            Rectangle descRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 21, e.Bounds.Width - 20, 17);
            Rectangle tagRect = new Rectangle(e.Bounds.Right - 96, e.Bounds.Y + 5, 86, 16);

            using (Font fTitle = new Font("Segoe UI", 9.4f, FontStyle.Bold))
            using (Font fDesc = new Font("Segoe UI", 8.1f, FontStyle.Regular))
            using (Font fTag = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            {
                TextRenderer.DrawText(e.Graphics, p.Label, fTitle, titleRect, selected ? Palette.Accent : Palette.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, p.Description, fDesc, descRect, Palette.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, p.Category.ToUpperInvariant(), fTag, tagRect, Palette.Accent2, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
        }

        private static string DetectChromePath()
        {
            string p1 = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
            if (File.Exists(p1)) return p1;
            string p2 = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
            if (File.Exists(p2)) return p2;
            return p1;
        }

        private void BuildPresets()
        {
            // Sistema
            AllPresets.Add(new ButtonPreset("snip", "Recorte", "Sistema", "Abre el recorte de pantalla (Win + Shift + S)", "builtin", "", "snip"));
            AllPresets.Add(new ButtonPreset("desktop", "Escritorio", "Sistema", "Minimiza o restaura todas las ventanas (Win + D)", "builtin", "", "desktop"));
            AllPresets.Add(new ButtonPreset("project", "Proyectar", "Sistema", "Cambia modo de monitores (Win + P)", "builtin", "", "project"));
            AllPresets.Add(new ButtonPreset("monitoroff", "Apagar Monitor", "Sistema", "Apaga la pantalla de la PC sin suspender", "builtin", "", "monitoroff"));
            AllPresets.Add(new ButtonPreset("lock", "Bloquear PC", "Sistema", "Bloquea la sesión de Windows", "builtin", "", "lock"));
            AllPresets.Add(new ButtonPreset("clipboard", "Portapapeles", "Sistema", "Abre el historial del portapapeles (Win + V)", "builtin", "", "clipboard"));
            AllPresets.Add(new ButtonPreset("alttab", "Cambiar Ventana", "Sistema", "Alterna entre ventanas abiertas (Alt + Tab)", "builtin", "", "alttab"));
            AllPresets.Add(new ButtonPreset("closewin", "Cerrar Ventana", "Sistema", "Cierra la ventana activa (Alt + F4)", "builtin", "", "closewin"));
            AllPresets.Add(new ButtonPreset("explorer", "Explorador", "Sistema", "Abre el Explorador de archivos", "builtin", "", "explorer"));
            AllPresets.Add(new ButtonPreset("downloads", "Descargas", "Sistema", "Abre tu carpeta de Descargas", "builtin", "", "downloads"));
            AllPresets.Add(new ButtonPreset("calc", "Calculadora", "Sistema", "Abre la Calculadora de Windows", "builtin", "", "calc"));
            AllPresets.Add(new ButtonPreset("notepad", "Bloc de Notas", "Sistema", "Abre el Bloc de notas", "builtin", "", "notepad"));
            AllPresets.Add(new ButtonPreset("settings", "Ajustes Win", "Sistema", "Abre la Configuración de Windows", "builtin", "", "settings"));

            // Audio
            AllPresets.Add(new ButtonPreset("switchaudio", "Cambiar Audio", "Audio", "Rota rápido entre tus salidas de audio", "builtin", "", "switchaudio"));
            AllPresets.Add(new ButtonPreset("volmute", "Silenciar PC", "Audio", "Silencia o activa el sonido general", "builtin", "", "volmute"));
            AllPresets.Add(new ButtonPreset("playpause", "Play / Pausa", "Audio", "Pausa o reanuda la reproducción actual", "builtin", "", "playpause"));
            AllPresets.Add(new ButtonPreset("nexttrack", "Siguiente", "Audio", "Salta a la pista siguiente", "builtin", "", "nexttrack"));
            AllPresets.Add(new ButtonPreset("prevtrack", "Anterior", "Audio", "Vuelve a la pista anterior", "builtin", "", "prevtrack"));

            // PCMonitor
            AllPresets.Add(new ButtonPreset("free", "Espacio libre", "PCMonitor", "Deja este lugar libre para configurar más adelante", "free", "", "free"));
            AllPresets.Add(new ButtonPreset("discordmute", "Silenciar Discord", "PCMonitor", "Silencia o activa tu micrófono en Discord", "builtin", "", "discordmute"));
            AllPresets.Add(new ButtonPreset("discorddeafen", "Ensordecer Discord", "PCMonitor", "Ensordece o activa el audio de Discord", "builtin", "", "discorddeafen"));
            AllPresets.Add(new ButtonPreset("discordvoice", "Discord Voz", "PCMonitor", "Abre directo el panel de sala de voz de Discord", "builtin", "", "discordvoice"));
            AllPresets.Add(new ButtonPreset("pip", "Vista Cine PiP", "PCMonitor", "Salta directo a la pantalla PiP en el celular", "builtin", "", "pip"));
            AllPresets.Add(new ButtonPreset("demo", "Modo Demo", "PCMonitor", "Activa o desactiva el simulador de métricas y partidos", "builtin", "", "demo"));

            // Apps y Webs
            AllPresets.Add(new ButtonPreset("xbox", "Xbox App", "Apps y Webs", "Abre o cierra la aplicación Xbox", "builtin", "", "xbox"));
            AllPresets.Add(new ButtonPreset("epic", "Epic Games", "Apps y Webs", "Abre o cierra Epic Games Launcher", "builtin", "", "epic"));
            AllPresets.Add(new ButtonPreset("ea", "EA App", "Apps y Webs", "Abre o cierra EA Desktop", "builtin", "", "ea"));
            AllPresets.Add(new ButtonPreset("preset_chrome", "Google Chrome", "Apps y Webs", "Abre o enfoca Google Chrome", "app", DetectChromePath(), "chrome"));
            AllPresets.Add(new ButtonPreset("preset_spotify", "Spotify", "Apps y Webs", "Abre la app de escritorio de Spotify", "url", "spotify:", "spotify"));
            AllPresets.Add(new ButtonPreset("preset_youtube", "YouTube", "Apps y Webs", "Abre youtube.com en tu navegador", "url", "https://www.youtube.com", "youtube"));
            AllPresets.Add(new ButtonPreset("preset_twitch", "Twitch", "Apps y Webs", "Abre twitch.tv en tu navegador", "url", "https://www.twitch.tv", "twitch"));
            AllPresets.Add(new ButtonPreset("preset_whatsapp", "WhatsApp Web", "Apps y Webs", "Abre web.whatsapp.com", "url", "https://web.whatsapp.com", "whatsapp"));
            AllPresets.Add(new ButtonPreset("preset_gemini", "Gemini", "Apps y Webs", "Abre gemini.google.com", "url", "https://gemini.google.com", "gemini"));
        }
    }
}
