using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== STATUS FORM SHELL, SIDEBAR & ESTADO VIEW ====================
    partial class StatusForm : Form
    {
        private MonitorAppContext Ctx;
        private UiPalette Palette;

        // Chrome & sidebar navigation (resizable matte desktop shell)
        private Panel SidebarPanel;
        private Panel SidebarRightBorder;
        private Label BrandTitleLbl;
        private Panel SidebarStatusDot;
        private Label SidebarStatusLbl;
        private Label SidebarDemoPill;
        private Panel SidebarTopDivider;
        private Panel SidebarBottomHost;
        private Panel SidebarBottomDivider;
        private NavItemButton[] NavItems;
        private FlatButton HideBtn;
        private FlatButton ExitBtn;

        private Panel ContentHostPanel;
        private Panel[] TopTabPanels;
        private int ActiveTopTab = 0;

        // Theme tracking collections
        private List<CardPanel> Cards = new List<CardPanel>();
        private List<CardPanel> AccentCards = new List<CardPanel>();
        private List<Panel> DividerPanels = new List<Panel>();
        private List<Label> HeadingLabels = new List<Label>();
        private List<Label> MutedLabels = new List<Label>();
        private List<Label> BodyLabels = new List<Label>();
        private List<CheckBox> StyledChecks = new List<CheckBox>();
        private List<Button> SecondaryButtons = new List<Button>();
        private List<Button> PrimaryButtons = new List<Button>();
        private List<Button> DangerButtons = new List<Button>();
        private List<FlatButton> FlatButtons = new List<FlatButton>();
        private List<FlatToggle> FlatToggles = new List<FlatToggle>();
        private List<FlatInputHost> InputHosts = new List<FlatInputHost>();
        private List<Control> InputControls = new List<Control>();
        private List<Panel> InputBorders = new List<Panel>();

        // View 0: Estado y conexión
        private Label StatusPageTitleLbl;
        private Label StatusPageSubLbl;
        private Panel StatusPageDivider;
        private CardPanel ConnCard;
        private Label ConnCardSubLbl;
        private FlatInputHost UrlHost;
        private TextBox UrlBox;
        private FlatButton CopyBtn;
        private Panel ConnStatusDot;
        private Label StatusLabel;

        private CardPanel SysCard;
        private FlatToggle StartupToggle;
        private bool SuppressStartupEvent = false;
        private FlatToggle AutoUsbToggle;
        private Label SleepSecLbl;
        private FlatInputHost SleepSecHost;
        private NumericUpDown SleepSecInput;
        private FlatButton ReapplyUsbBtn;

        private CardPanel ThemeCard;
        private Label ThemeCardSubLbl;
        private FlatButton ThemeSlateBtn;
        private FlatButton ThemeMossBtn;
        private FlatButton ThemeStealthBtn;
        private Panel StatusBottomSpacer;

        private bool LastConnOk = true;
        private Color StatusDotColor;

        private System.Windows.Forms.Timer RefreshTimer;
        private System.Windows.Forms.Timer SleepSaveTimer;
        private System.Windows.Forms.Timer CopyFeedbackTimer;
        private int RefreshInFlight = 0;
        private string PrimaryUrl = "";

        // Strict 4 font sizes / 2 weights (disposed in Dispose)
        private Font DisplayFont;   // 15pt Bold   (page headers)
        private Font TitleFont;     // 12pt Bold   (section headers & brand)
        private Font BodyFont;      // 9.5pt Reg   (body copy & inputs)
        private Font BodyBoldFont;  // 9.5pt Bold  (strong body / buttons)
        private Font MetaFont;      // 8.5pt Reg   (hints & metadata)
        private Font MetaBoldFont;  // 8.5pt Bold  (badges & compact headers)
        private Font MonoFont;      // 9.5pt Reg   (URLs, hex color, ports)

        public StatusForm(Icon icon, MonitorAppContext ctx)
        {
            Ctx = ctx;
            Palette = UiPalette.FromTheme(Program.CurrentTheme);
            StatusDotColor = Palette.Ok;
            SelectedCityName = AppConfig.WeatherCity;
            SelectedCityLat = AppConfig.WeatherLat;
            SelectedCityLon = AppConfig.WeatherLon;

            InitFonts();

            this.Icon = icon;
            this.Text = "PCMonitor — Panel de Control";
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.ClientSize = new Size(1020, 680);
            this.MinimumSize = new Size(920, 620);
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.KeyPreview = true;
            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;
            this.Font = BodyFont;
            this.DoubleBuffered = true;

            BuildShellLayout();
            BuildViewStatus(TopTabPanels[0]);
            BuildViewDeckAndRules(TopTabPanels[1]);
            BuildViewWeatherAndFootball(TopTabPanels[2]);
            BuildViewHwAlerts(TopTabPanels[3]);
            BuildTabDemo(TopTabPanels[4]);

            LoadButtonsFromConfig();
            LoadRulesFromConfig();
            LoadTeamsUi();
            LoadHwAlertsUi();

            SelectTopTab(0);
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
                    if (!ConfirmHideWithUnsavedCheck())
                    {
                        e.Cancel = true;
                        return;
                    }
                    e.Cancel = true;
                    this.Hide();
                }
            };

            RefreshInfo();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { ThemeHelper.ApplyDarkTitleBar(this.Handle); } catch { }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.D1) || keyData == (Keys.Control | Keys.NumPad1))
            {
                SelectTopTab(0);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D2) || keyData == (Keys.Control | Keys.NumPad2))
            {
                SelectTopTab(1);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D3) || keyData == (Keys.Control | Keys.NumPad3))
            {
                SelectTopTab(2);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D4) || keyData == (Keys.Control | Keys.NumPad4))
            {
                SelectTopTab(3);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D5) || keyData == (Keys.Control | Keys.NumPad5))
            {
                SelectTopTab(4);
                return true;
            }
            if (keyData == (Keys.Control | Keys.S))
            {
                SaveActiveDirtyView();
                return true;
            }
            if (keyData == Keys.Escape)
            {
                if (ConfirmHideWithUnsavedCheck())
                {
                    this.Hide();
                }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool ConfirmHideWithUnsavedCheck()
        {
            if (!HasUnsavedChanges()) return true;
            DialogResult res = MessageBox.Show(
                this,
                "Tenés cambios sin guardar.\n\n" +
                "• Sí: Guardar todos los cambios y ocultar\n" +
                "• No: Descartar cambios y ocultar\n" +
                "• Cancelar: Seguir editando",
                "Cambios sin guardar",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Warning
            );
            if (res == DialogResult.Cancel) return false;
            if (res == DialogResult.Yes)
            {
                return SaveAllDirtyViews();
            }
            DiscardAllDirtyViews();
            return true;
        }

        private void InitFonts()
        {
            DisplayFont = new Font("Segoe UI", 15.0f, FontStyle.Bold);
            TitleFont = new Font("Segoe UI", 12.0f, FontStyle.Bold);
            BodyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            BodyBoldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            MetaFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            MetaBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            MonoFont = new Font("Consolas", 9.5f, FontStyle.Regular);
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
                DisposeFont(ref DisplayFont);
                DisposeFont(ref TitleFont);
                DisposeFont(ref BodyFont);
                DisposeFont(ref BodyBoldFont);
                DisposeFont(ref MetaFont);
                DisposeFont(ref MetaBoldFont);
                DisposeFont(ref MonoFont);
            }
        }

        // ==================== SHELL: SIDEBAR + CONTENT HOST ====================
        private void BuildShellLayout()
        {
            // Right content host (must be added before Left dock in WinForms z-order? Add Fill first, then Left!)
            ContentHostPanel = new Panel();
            ContentHostPanel.Dock = DockStyle.Fill;
            ContentHostPanel.BackColor = Palette.Bg;
            ContentHostPanel.AutoScroll = true;
            this.Controls.Add(ContentHostPanel);

            // Left sidebar
            SidebarPanel = new Panel();
            SidebarPanel.Dock = DockStyle.Left;
            SidebarPanel.Width = 200;
            SidebarPanel.BackColor = Palette.Card;
            this.Controls.Add(SidebarPanel);

            SidebarRightBorder = new Panel();
            SidebarRightBorder.Dock = DockStyle.Right;
            SidebarRightBorder.Width = 1;
            SidebarRightBorder.BackColor = Palette.Border;
            SidebarPanel.Controls.Add(SidebarRightBorder);
            DividerPanels.Add(SidebarRightBorder);

            // Brand header block
            BrandTitleLbl = new Label();
            BrandTitleLbl.Text = "PCMonitor";
            BrandTitleLbl.Font = TitleFont;
            BrandTitleLbl.Location = new Point(16, 18);
            BrandTitleLbl.AutoSize = true;
            SidebarPanel.Controls.Add(BrandTitleLbl);

            SidebarStatusDot = new Panel();
            SidebarStatusDot.Location = new Point(18, 47);
            SidebarStatusDot.Size = new Size(8, 8);
            SidebarStatusDot.Paint += delegate(object sender, PaintEventArgs e)
            {
                PaintStatusDot(e.Graphics, SidebarStatusDot.ClientRectangle, StatusDotColor);
            };
            SidebarPanel.Controls.Add(SidebarStatusDot);

            SidebarStatusLbl = new Label();
            SidebarStatusLbl.Text = "Activo · :" + Program.Port;
            SidebarStatusLbl.Font = MetaFont;
            SidebarStatusLbl.Location = new Point(32, 43);
            SidebarStatusLbl.Size = new Size(156, 18);
            SidebarPanel.Controls.Add(SidebarStatusLbl);
            MutedLabels.Add(SidebarStatusLbl);

            SidebarDemoPill = new Label();
            SidebarDemoPill.Text = "DEMO ACTIVO";
            SidebarDemoPill.Font = MetaBoldFont;
            SidebarDemoPill.TextAlign = ContentAlignment.MiddleCenter;
            SidebarDemoPill.Location = new Point(16, 66);
            SidebarDemoPill.Size = new Size(102, 20);
            SidebarDemoPill.Visible = false;
            SidebarPanel.Controls.Add(SidebarDemoPill);

            SidebarTopDivider = new Panel();
            SidebarTopDivider.Location = new Point(12, 96);
            SidebarTopDivider.Size = new Size(175, 1);
            SidebarPanel.Controls.Add(SidebarTopDivider);
            DividerPanels.Add(SidebarTopDivider);

            // 5 navigation items (36px tall, 8px gap)
            string[] labels = new string[] { "Estado", "Botonera", "Clima y Fútbol", "Alertas HW", "Simulador Demo" };
            string[] icons = new string[] { "status", "deck", "weather", "alerts", "demo" };
            NavItems = new NavItemButton[5];
            TopTabPanels = new Panel[5];

            int navY = 110;
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                NavItemButton item = new NavItemButton();
                item.LabelText = labels[i];
                item.IconKey = icons[i];
                item.Font = BodyFont;
                item.Location = new Point(12, navY);
                item.Size = new Size(175, 36);
                item.ItemClick += delegate { SelectTopTab(idx); };
                SidebarPanel.Controls.Add(item);
                NavItems[i] = item;
                navY += 44; // 36 + 8 gap

                Panel page = new Panel();
                page.Dock = DockStyle.Fill;
                page.AutoScroll = true;
                page.Visible = false;
                page.BackColor = Palette.Bg;
                ContentHostPanel.Controls.Add(page);
                TopTabPanels[i] = page;
            }

            // Bottom pinned footer actions inside sidebar
            SidebarBottomHost = new Panel();
            SidebarBottomHost.Dock = DockStyle.Bottom;
            SidebarBottomHost.Height = 98;
            SidebarPanel.Controls.Add(SidebarBottomHost);

            SidebarBottomDivider = new Panel();
            SidebarBottomDivider.Location = new Point(12, 0);
            SidebarBottomDivider.Size = new Size(175, 1);
            SidebarBottomHost.Controls.Add(SidebarBottomDivider);
            DividerPanels.Add(SidebarBottomDivider);

            HideBtn = MakeFlatButton(SidebarBottomHost, "Ocultar a bandeja", 12, 12, 175, 34, "ghost");
            HideBtn.Click += delegate
            {
                if (ConfirmHideWithUnsavedCheck())
                {
                    this.Hide();
                }
            };

            ExitBtn = MakeFlatButton(SidebarBottomHost, "Cerrar app", 12, 52, 175, 34, "danger");
            ExitBtn.Click += delegate { Ctx.ExitApp(); };
        }

        private static void PaintStatusDot(Graphics g, Rectangle rect, Color color)
        {
            SmoothingMode prev = g.SmoothingMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush br = new SolidBrush(color))
                {
                    g.FillEllipse(br, 0, 0, rect.Width - 1, rect.Height - 1);
                }
            }
            finally
            {
                g.SmoothingMode = prev;
            }
        }

        private void SelectTopTab(int index)
        {
            if (index < 0 || index >= TopTabPanels.Length) return;
            ActiveTopTab = index;
            for (int i = 0; i < TopTabPanels.Length; i++)
            {
                TopTabPanels[i].Visible = (i == index);
            }
            UpdateNavColors();
        }

        private void UpdateNavColors()
        {
            if (SidebarPanel != null)
            {
                SidebarPanel.BackColor = Palette.Card;
            }
            if (SidebarBottomHost != null)
            {
                SidebarBottomHost.BackColor = Palette.Card;
            }
            if (ContentHostPanel != null)
            {
                ContentHostPanel.BackColor = Palette.Bg;
            }
            if (NavItems != null)
            {
                for (int i = 0; i < NavItems.Length; i++)
                {
                    NavItems[i].Active = (i == ActiveTopTab);
                    NavItems[i].ApplyPalette(Palette);
                    NavItems[i].Invalidate();
                }
            }
            if (TopTabPanels != null)
            {
                for (int i = 0; i < TopTabPanels.Length; i++)
                {
                    if (TopTabPanels[i] != null) TopTabPanels[i].BackColor = Palette.Bg;
                }
            }
        }

        // ==================== SHARED CONTROL BUILDERS ====================
        private FlatButton MakeFlatButton(Control parent, string text, int x, int y, int w, int h, string variant)
        {
            FlatButton btn = new FlatButton();
            btn.Text = text;
            btn.Variant = variant;
            btn.Font = (variant == "primary" || variant == "segmented-active") ? BodyBoldFont : BodyFont;
            btn.Location = new Point(x, y);
            btn.Size = new Size(w, h);
            btn.ApplyPalette(Palette);
            parent.Controls.Add(btn);
            FlatButtons.Add(btn);
            return btn;
        }

        private FlatToggle MakeFlatToggle(Control parent, string label, int x, int y, int w, int h)
        {
            FlatToggle t = new FlatToggle();
            t.LabelText = label;
            t.Font = BodyFont;
            t.Location = new Point(x, y);
            t.Size = new Size(w, h);
            t.ApplyPalette(Palette);
            parent.Controls.Add(t);
            FlatToggles.Add(t);
            return t;
        }

        private FlatInputHost MakeInputHost(Control parent, Control inner, int x, int y, int w, int h)
        {
            FlatInputHost host = new FlatInputHost();
            host.Location = new Point(x, y);
            host.Size = new Size(w, h);
            host.ApplyPalette(Palette);
            if (inner != null)
            {
                inner.BackColor = Palette.Input;
                inner.ForeColor = Palette.Text;
                if (inner.Parent == null)
                {
                    inner.Dock = DockStyle.Fill;
                    host.Controls.Add(inner);
                }
                if (!InputControls.Contains(inner)) InputControls.Add(inner);
            }
            host.BindInput(inner);
            parent.Controls.Add(host);
            InputHosts.Add(host);
            return host;
        }

        // Compatibility helpers (also clean for StatusForm.Demo.cs if it calls them)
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
                hdr.Font = TitleFont;
                hdr.Location = new Point(20, 14);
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
            lbl.Font = MetaFont;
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
            lbl.Font = BodyFont;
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
            cb.Font = BodyFont;
            cb.Location = new Point(x, y);
            if (w > 0) cb.Size = new Size(w, 24);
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
                btn.Font = BodyBoldFont;
                btn.FlatAppearance.BorderSize = 0;
                PrimaryButtons.Add(btn);
            }
            else if (style == "danger")
            {
                btn.Font = BodyBoldFont;
                btn.FlatAppearance.BorderSize = 1;
                DangerButtons.Add(btn);
            }
            else
            {
                btn.Font = BodyFont;
                btn.FlatAppearance.BorderSize = 1;
                SecondaryButtons.Add(btn);
            }
            parent.Controls.Add(btn);
            return btn;
        }

        private void AttachDarkCombo(ComboBox cb)
        {
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = 22;
            cb.FlatStyle = FlatStyle.Flat;
            cb.Font = BodyFont;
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
                Color bg = selected ? Palette.Elevated : Palette.Input;
                Color fg = !cb.Enabled ? Palette.TextDisabled : (selected ? Palette.Accent : Palette.Text);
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
                    new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height),
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                );
            };
            InputControls.Add(cb);
        }

        // ==================== VIEW 0: ESTADO Y CONEXIÓN ====================
        private void BuildViewStatus(Panel tab)
        {
            StatusPageTitleLbl = new Label();
            StatusPageTitleLbl.Text = "Estado y conexión";
            StatusPageTitleLbl.Font = DisplayFont;
            StatusPageTitleLbl.Location = new Point(28, 22);
            StatusPageTitleLbl.AutoSize = true;
            tab.Controls.Add(StatusPageTitleLbl);
            BodyLabels.Add(StatusPageTitleLbl);

            StatusPageSubLbl = MakeMutedLabel(
                tab,
                "Dirección del servidor local, inicio automático y detección USB vía ADB.",
                28, 52, 680, 20
            );
            StatusPageSubLbl.Font = BodyFont;

            StatusPageDivider = new Panel();
            StatusPageDivider.Location = new Point(28, 80);
            StatusPageDivider.Size = new Size(720, 1);
            tab.Controls.Add(StatusPageDivider);
            DividerPanels.Add(StatusPageDivider);

            // Connection card
            ConnCard = MakeCard(tab, 28, 98, 720, 178, "Conexión del servidor", false);
            ConnCardSubLbl = MakeMutedLabel(
                ConnCard,
                "IP fija USB vía ADB primero; direcciones Wi-Fi / LAN como respaldo.",
                20, 40, 680, 18
            );

            UrlBox = new TextBox();
            UrlBox.Multiline = true;
            UrlBox.ReadOnly = true;
            UrlBox.ScrollBars = ScrollBars.Vertical;
            UrlBox.BorderStyle = BorderStyle.None;
            UrlBox.Font = MonoFont;
            UrlHost = MakeInputHost(ConnCard, UrlBox, 20, 64, 514, 70);

            CopyBtn = MakeFlatButton(ConnCard, "Copiar URL USB", 546, 64, 154, 38, "primary");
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

            ConnStatusDot = new Panel();
            ConnStatusDot.Location = new Point(20, 149);
            ConnStatusDot.Size = new Size(8, 8);
            ConnStatusDot.Paint += delegate(object sender, PaintEventArgs e)
            {
                PaintStatusDot(e.Graphics, ConnStatusDot.ClientRectangle, StatusDotColor);
            };
            ConnCard.Controls.Add(ConnStatusDot);

            StatusLabel = new Label();
            StatusLabel.Text = "Iniciando...";
            StatusLabel.Font = MetaFont;
            StatusLabel.Location = new Point(34, 144);
            StatusLabel.Size = new Size(666, 20);
            ConnCard.Controls.Add(StatusLabel);
            MutedLabels.Add(StatusLabel);

            // System card
            SysCard = MakeCard(tab, 28, 294, 720, 198, "Sistema y conexión USB", false);

            StartupToggle = MakeFlatToggle(SysCard, "Iniciar con Windows (minimizado en iconos ocultos)", 20, 48, 660, 28);
            StartupToggle.SetCheckedSilent(Program.IsStartupEnabled());
            StartupToggle.CheckedChanged += delegate
            {
                if (SuppressStartupEvent) return;
                Program.SetStartupEnabled(StartupToggle.Checked);
                if (Ctx != null) Ctx.SyncStartupMenu();
            };

            AutoUsbToggle = MakeFlatToggle(SysCard, "Detectar celular USB (IP fija ADB + encender pantalla)", 20, 86, 660, 28);
            AutoUsbToggle.SetCheckedSilent(AppConfig.AutoUsbAdb);
            AutoUsbToggle.CheckedChanged += delegate
            {
                AppConfig.AutoUsbAdb = AutoUsbToggle.Checked;
                if (ReapplyUsbBtn != null) ReapplyUsbBtn.Enabled = AutoUsbToggle.Checked;
                AppConfig.Save(Program.BaseDir);
                if (AutoUsbToggle.Checked) UsbPhoneWatcher.ForceReapplyNow();
                RefreshInfo();
            };

            SleepSecLbl = MakeBodyLabel(SysCard, "Apagar pantalla al desconectar USB (seg):", 20, 134);

            SleepSecInput = new NumericUpDown();
            SleepSecInput.Minimum = 5;
            SleepSecInput.Maximum = 300;
            SleepSecInput.Value = Math.Max(5, Math.Min(300, AppConfig.DisconnectSleepSeconds));
            SleepSecInput.BorderStyle = BorderStyle.None;
            SleepSecInput.Font = BodyFont;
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
            SleepSecHost = MakeInputHost(SysCard, SleepSecInput, 294, 130, 96, 30);

            ReapplyUsbBtn = MakeFlatButton(SysCard, "Forzar IP fija USB", 406, 128, 172, 34, "secondary");
            ReapplyUsbBtn.Enabled = AutoUsbToggle.Checked;
            ReapplyUsbBtn.Click += delegate
            {
                UsbPhoneWatcher.ForceReapplyNow();
                RefreshInfo();
            };

            // Theme card
            ThemeCard = MakeCard(tab, 28, 508, 720, 122, "Apariencia — Tema", false);
            ThemeCardSubLbl = MakeMutedLabel(
                ThemeCard,
                "Cambia paleta y formas en la PC y el celular al instante.",
                20, 40, 680, 18
            );

            ThemeSlateBtn = MakeFlatButton(ThemeCard, "Matte Slate · Técnico", 20, 66, 220, 38, "primary");
            ThemeSlateBtn.Click += delegate { SelectAppTheme("slate"); };

            ThemeMossBtn = MakeFlatButton(ThemeCard, "Moss Carbon · Verde", 250, 66, 220, 38, "secondary");
            ThemeMossBtn.Click += delegate { SelectAppTheme("moss"); };

            ThemeStealthBtn = MakeFlatButton(ThemeCard, "Midnight Stealth · Noche", 480, 66, 220, 38, "secondary");
            ThemeStealthBtn.Click += delegate { SelectAppTheme("stealth"); };

            StatusBottomSpacer = new Panel();
            StatusBottomSpacer.BackColor = Color.Transparent;
            StatusBottomSpacer.SetBounds(28, 644, 10, 20);
            tab.Controls.Add(StatusBottomSpacer);

            tab.Resize += delegate { LayoutStatusView(tab); };
            LayoutStatusView(tab);
        }

        private void LayoutStatusView(Panel tab)
        {
            if (ConnCard == null || SysCard == null) return;
            int pad = 28;
            int contentW = Math.Max(620, Math.Min(780, tab.ClientSize.Width - pad * 2));
            StatusPageDivider.SetBounds(pad, 80, contentW, 1);

            ConnCard.SetBounds(pad, 98, contentW, 178);
            int innerW = contentW - 40;
            ConnCardSubLbl.Size = new Size(innerW, 18);
            int copyW = 154;
            int gap = 12;
            int urlW = Math.Max(260, innerW - copyW - gap);
            UrlHost.SetBounds(20, 64, urlW, 70);
            CopyBtn.SetBounds(20 + urlW + gap, 64, copyW, 38);
            StatusLabel.SetBounds(34, 144, innerW - 14, 20);

            SysCard.SetBounds(pad, 294, contentW, 198);
            StartupToggle.SetBounds(20, 48, innerW, 28);
            AutoUsbToggle.SetBounds(20, 86, innerW, 28);
            SleepSecLbl.Location = new Point(20, 135);
            SleepSecHost.SetBounds(294, 130, 96, 30);
            ReapplyUsbBtn.SetBounds(406, 128, 172, 34);

            if (ThemeCard != null)
            {
                ThemeCard.SetBounds(pad, 508, contentW, 122);
                ThemeCardSubLbl.Size = new Size(innerW, 18);
                int tGap = 10;
                int tBtnW = Math.Max(140, (innerW - tGap * 2) / 3);
                ThemeSlateBtn.SetBounds(20, 66, tBtnW, 38);
                ThemeMossBtn.SetBounds(20 + tBtnW + tGap, 66, tBtnW, 38);
                ThemeStealthBtn.SetBounds(20 + (tBtnW + tGap) * 2, 66, innerW - (tBtnW + tGap) * 2, 38);
            }
            if (StatusBottomSpacer != null) StatusBottomSpacer.SetBounds(pad, 644, 10, 20);
        }

        public void SelectAppTheme(string themeId)
        {
            Program.SetTheme(themeId);
            ApplyFormTheme(Program.CurrentTheme);
        }

        // ==================== LIVE DYNAMIC THEME ====================
        public void ApplyFormTheme(string themeId)
        {
            Palette = UiPalette.FromTheme(themeId);
            StatusDotColor = LastConnOk ? Palette.Ok : Palette.DangerText;

            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;

            if (BrandTitleLbl != null) BrandTitleLbl.ForeColor = Palette.Text;
            if (SidebarDemoPill != null)
            {
                SidebarDemoPill.BackColor = Palette.AccentDim;
                SidebarDemoPill.ForeColor = Palette.Accent;
            }
            if (SidebarStatusDot != null) SidebarStatusDot.Invalidate();
            if (ConnStatusDot != null) ConnStatusDot.Invalidate();

            UpdateNavColors();

            for (int i = 0; i < DividerPanels.Count; i++)
            {
                DividerPanels[i].BackColor = Palette.Border;
            }
            for (int i = 0; i < Cards.Count; i++)
            {
                Cards[i].BackColor = Palette.Card;
                Cards[i].FillColor = Palette.Card;
                Cards[i].BorderColor = Palette.Border;
                Cards[i].CornerRadius = Palette.CardRadius;
                Cards[i].Invalidate();
            }
            for (int i = 0; i < AccentCards.Count; i++)
            {
                AccentCards[i].BackColor = Palette.Card;
                AccentCards[i].FillColor = Palette.Card;
                AccentCards[i].BorderColor = Palette.BorderStrong;
                AccentCards[i].CornerRadius = Palette.CardRadius;
                AccentCards[i].Invalidate();
            }
            for (int i = 0; i < HeadingLabels.Count; i++)
            {
                HeadingLabels[i].ForeColor = Palette.Text;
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
            if (ThemeSlateBtn != null) ThemeSlateBtn.Variant = (Palette.Id == "slate") ? "primary" : "secondary";
            if (ThemeMossBtn != null) ThemeMossBtn.Variant = (Palette.Id == "moss") ? "primary" : "secondary";
            if (ThemeStealthBtn != null) ThemeStealthBtn.Variant = (Palette.Id == "stealth") ? "primary" : "secondary";
            for (int i = 0; i < FlatButtons.Count; i++)
            {
                FlatButtons[i].ApplyPalette(Palette);
                FlatButtons[i].Invalidate();
            }
            for (int i = 0; i < FlatToggles.Count; i++)
            {
                FlatToggles[i].ApplyPalette(Palette);
                FlatToggles[i].Invalidate();
            }
            for (int i = 0; i < InputHosts.Count; i++)
            {
                InputHosts[i].ApplyPalette(Palette);
                InputHosts[i].Invalidate();
            }
            for (int i = 0; i < PrimaryButtons.Count; i++)
            {
                PrimaryButtons[i].BackColor = Palette.Accent;
                PrimaryButtons[i].ForeColor = Palette.AccentText;
                PrimaryButtons[i].FlatAppearance.MouseOverBackColor = Palette.AccentHover;
            }
            for (int i = 0; i < SecondaryButtons.Count; i++)
            {
                SecondaryButtons[i].BackColor = Palette.Elevated;
                SecondaryButtons[i].ForeColor = Palette.Text;
                SecondaryButtons[i].FlatAppearance.BorderColor = Palette.BorderControl;
                SecondaryButtons[i].FlatAppearance.MouseOverBackColor = Palette.Border;
            }
            for (int i = 0; i < DangerButtons.Count; i++)
            {
                DangerButtons[i].BackColor = Palette.DangerBg;
                DangerButtons[i].ForeColor = Palette.DangerText;
                DangerButtons[i].FlatAppearance.BorderColor = Palette.DangerBorder;
                DangerButtons[i].FlatAppearance.MouseOverBackColor = Palette.DangerHoverBg;
            }
            for (int i = 0; i < InputControls.Count; i++)
            {
                InputControls[i].BackColor = Palette.Input;
                InputControls[i].ForeColor = Palette.Text;
                InputControls[i].Invalidate();
            }
            for (int i = 0; i < InputBorders.Count; i++)
            {
                InputBorders[i].BackColor = Palette.BorderControl;
            }

            if (UrlBox != null)
            {
                UrlBox.BackColor = Palette.Input;
                UrlBox.ForeColor = Palette.Text;
            }
            if (SleepSecInput != null)
            {
                SleepSecInput.BackColor = Palette.Input;
                SleepSecInput.ForeColor = Palette.Text;
            }
            if (StatusLabel != null)
            {
                StatusLabel.ForeColor = LastConnOk ? Palette.Muted : Palette.DangerText;
            }
            if (SidebarStatusLbl != null)
            {
                SidebarStatusLbl.ForeColor = LastConnOk ? Palette.Muted : Palette.DangerText;
            }
            if (TeamsCheckedList != null)
            {
                TeamsCheckedList.BackColor = Palette.Input;
                TeamsCheckedList.ForeColor = Palette.Text;
            }
            if (DeckCanvas != null)
            {
                DeckCanvas.SetPalette(Palette);
            }
            ApplyCustomDirtyBarTheme();
            UpdateColorSwatchPreview();
            ApplyDemoTheme();

            if (Ctx != null) Ctx.SyncMenuTheme(Palette.Id);
            this.Invalidate(true);
        }

        public void SyncStartupCheckbox()
        {
            SuppressStartupEvent = true;
            try
            {
                if (StartupToggle != null) StartupToggle.SetCheckedSilent(Program.IsStartupEnabled());
            }
            finally
            {
                SuppressStartupEvent = false;
            }
        }

        public void SyncDemoUi()
        {
            bool on = DemoSimulator.Enabled;
            SyncDemoTabToggle(on);
            if (SidebarDemoPill != null) SidebarDemoPill.Visible = on;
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
                string errorText = "";
                bool ok = false;
                try
                {
                    List<string> urls = Program.GetLocalUrls(out primary);
                    urlText = urls.Count > 0 ? string.Join(Environment.NewLine, urls.ToArray()) : primary;
                    statusText = Program.GetStatusSummary();
                    ok = true;
                }
                catch (Exception ex)
                {
                    errorText = ex.Message;
                }
                finally
                {
                    Interlocked.Exchange(ref RefreshInFlight, 0);
                }

                if (this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
                try
                {
                    this.BeginInvoke(new MethodInvoker(delegate
                    {
                        if (this.IsDisposed || this.Disposing) return;
                        LastConnOk = ok;
                        StatusDotColor = ok ? Palette.Ok : Palette.DangerText;
                        if (ok)
                        {
                            if (!string.IsNullOrEmpty(primary)) PrimaryUrl = primary;
                            if (UrlBox != null && !UrlBox.IsDisposed && !string.Equals(UrlBox.Text, urlText, StringComparison.Ordinal))
                            {
                                UrlBox.Text = urlText;
                            }
                            if (StatusLabel != null && !StatusLabel.IsDisposed)
                            {
                                if (!string.Equals(StatusLabel.Text, statusText, StringComparison.Ordinal))
                                {
                                    StatusLabel.Text = statusText;
                                }
                                StatusLabel.ForeColor = Palette.Muted;
                            }
                            if (SidebarStatusLbl != null && !SidebarStatusLbl.IsDisposed)
                            {
                                SidebarStatusLbl.Text = "Activo · :" + Program.Port;
                                SidebarStatusLbl.ForeColor = Palette.Muted;
                            }
                        }
                        else
                        {
                            string msg = string.IsNullOrEmpty(errorText) ? "Error al consultar estado del servidor." : ("Error: " + errorText);
                            if (StatusLabel != null && !StatusLabel.IsDisposed)
                            {
                                StatusLabel.Text = msg;
                                StatusLabel.ForeColor = Palette.DangerText;
                            }
                            if (SidebarStatusLbl != null && !SidebarStatusLbl.IsDisposed)
                            {
                                SidebarStatusLbl.Text = "Error";
                                SidebarStatusLbl.ForeColor = Palette.DangerText;
                            }
                        }
                        if (SidebarStatusDot != null && !SidebarStatusDot.IsDisposed) SidebarStatusDot.Invalidate();
                        if (ConnStatusDot != null && !ConnStatusDot.IsDisposed) ConnStatusDot.Invalidate();
                    }));
                }
                catch { }
            });
        }
    }
}
