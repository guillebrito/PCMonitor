using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== STATUS FORM SHELL, NAVIGATION & TAB 1 ====================
    partial class StatusForm : Form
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
        private bool SuppressStartupEvent = false;
        private CheckBox AutoUsbCheck;
        private NumericUpDown SleepSecInput;
        private Button ReapplyUsbBtn;

        // Footer
        private Button CopyBtn;
        private Button HideBtn;
        private Button ExitBtn;

        private System.Windows.Forms.Timer RefreshTimer;
        private System.Windows.Forms.Timer SleepSaveTimer;
        private System.Windows.Forms.Timer CopyFeedbackTimer;
        private int RefreshInFlight = 0;
        private string PrimaryUrl = "";

        // Cached reusable GDI fonts (disposed in Dispose)
        private Font BaseFont;
        private Font HeaderTitleFont;
        private Font HeaderSubFont;
        private Font BadgeFont;
        private Font NavBoldFont;
        private Font NavRegFont;
        private Font SubNavBoldFont;
        private Font SubNavRegFont;
        private Font MutedFont;
        private Font CheckFont;
        private Font BtnSecFont;
        private Font UrlFont;
        private Font DemoCheckFont;
        private Font ListItemBoldFont;
        private Font ListMetaBoldFont;
        private Font ListMetaRegFont;

        public StatusForm(Icon icon, MonitorAppContext ctx)
        {
            Ctx = ctx;
            Palette = UiPalette.FromTheme(Program.CurrentTheme);
            SelectedCityName = AppConfig.WeatherCity;
            SelectedCityLat = AppConfig.WeatherLat;
            SelectedCityLon = AppConfig.WeatherLon;

            InitFonts();

            this.Icon = icon;
            this.Text = "PCMonitor — Panel de Control";
            this.ClientSize = new Size(620, 562);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;
            this.Font = BaseFont;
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
            LoadHwAlertsUi();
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

            this.Load += delegate { RefreshInfo(); };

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

        private void InitFonts()
        {
            BaseFont = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            HeaderTitleFont = new Font("Segoe UI", 15.5f, FontStyle.Bold);
            HeaderSubFont = new Font("Segoe UI", 10.5f, FontStyle.Regular);
            BadgeFont = new Font("Segoe UI", 7.8f, FontStyle.Bold);
            NavBoldFont = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            NavRegFont = new Font("Segoe UI", 9.2f, FontStyle.Regular);
            SubNavBoldFont = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            SubNavRegFont = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            MutedFont = new Font("Segoe UI", 8.4f, FontStyle.Regular);
            CheckFont = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            BtnSecFont = new Font("Segoe UI", 8.6f, FontStyle.Regular);
            UrlFont = new Font("Consolas", 9.8f, FontStyle.Bold);
            DemoCheckFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            ListItemBoldFont = new Font("Segoe UI", 8.6f, FontStyle.Bold);
            ListMetaBoldFont = new Font("Segoe UI", 7.4f, FontStyle.Bold);
            ListMetaRegFont = new Font("Segoe UI", 7.4f, FontStyle.Regular);
        }

        private static void DisposeFont(ref Font f)
        {
            if (f != null)
            {
                try { f.Dispose(); } catch { }
                f = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (RefreshTimer != null)
                {
                    try { RefreshTimer.Stop(); } catch { }
                    try { RefreshTimer.Dispose(); } catch { }
                    RefreshTimer = null;
                }
                if (SleepSaveTimer != null)
                {
                    bool pendingSave = SleepSaveTimer.Enabled;
                    try { SleepSaveTimer.Stop(); } catch { }
                    try { SleepSaveTimer.Dispose(); } catch { }
                    SleepSaveTimer = null;
                    if (pendingSave)
                    {
                        try { AppConfig.Save(Program.BaseDir); } catch { }
                    }
                }
                if (CopyFeedbackTimer != null)
                {
                    try { CopyFeedbackTimer.Stop(); } catch { }
                    try { CopyFeedbackTimer.Dispose(); } catch { }
                    CopyFeedbackTimer = null;
                }
            }
            base.Dispose(disposing);
            if (disposing)
            {
                DisposeFont(ref BaseFont);
                DisposeFont(ref HeaderTitleFont);
                DisposeFont(ref HeaderSubFont);
                DisposeFont(ref BadgeFont);
                DisposeFont(ref NavBoldFont);
                DisposeFont(ref NavRegFont);
                DisposeFont(ref SubNavBoldFont);
                DisposeFont(ref SubNavRegFont);
                DisposeFont(ref MutedFont);
                DisposeFont(ref CheckFont);
                DisposeFont(ref BtnSecFont);
                DisposeFont(ref UrlFont);
                DisposeFont(ref DemoCheckFont);
                DisposeFont(ref ListItemBoldFont);
                DisposeFont(ref ListMetaBoldFont);
                DisposeFont(ref ListMetaRegFont);
            }
        }

        private void BuildHeader()
        {
            TopAccentBar = new Panel();
            TopAccentBar.Location = new Point(0, 0);
            TopAccentBar.Size = new Size(620, 3);
            this.Controls.Add(TopAccentBar);

            HeaderTitleLbl = new Label();
            HeaderTitleLbl.Text = "PCMonitor";
            HeaderTitleLbl.Font = HeaderTitleFont;
            HeaderTitleLbl.Location = new Point(16, 12);
            HeaderTitleLbl.AutoSize = true;
            this.Controls.Add(HeaderTitleLbl);

            HeaderSubLbl = new Label();
            HeaderSubLbl.Text = "Panel de Control";
            HeaderSubLbl.Font = HeaderSubFont;
            HeaderSubLbl.Location = new Point(Math.Max(144, HeaderTitleLbl.Right + 8), 18);
            HeaderSubLbl.AutoSize = true;
            this.Controls.Add(HeaderSubLbl);

            DemoBadgeLbl = new Label();
            DemoBadgeLbl.Text = "DEMO ACTIVO";
            DemoBadgeLbl.Font = BadgeFont;
            DemoBadgeLbl.TextAlign = ContentAlignment.MiddleCenter;
            DemoBadgeLbl.Location = new Point(392, 17);
            DemoBadgeLbl.Size = new Size(92, 22);
            DemoBadgeLbl.Visible = false;
            this.Controls.Add(DemoBadgeLbl);

            ThemeBadgeLbl = new Label();
            ThemeBadgeLbl.Text = Palette.DisplayName;
            ThemeBadgeLbl.Font = BadgeFont;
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
                btn.Font = NavBoldFont;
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
                TopTabButtons[i].Font = active ? NavBoldFont : NavRegFont;
                TopTabLines[i].BackColor = active ? Palette.Accent : Palette.Border;
                if (TopTabPanels[i] != null) TopTabPanels[i].BackColor = Palette.Bg;
            }
        }

        // ==================== SHARED CONTROL BUILDERS ====================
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
                hdr.Font = SubNavBoldFont;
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
            lbl.Font = MutedFont;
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
            lbl.Font = BaseFont;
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
            cb.Font = CheckFont;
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
                btn.Font = SubNavBoldFont;
                btn.FlatAppearance.BorderSize = 0;
                PrimaryButtons.Add(btn);
            }
            else if (style == "danger")
            {
                btn.Font = SubNavBoldFont;
                btn.FlatAppearance.BorderSize = 1;
                DangerButtons.Add(btn);
            }
            else
            {
                btn.Font = BtnSecFont;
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
                if (e.Index < 0)
                {
                    using (SolidBrush emptyBr = new SolidBrush(Palette.Input))
                    {
                        e.Graphics.FillRectangle(emptyBr, e.Bounds);
                    }
                    return;
                }
                bool selected = cb.Enabled && ((e.State & DrawItemState.Selected) == DrawItemState.Selected);
                Color bg = selected ? Palette.BtnHover : Palette.Input;
                Color fg = !cb.Enabled ? Palette.Muted : (selected ? Palette.Accent : Palette.Text);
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
            UrlBox.ScrollBars = ScrollBars.Vertical;
            UrlBox.BorderStyle = BorderStyle.None;
            UrlBox.Font = UrlFont;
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
                if (SuppressStartupEvent) return;
                Program.SetStartupEnabled(StartupCheck.Checked);
                Ctx.SyncStartupMenu();
            };

            AutoUsbCheck = MakeCheck(sysCard, "Detectar celular USB (IP fija ADB + encender pantalla)", 14, 106, 520);
            AutoUsbCheck.Checked = AppConfig.AutoUsbAdb;
            AutoUsbCheck.CheckedChanged += delegate
            {
                AppConfig.AutoUsbAdb = AutoUsbCheck.Checked;
                if (ReapplyUsbBtn != null) ReapplyUsbBtn.Enabled = AutoUsbCheck.Checked;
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
            SleepSaveTimer = new System.Windows.Forms.Timer();
            SleepSaveTimer.Interval = 400;
            SleepSaveTimer.Tick += delegate
            {
                if (SleepSaveTimer != null) SleepSaveTimer.Stop();
                AppConfig.Save(Program.BaseDir);
            };
            SleepSecInput.ValueChanged += delegate
            {
                AppConfig.DisconnectSleepSeconds = (int)SleepSecInput.Value;
                if (SleepSaveTimer != null)
                {
                    SleepSaveTimer.Stop();
                    SleepSaveTimer.Start();
                }
            };
            sysCard.Controls.Add(SleepSecInput);
            InputControls.Add(SleepSecInput);

            ReapplyUsbBtn = MakeButton(sysCard, "Forzar IP fija USB (ADB)", 14, 174, 210, 32, "secondary");
            ReapplyUsbBtn.Enabled = AutoUsbCheck.Checked;
            ReapplyUsbBtn.Click += delegate
            {
                UsbPhoneWatcher.ForceReapplyNow();
                RefreshInfo();
            };
        }

        // ==================== FOOTER ====================
        private void BuildFooter()
        {
            CopyBtn = MakeButton(this, "Copiar URL USB", 14, 514, 162, 34, "primary");
            CopyFeedbackTimer = new System.Windows.Forms.Timer();
            CopyFeedbackTimer.Interval = 1500;
            CopyFeedbackTimer.Tick += delegate
            {
                if (CopyFeedbackTimer != null) CopyFeedbackTimer.Stop();
                if (CopyBtn != null && !CopyBtn.IsDisposed) CopyBtn.Text = "Copiar URL USB";
            };
            CopyBtn.Click += delegate
            {
                try
                {
                    if (!string.IsNullOrEmpty(PrimaryUrl))
                    {
                        Clipboard.SetText(PrimaryUrl);
                        CopyBtn.Text = "¡Copiada!";
                        if (CopyFeedbackTimer != null)
                        {
                            CopyFeedbackTimer.Stop();
                            CopyFeedbackTimer.Start();
                        }
                    }
                }
                catch { }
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
                DangerButtons[i].FlatAppearance.MouseOverBackColor = Palette.DangerBorder;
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
            UpdateColorSwatchPreview();

            if (Ctx != null) Ctx.SyncMenuTheme(Palette.Id);
            this.Invalidate(true);
        }

        public void SyncStartupCheckbox()
        {
            SuppressStartupEvent = true;
            try
            {
                StartupCheck.Checked = Program.IsStartupEnabled();
            }
            finally
            {
                SuppressStartupEvent = false;
            }
        }

        public void SyncDemoUi()
        {
            bool on = DemoSimulator.Enabled;
            bool changed = false;
            SuppressDemoEvent = true;
            try
            {
                if (DemoModeCheck != null && DemoModeCheck.Checked != on)
                {
                    DemoModeCheck.Checked = on;
                    changed = true;
                }
            }
            finally
            {
                SuppressDemoEvent = false;
            }
            if (changed && DemoFeedbackLbl != null)
            {
                DemoFeedbackLbl.Text = on ? "Modo Demo ACTIVADO. El celular muestra datos simulados." : "Modo Demo desactivado. Volvió a telemetría real.";
            }
            if (DemoBadgeLbl != null) DemoBadgeLbl.Visible = on;
            if (Ctx != null) Ctx.SyncDemoMenu();
        }

        public void RefreshInfo()
        {
            if (this.IsDisposed || this.Disposing) return;
            if (Interlocked.CompareExchange(ref RefreshInFlight, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string primary = "";
                string urlText = "";
                string statusText = "";
                bool ok = false;
                try
                {
                    List<string> urls = Program.GetLocalUrls(out primary);
                    urlText = urls.Count > 0 ? string.Join(Environment.NewLine, urls.ToArray()) : primary;
                    statusText = Program.GetStatusSummary();
                    ok = true;
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref RefreshInFlight, 0);
                }

                if (!ok || this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
                try
                {
                    this.BeginInvoke(new MethodInvoker(delegate
                    {
                        if (this.IsDisposed || this.Disposing) return;
                        if (!string.IsNullOrEmpty(primary)) PrimaryUrl = primary;
                        if (UrlBox != null && !UrlBox.IsDisposed && !string.Equals(UrlBox.Text, urlText, StringComparison.Ordinal))
                        {
                            UrlBox.Text = urlText;
                        }
                        if (StatusLabel != null && !StatusLabel.IsDisposed && !string.Equals(StatusLabel.Text, statusText, StringComparison.Ordinal))
                        {
                            StatusLabel.Text = statusText;
                        }
                    }));
                }
                catch { }
            });
        }
    }
}
